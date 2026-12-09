using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace MeasVRe.Import
{
    /// <summary>
    /// Imports 3D models (Wavefront OBJ files) into the scene while the application is running.
    /// The files are read from a folder on the device. Imported models get a collider, so markers
    /// can be placed on them, and a <see cref="ScalableObject"/> component, so they can be scaled.
    /// </summary>
    public class ModelImporter : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Material for the imported models.")]
        Material modelMaterial;

        [SerializeField]
        [Tooltip("Name of the folder in the persistent data path of the application that the models are read from.")]
        string folderName = "Models";

        [SerializeField]
        [Tooltip("Models with a larger or smaller size than this range (in metres) are scaled to fit it. " +
                 "Measurements still report the size of the original model.")]
        Vector2 preferredSize = new Vector2(0.3f, 3f);

        [SerializeField]
        [Tooltip("Distance in front of the user at which new models are placed.")]
        float spawnDistance = 1.5f;

        [SerializeField]
        [Tooltip("Files larger than this (in bytes) are not imported, because a headset does not have enough memory.")]
        long maxFileSize = 300L * 1024 * 1024;

        bool importing;

        // Cleaning and welding the mesh for the collider takes a long time for large meshes, and the imported
        // models are used for measuring, so they should not be changed.
        const MeshColliderCookingOptions colliderCooking = MeshColliderCookingOptions.UseFastMidphase;

        /// <summary> Progress (0-1) of the import that is running, or -1 if no model is being imported. </summary>
        public static float progress { get; private set; } = -1f;

        /// <summary> Description of the step of the import that is running. </summary>
        public static string progressStep { get; private set; } = "";

        /// <summary>
        /// A sentence about the import that is running, with the step, the amount of work done and the time
        /// that has passed. Empty if no model is being imported.
        /// </summary>
        public static string progressDetail { get; private set; } = "";

        string detailName = "";
        long detailSize;
        float startTime;
        string detailWork = "";

        void UpdateDetail()
        {
            float elapsed = Time.realtimeSinceStartup - startTime;
            progressDetail = "Importing " + detailName + ": " + progressStep +
                             (detailWork != "" ? " (" + detailWork + ")" : "") + " - " + Mathf.RoundToInt(elapsed) + " s";
        }

        // Written from the reading thread.
        volatile float parseFraction;

        // Fractions of the total progress for each step. Preparing the collider has an unknown duration.
        const float parseShare = 0.7f, meshShare = 0.1f;

        /// <summary> Raised after a model has been added to the scene. </summary>
        public event Action ModelImported;

        /// <summary> Path of the folder that the models are read from. </summary>
        public string folderPath => Path.Combine(Application.persistentDataPath, folderName);

        void Awake()
        {
            Directory.CreateDirectory(folderPath);
        }

        /// <summary> Get the paths of all the model files in the models folder. </summary>
        public string[] GetModelFiles()
        {
            Directory.CreateDirectory(folderPath);
            string[] files = Directory.GetFiles(folderPath, "*.obj");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            return files;
        }

        /// <summary> Import a model from a file and place it in front of the user. </summary>
        /// <param name="path"> Path to the OBJ file. </param>
        public void Import(string path)
        {
            if (importing)
            {
                MainManager.EnqueueMessage("Already importing a model");
                return;
            }

            long size = new FileInfo(path).Length;
            if (size > maxFileSize)
            {
                MainManager.EnqueueMessage("File too large (" + size / (1024 * 1024) + " MB). Reduce it to below " +
                                           maxFileSize / (1024 * 1024) + " MB");
                return;
            }

            StartCoroutine(ImportRoutine(path));
        }

        IEnumerator ImportRoutine(string path)
        {
            importing = true;
            progress = 0f;
            progressStep = "Reading file";
            parseFraction = 0f;
            string modelName = Path.GetFileNameWithoutExtension(path);
            detailName = modelName;
            detailSize = new FileInfo(path).Length;
            startTime = Time.realtimeSinceStartup;
            MainManager.EnqueueMessage("Importing " + modelName + "...");

            // Large files can take a while to read, so this is done on another thread.
            Task<ObjData> task = Task.Run(() => ObjParser.Parse(path, f => parseFraction = f));
            while (!task.IsCompleted)
            {
                progress = parseFraction * parseShare;
                detailWork = (long)(parseFraction * detailSize / (1024 * 1024)) + " of " + detailSize / (1024 * 1024) + " MB";
                UpdateDetail();
                yield return null;
            }

            if (task.IsFaulted)
            {
                MainManager.EnqueueMessage("Could not import " + modelName + ": " + task.Exception.GetBaseException().Message);
                Debug.LogError(task.Exception.GetBaseException());
            }
            else
            {
                // Give the message a chance to show before the main thread is busy for a while.
                progress = parseShare;
                progressStep = "Building mesh";
                detailWork = task.IsFaulted ? "" : task.Result.vertices.Length / 1000 + "k vertices, " +
                                                   task.Result.triangles.Length / 3000 + "k triangles";
                UpdateDetail();
                yield return null;

                Mesh mesh = null;
                try
                {
                    mesh = CreateMesh(modelName, task.Result);
                }
                catch (Exception e)
                {
                    MainManager.EnqueueMessage("Could not import " + modelName + ": " + e.Message);
                    Debug.LogError(e);
                }

                if (mesh != null)
                {
                    // The model is shown as soon as its mesh is ready. Preparing the collider of a large mesh takes
                    // much longer, so that is done on another thread while the model is already visible.
                    GameObject model = null;
                    try
                    {
                        model = CreateModel(modelName, mesh);
                        ModelImported?.Invoke();
                    }
                    catch (Exception e)
                    {
                        MainManager.EnqueueMessage("Could not import " + modelName + ": " + e.Message);
                        Debug.LogError(e);
                    }

                    if (model != null)
                    {
                        MainManager.EnqueueMessage(modelName + " is placed. Markers can be placed when the collider is ready");
                        progress = parseShare + meshShare;
                        progressStep = "Preparing collider";
                        detailWork = "the model is visible, markers soon";
                        int meshId = mesh.GetInstanceID();
                        Task bake = Task.Run(() => Physics.BakeMesh(meshId, false, colliderCooking));
                        float waited = 0f;
                        while (!bake.IsCompleted)
                        {
                            // The duration is unknown, so the bar slows down towards the end of its range.
                            waited += Time.deltaTime;
                            UpdateDetail();
                            progress = parseShare + meshShare + (1f - parseShare - meshShare) * (1f - 1f / (1f + waited * 0.1f));
                            yield return null;
                        }

                        // The model can have been removed in the meantime.
                        if (model != null)
                        {
                            model.GetComponent<MeshCollider>().sharedMesh = mesh;
                            MainManager.EnqueueMessage(modelName + " is ready for measuring");
                        }
                    }
                }
            }

            importing = false;
            progress = -1f;
            progressStep = "";
            progressDetail = "";
        }

        Mesh CreateMesh(string modelName, ObjData data)
        {
            Mesh mesh = new Mesh { name = modelName };
            mesh.indexFormat = data.vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(data.vertices);
            mesh.SetNormals(data.normals);
            mesh.SetIndices(data.triangles, MeshTopology.Triangles, 0, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        GameObject CreateModel(string modelName, Mesh mesh)
        {
            GameObject model = new GameObject(modelName, typeof(MeshFilter), typeof(MeshRenderer),
                                              typeof(MeshCollider));
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            model.GetComponent<MeshRenderer>().sharedMaterial = modelMaterial;
            MeshCollider collider = model.GetComponent<MeshCollider>();
            collider.cookingOptions = colliderCooking;
            // The mesh is assigned when the collider is ready.

            // Put the bottom of the model on the floor in front of the user.
            Camera cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            Transform head = cam.transform;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            Vector3 spawn = head.position + forward * spawnDistance;
            spawn.y = FindFloorHeight(spawn);

            Bounds bounds = mesh.bounds;
            model.transform.position = spawn - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            // Added after the model is created so that its original scale is the scale of the file.
            ScalableObject scalable = model.AddComponent<ScalableObject>();

            // Scale very large or very small models to a size that fits in the room. The scale is
            // relative to the original model, so measurements are not affected.
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            float fit = 1f;
            if (size > preferredSize.y)
                fit = preferredSize.y / size;
            else if (size < preferredSize.x && size > 0f)
                fit = preferredSize.x / size;

            scalable.SetLimits(Mathf.Min(0.05f, fit / 20f), Mathf.Max(20f, fit * 20f));
            scalable.SetScale(fit);
            scalable.SetReferenceScale();
            return model;
        }

        static float FindFloorHeight(Vector3 position)
        {
            if (Physics.Raycast(position + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 100f,
                                ~(1 << 2 | 1 << 5), QueryTriggerInteraction.Ignore))
                return hit.point.y;

            return 0f;
        }
    }
}
