using System.Collections.Generic;
using UnityEngine;

namespace MeasVRe
{
    /// <summary>
    /// Added to a marker at runtime when it is placed on a <see cref="ScalableObject"/>. The marker
    /// remembers its position relative to that object and follows the object when it is scaled,
    /// moved or rotated. Markers that are not placed on a scalable object are left alone.
    /// </summary>
    public class MarkerAttachment : MonoBehaviour
    {
        /// <summary> All markers that are attached to an object. </summary>
        public static readonly List<MarkerAttachment> all = new List<MarkerAttachment>();

        ScalableObject m_target;
        Vector3 localPosition;
        Vector3 lastPosition;

        /// <summary> The object this marker is attached to, or null if it is free-floating. </summary>
        public ScalableObject target => m_target;

        /// <summary>
        /// Attach a marker to a scalable object, or detach it if the target is null.
        /// </summary>
        /// <param name="marker"> The marker to (de)attach. </param>
        /// <param name="newTarget"> The object the marker was placed on, or null. </param>
        public static void Attach(GameObject marker, ScalableObject newTarget)
        {
            MarkerAttachment attachment = marker.GetComponent<MarkerAttachment>();

            if (attachment == null)
            {
                if (newTarget == null)
                    return;

                attachment = marker.AddComponent<MarkerAttachment>();
            }

            attachment.SetTarget(newTarget);
        }

        /// <summary>
        /// Get the size of the scalable object the markers were placed on, relative to its
        /// original size. This is the scale of the first marker that is attached to an object.
        /// </summary>
        /// <param name="markers"> The markers of a measurement. </param>
        /// <returns> The relative scale, or 1 if none of the markers is attached. </returns>
        public static float GetModelScale(IEnumerable<GameObject> markers)
        {
            ScalableObject scalable = GetTarget(markers);
            return scalable == null ? 1f : scalable.Scale;
        }

        /// <summary>
        /// Get the position of a marker in Unity units as if its object had its original size. If the
        /// marker is placed on a scalable object, the position is relative to the origin of that
        /// object and does not change when the object is scaled, moved or rotated. Otherwise it
        /// is the world position.
        /// </summary>
        /// <param name="marker"> The marker. </param>
        public static Vector3 GetModelPosition(GameObject marker)
        {
            if (marker.TryGetComponent(out MarkerAttachment attachment) && attachment.target != null)
            {
                Transform t = attachment.target.transform;
                return Quaternion.Inverse(t.rotation) * (marker.transform.position - t.position) /
                       attachment.target.Scale;
            }

            return marker.transform.position;
        }

        /// <summary> Get the scalable object of the first attached marker in the list. </summary>
        public static ScalableObject GetTarget(IEnumerable<GameObject> markers)
        {
            foreach (GameObject marker in markers)
            {
                if (marker != null && marker.TryGetComponent(out MarkerAttachment attachment) &&
                    attachment.target != null)
                    return attachment.target;
            }

            return null;
        }

        void SetTarget(ScalableObject newTarget)
        {
            m_target = newTarget;
            Capture();
        }

        // Remember where the marker is relative to the target.
        void Capture()
        {
            if (m_target != null)
                localPosition = m_target.transform.InverseTransformPoint(transform.position);

            lastPosition = transform.position;
        }

        void OnEnable()
        {
            all.Add(this);
        }

        void OnDisable()
        {
            all.Remove(this);
        }

        void LateUpdate()
        {
            if (m_target == null)
                return;

            // If the marker was moved by something else (the user grabbing it), keep the new
            // position and remember it relative to the target.
            if ((transform.position - lastPosition).sqrMagnitude > 1e-10f)
            {
                Capture();
                return;
            }

            Follow();
        }

        /// <summary> Move the marker to the spot on the object where it was placed. </summary>
        public void Follow()
        {
            if (m_target == null)
                return;

            transform.position = m_target.transform.TransformPoint(localPosition);
            lastPosition = transform.position;
        }
    }
}
