using UnityEngine;

namespace MeasVRe
{
    /// <summary> The kinds of objects that can be recognized by <see cref="PointerTarget"/>. </summary>
    public enum TargetKind { Marker, Label, Plane }

    /// <summary>
    /// Added to markers, measurement labels and the handle of the clipping plane, so the pointer can tell what the user is pointing at.
    /// </summary>
    public class PointerTarget : MonoBehaviour
    {
        /// <summary> What this object is. </summary>
        public TargetKind kind;
    }
}
