using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace MeasVRe
{
    /// <summary>
    /// An interactive clipping plane. Everything of the imported models on the side of the plane that its blue
    /// square faces is cut away, so the inside of a model can be seen and measured. The plane is moved and rotated by
    /// gripping its handle, like a marker. There is at most one plane. Add and remove it in the Objects menu.
    ///
    /// The models use the shader MeasVRe/ClippedLit, which reads the plane from the global shader property
    /// _MeasVReClipPlane (xyz is the normal, w is minus the distance of the plane to the origin along the normal).
    /// </summary>
    public class ClippingPlane : MonoBehaviour
    {
        static readonly int PlaneId = Shader.PropertyToID("_MeasVReClipPlane");

        /// <summary> The plane that is in the scene, or null. </summary>
        public static ClippingPlane instance { get; private set; }

        /// <summary> True when there is a clipping plane in the scene. </summary>
        public static bool exists => instance != null;

        /// <summary> Raised when the plane is added or removed. </summary>
        public static event Action Changed;

        /// <summary>
        /// Add a plane through the middle of the objects in the scene, facing the user. Without objects the
        /// plane is placed in front of the user. Does nothing if there is a plane already.
        /// </summary>
        public static void Add()
        {
            if (exists)
                return;

            Camera cam = Camera.main;
            Vector3 head = cam != null ? cam.transform.position : Vector3.zero;
            Vector3 headForward = cam != null ? cam.transform.forward : Vector3.forward;

            Vector3 center = head + headForward * 1.5f;
            float size = 1f;

            if (TryGetObjectBounds(out Bounds bounds))
            {
                center = bounds.center;
                size = Mathf.Max(0.3f, Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) * 1.3f);
            }

            // The plane faces the user, horizontally, so the part of the model that is nearest to the user is cut away.
            Vector3 normal = Vector3.ProjectOnPlane(head - center, Vector3.up);
            if (normal.sqrMagnitude < 1e-4f)
                normal = -Vector3.ProjectOnPlane(headForward, Vector3.up);

            if (normal.sqrMagnitude < 1e-4f)
                normal = Vector3.back;

            GameObject root = new GameObject("Clipping Plane");
            root.transform.SetPositionAndRotation(center, Quaternion.LookRotation(normal.normalized, Vector3.up));
            root.AddComponent<ClippingPlane>().Build(size);
            Changed?.Invoke();
        }

        /// <summary> Remove the plane. </summary>
        public static void Remove()
        {
            if (instance != null)
                Destroy(instance.gameObject);
        }

        /// <summary> Cut away the other side of the plane. </summary>
        public static void Flip()
        {
            if (instance != null)
                instance.transform.Rotate(0f, 180f, 0f, Space.Self);
        }

        /// <summary> True if a point is on the side of the plane that is cut away. </summary>
        public static bool IsClipped(Vector3 point)
        {
            return instance != null && instance.SignedDistance(point) > 0f;
        }

        /// <summary>
        /// Cast a ray that skips the parts of objects that are cut away. This is what the user sees,
        /// so markers cannot be placed on something that is not there.
        /// </summary>
        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit, int layerMask,
                                   QueryTriggerInteraction triggers)
        {
            if (instance == null)
                return Physics.Raycast(origin, direction, out hit, Mathf.Infinity, layerMask, triggers);

            // The inside of a closed model is seen where it is cut open, so the backs of triangles can be hit too.
            RaycastHit[] hits = RaycastAllWithBackfaces(origin, direction, Mathf.Infinity, layerMask, triggers);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit h in hits)
            {
                if (!IsClipped(h.point))
                {
                    hit = h;
                    return true;
                }
            }

            hit = default;
            return false;
        }

        /// <summary>
        /// Like Physics.RaycastAll, but also hits the backs of triangles of mesh colliders. The setting is restored
        /// afterwards.
        /// </summary>
        public static RaycastHit[] RaycastAllWithBackfaces(Vector3 origin, Vector3 direction, float distance, int layerMask,
                                                           QueryTriggerInteraction triggers)
        {
            bool previous = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;

            try
            {
                return Physics.RaycastAll(origin, direction, distance, layerMask, triggers);
            }
            finally
            {
                Physics.queriesHitBackfaces = previous;
            }
        }

        static bool TryGetObjectBounds(out Bounds bounds)
        {
            bounds = default;
            bool found = false;

            foreach (ScalableObject scalable in ScalableObject.all)
            {
                foreach (Renderer renderer in scalable.GetComponentsInChildren<Renderer>())
                {
                    if (!found)
                        bounds = renderer.bounds;
                    else
                        bounds.Encapsulate(renderer.bounds);

                    found = true;
                }
            }

            return found;
        }

        // Signed distance of a point to the plane along its normal. Positive is the side that is cut away.
        float SignedDistance(Vector3 point)
        {
            return Vector3.Dot(transform.forward, point - transform.position);
        }

        // Create the square and the handle that the user grips.
        void Build(float size)
        {
            instance = this;

            // The square. It has no collider, so it does not block the pointer.
            GameObject square = GameObject.CreatePrimitive(PrimitiveType.Quad);
            square.name = "Square";
            DestroyImmediate(square.GetComponent<Collider>());
            square.transform.SetParent(transform, false);
            square.transform.localScale = new Vector3(size, size, 1f);
            square.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Clip Plane");

            // The handle on the layer of the markers, so the pointer sees it as a target.
            float diameter = Mathf.Clamp(size * 0.08f, 0.06f, 0.16f);
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            handle.name = "Handle";
            handle.layer = 2;
            handle.transform.SetParent(transform, false);
            handle.transform.localScale = Vector3.one * diameter;
            handle.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Clip Plane Handle");
            handle.AddComponent<PointerTarget>().kind = TargetKind.Plane;

            // Grabbing: the plane keeps its position and rotation relative to the controller from the moment it is gripped.
            Rigidbody body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            XRGrabInteractable grab = gameObject.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.throwOnDetach = false;
            grab.trackPosition = true;
            grab.trackRotation = true;
            grab.useDynamicAttach = true;
            grab.matchAttachPosition = true;
            grab.matchAttachRotation = true;
            grab.smoothPosition = false;
            grab.smoothRotation = false;
        }

        void LateUpdate()
        {
            Vector3 n = transform.forward;
            Shader.SetGlobalVector(PlaneId, new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, transform.position)));
        }

        void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                Shader.SetGlobalVector(PlaneId, Vector4.zero);
                Changed?.Invoke();
            }
        }
    }
}
