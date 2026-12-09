using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MeasVRe
{
    /// <summary>
    /// Grows or shrinks the object that is being measured. Objects are scaled with both grips (see
    /// <see cref="PointerController"/>) or with the Size buttons in the Objects menu. While scaling, the
    /// size is shown above the object. The markers of the object follow it and all measurements taken
    /// on the object are updated, so the measured values stay accurate.
    /// </summary>
    public class ScaleController : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The MainManager that owns the measurements.")]
        MainManager manager;

        [SerializeField]
        [Tooltip("The pointer that tells which object the user last pointed at.")]
        PointerController pointer;

        [Header("Feedback")]
        [SerializeField]
        [Tooltip("Seconds that the size indicator stays visible after the last change.")]
        float indicatorTime = 2f;

        [SerializeField]
        [Tooltip("Font size of the size indicator.")]
        float indicatorFontSize = 1f;

        [SerializeField]
        [Tooltip("The factor by which the Size buttons grow or shrink the object.")]
        float buttonFactor = 1.25f;

        InputAction scaleKeys;
        InputAction resetKey;

        float hideTime;
        TextMeshProUGUI indicator;
        Transform indicatorRoot;

        void Awake()
        {
            // Keyboard fallback for testing in the editor: -, + and 0 keys.
            scaleKeys = new InputAction("Scale (keyboard)", InputActionType.Value);
            scaleKeys.AddCompositeBinding("1DAxis")
                     .With("Negative", "<Keyboard>/minus")
                     .With("Positive", "<Keyboard>/equals");

            resetKey = new InputAction("Reset scale", InputActionType.Button, "<Keyboard>/0");
            resetKey.performed += ctx => ResetSize();
        }

        void OnEnable()
        {
            scaleKeys.Enable();
            resetKey.Enable();
            ScalableObject.ScaleChanged += OnScaleChanged;
            ScalableObject.Changed += OnChanged;
        }

        void OnDisable()
        {
            ScalableObject.ScaleChanged -= OnScaleChanged;
            ScalableObject.Changed -= OnChanged;
            scaleKeys.Disable();
            resetKey.Disable();
            HideIndicator();
        }

        void OnDestroy()
        {
            scaleKeys.Dispose();
            resetKey.Dispose();
        }

        void Update()
        {
            float keys = scaleKeys.ReadValue<float>();
            ScalableObject target = GetTarget();

            if (keys != 0f && target != null)
                target.ScaleBy(Mathf.Pow(2f, keys * Time.deltaTime));

            UpdateIndicator();
        }

        // The object that the user last pointed at, or the first object in the scene.
        ScalableObject GetTarget()
        {
            if (pointer != null && pointer.lastObject != null)
                return pointer.lastObject;

            return ScalableObject.all.Count > 0 ? ScalableObject.all[0] : null;
        }

        /// <summary> Make the object that was last pointed at bigger. </summary>
        public void Grow()
        {
            Scale(buttonFactor);
        }

        /// <summary> Make the object that was last pointed at smaller. </summary>
        public void Shrink()
        {
            Scale(1f / buttonFactor);
        }

        /// <summary> Restore the original size of the object that was last pointed at. </summary>
        public void ResetSize()
        {
            ScalableObject target = GetTarget();
            if (target != null)
            {
                target.ResetScale();
                manager.UpdateMeasurementsOfScalable(target, true);
            }
        }

        void Scale(float factor)
        {
            ScalableObject target = GetTarget();
            if (target != null)
            {
                target.ScaleBy(factor);
                manager.UpdateMeasurementsOfScalable(target, true);
            }
        }

        // Keep lines, labels and values of the measurements in sync while the object changes.
        // The changes are only logged when the user has finished, see PointerController.
        void OnChanged(ScalableObject scalable)
        {
            manager.UpdateMeasurementsOfScalable(scalable, false);
        }

        void OnScaleChanged(ScalableObject scalable)
        {
            hideTime = Time.time + indicatorTime;
            ShowIndicator(scalable);
        }

        void ShowIndicator(ScalableObject scalable)
        {
            if (indicator == null)
            {
                // A text on a world space canvas: 3D TextMeshPro text does not show up in the headset.
                GameObject root = new GameObject("Scale Indicator", typeof(RectTransform), typeof(Canvas));
                root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                RectTransform rootRect = (RectTransform)root.transform;
                rootRect.sizeDelta = new Vector2(600f, 100f);
                rootRect.localScale = Vector3.one * 0.001f * indicatorFontSize;
                indicatorRoot = root.transform;

                GameObject textObject = new GameObject("Text", typeof(RectTransform));
                textObject.transform.SetParent(root.transform, false);
                RectTransform textRect = (RectTransform)textObject.transform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = textRect.offsetMax = Vector2.zero;

                indicator = textObject.AddComponent<TextMeshProUGUI>();
                indicator.alignment = TextAlignmentOptions.Center;
                indicator.fontSize = 50f;
                indicator.color = Color.white;
                indicator.raycastTarget = false;
            }

            indicatorRoot.gameObject.SetActive(true);
            indicator.text = "Scale: " + Mathf.RoundToInt(scalable.RelativeScale * 100f) + "%";

            // Place the indicator above the object.
            Renderer[] renderers = scalable.GetComponentsInChildren<Renderer>();
            Vector3 top = scalable.transform.position;
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    bounds.Encapsulate(renderers[i].bounds);

                top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }

            indicatorRoot.position = top + Vector3.up * 0.2f;
        }

        void UpdateIndicator()
        {
            if (indicator == null || !indicatorRoot.gameObject.activeSelf)
                return;

            if (Time.time > hideTime)
            {
                HideIndicator();
                return;
            }

            // Always face the user.
            Vector3 toIndicator = indicatorRoot.position - VisualizationUtils.GetCameraPosition();
            if (toIndicator.sqrMagnitude > 1e-6f)
                indicatorRoot.rotation = Quaternion.LookRotation(toIndicator, Vector3.up);
        }

        void HideIndicator()
        {
            if (indicatorRoot != null)
                indicatorRoot.gameObject.SetActive(false);
        }
    }
}
