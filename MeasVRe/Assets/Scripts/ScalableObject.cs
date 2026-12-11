using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeasVRe
{
    /// <summary>
    /// Add this component to an object that can be measured and that the user should be able to
    /// grow or shrink. The object is scaled uniformly. Markers that are placed on the object
    /// (see <see cref="MarkerAttachment"/>) follow the object when it is scaled, and measurements
    /// taken with these markers divide out the scale so that they always report the size of the
    /// object at its original scale.
    /// </summary>
    public class ScalableObject : MonoBehaviour
    {
        /// <summary> Point on the object that stays in place when the object is scaled. </summary>
        public enum PivotMode
        {
            /// <summary> The center of the bounds of the object. </summary>
            BoundsCenter,
            /// <summary> The center of the bottom of the bounds, so the object keeps standing on the floor. </summary>
            BottomCenter,
            /// <summary> The origin of the object. </summary>
            Origin
        }

        [SerializeField]
        [Tooltip("Smallest scale relative to the original size of the object.")]
        float minScale = 0.05f;

        [SerializeField]
        [Tooltip("Largest scale relative to the original size of the object.")]
        float maxScale = 20f;

        [SerializeField]
        [Tooltip("The point that stays in place when the object is scaled.")]
        PivotMode pivotMode = PivotMode.BottomCenter;

        /// <summary> All scalable objects that are currently active in the scene. </summary>
        public static readonly List<ScalableObject> all = new List<ScalableObject>();

        /// <summary> Raised after the scale of an object has changed. </summary>
        public static event Action<ScalableObject> ScaleChanged;

        /// <summary>
        /// Raised once per frame after an object was scaled, moved or rotated, when the markers on
        /// the object have followed it. Measurements on the object should be updated now.
        /// </summary>
        public static event Action<ScalableObject> Changed;

        // World size of the object at the start. The scale is measured in world space, so it stays correct
        // when the object is parented to something that is itself scaled, such as a controller.
        float originalSize = 1f;

        /// <summary> Smallest allowed scale relative to the original size. </summary>
        public float MinScale => minScale;

        /// <summary> Largest allowed scale relative to the original size. </summary>
        public float MaxScale => maxScale;

        /// <summary>
        /// The current size of the object relative to its original size (1 = original size).
        /// </summary>
        public float Scale => originalSize == 0 ? 1 : transform.lossyScale.x / originalSize;

        // The scale that counts as 100% in the display. This is the size the object had when it was placed in the scene.
        float referenceScale = 1f;

        /// <summary> The current size relative to the size when it was placed (1 = as placed). </summary>
        public float RelativeScale => referenceScale == 0 ? 1 : Scale / referenceScale;

        /// <summary> Remember the current size as the size that is shown as 100%. </summary>
        public void SetReferenceScale()
        {
            referenceScale = Scale;
        }

        void Awake()
        {
            originalSize = transform.lossyScale.x;
        }

        void OnEnable()
        {
            if (!all.Contains(this))
                all.Add(this);
        }

        void OnDisable()
        {
            all.Remove(this);
        }

        void LateUpdate()
        {
            if (!transform.hasChanged)
                return;

            transform.hasChanged = false;

            // The markers follow the object before the measurements are updated.
            foreach (MarkerAttachment attachment in MarkerAttachment.all)
            {
                if (attachment.target == this)
                    attachment.Follow();
            }

            Changed?.Invoke(this);
        }

        /// <summary> Change the range of sizes that the user can scale the object to. </summary>
        /// <param name="min"> Smallest scale relative to the original size. </param>
        /// <param name="max"> Largest scale relative to the original size. </param>
        public void SetLimits(float min, float max)
        {
            minScale = min;
            maxScale = max;
        }

        /// <summary> Set the size of the object relative to its original size. </summary>
        /// <param name="scale"> The new scale, which is clamped to the allowed range. </param>
        public void SetScale(float scale)
        {
            if (ApplyScale(scale))
                ScaleChanged?.Invoke(this);
        }

        /// <summary>
        /// Set the size of an object that was just placed in the scene. This size is what is shown as 100%.
        /// </summary>
        /// <param name="scale"> The new scale, which is clamped to the allowed range. </param>
        public void SetInitialScale(float scale)
        {
            ApplyScale(scale);
            SetReferenceScale();
            ScaleChanged?.Invoke(this);
        }

        // Scale the object around its pivot. Returns false if the scale did not change.
        bool ApplyScale(float scale)
        {
            scale = Mathf.Clamp(scale, minScale, maxScale);
            float ratio = scale / Scale;

            if (Mathf.Approximately(ratio, 1f))
                return false;

            Vector3 pivot = GetPivot();
            transform.localScale *= ratio;
            transform.position = pivot + (transform.position - pivot) * ratio;
            return true;
        }

        /// <summary> Multiply the current scale by a factor. </summary>
        /// <param name="factor"> Values above one grow the object, values below one shrink it. </param>
        public void ScaleBy(float factor)
        {
            SetScale(Scale * factor);
        }

        /// <summary> Restore the size the object had when it was placed. </summary>
        public void ResetScale()
        {
            SetScale(referenceScale);
        }

        Vector3 GetPivot()
        {
            if (pivotMode == PivotMode.Origin)
                return transform.position;

            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return transform.position;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            Vector3 pivot = bounds.center;
            if (pivotMode == PivotMode.BottomCenter)
                pivot.y = bounds.min.y;

            return pivot;
        }
    }
}
