using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.EventSystems;

namespace MeasVRe
{
    /// <summary> What the pointer hand is pointing at. </summary>
    public enum PointerContext
    {
        /// <summary> Nothing. </summary>
        Empty,
        /// <summary> A surface that is not an object that can be scaled, for example the floor. </summary>
        Surface,
        /// <summary> An object that can be scaled and measured. </summary>
        Object,
        /// <summary> A marker. </summary>
        Marker,
        /// <summary> The label of a measurement. </summary>
        Label,
        /// <summary> The handle of the clipping plane. </summary>
        Plane,
        /// <summary> A menu on the palette. </summary>
        Palette
    }

    /// <summary>
    /// Gives the buttons of the pointer hand a different function depending on what the hand points at.
    ///
    /// Trigger: click a menu, select a marker or measurement, or place a marker on a surface.
    /// Grip: grab and move markers and labels (done by the XR Interaction Toolkit) and objects. Grab an
    /// object and also hold the grip of the palette hand to scale the object by moving the hands
    /// apart or together.
    /// A (X for the left hand): change the snapping mode.
    /// B (Y for the left hand), held for half a second: delete the marker or measurement, remove the
    /// object, or undo the last marker or measurement when pointing at nothing in particular.
    ///
    /// A text near each controller shows what the buttons do at the moment.
    /// </summary>
    public class PointerController : MonoBehaviour
    {
        struct Target
        {
            public PointerContext context;
            public GameObject gameObject;
            public ScalableObject scalable;
        }

        [SerializeField] MainManager manager;
        [SerializeField] MarkerPlacer placer;

        [Header("Delete")]
        [SerializeField]
        [Tooltip("Seconds that the delete button must be held.")]
        float holdTime = 0.5f;

        [Header("Hints")]
        [SerializeField]
        [Tooltip("Font size of the hints at the controllers in millimetres.")]
        float hintFontSize = 9f;

        [SerializeField]
        [Tooltip("Position of the hints relative to the controllers.")]
        Vector3 hintOffset = new Vector3(0f, 0.06f, 0f);

        // Layers that are not hit: Ignore Raycast and UI.
        // Markers and labels are on the Ignore Raycast layer (2), so that layer is included here. Other objects
        // on it are skipped below.
        const int layerMask = ~(1 << 5);

        static PointerController instance;
        bool hintsHidden;

        TextMeshProUGUI pointerHint;
        TextMeshProUGUI paletteHint;

        // Deleting.
        bool deleting;
        bool deleted;
        float deleteStart;
        GameObject deleteTarget;
        PointerContext deleteContext;

        // Grabbing and scaling an object.
        ScalableObject grabbed;
        Transform grabbedParent;
        bool scaling;
        float scaleStartDistance;
        float scaleStartScale;

        /// <summary> What the pointer hand points at. </summary>
        public PointerContext context { get; private set; }

        /// <summary> The object that was pointed at last. </summary>
        public ScalableObject lastObject { get; private set; }

        void Awake()
        {
            instance = this;
        }

        /// <summary> Hide the hints for a moment, for example to take a picture of the scene. </summary>
        /// <param name="hidden"> True to hide the hints, false to show them again. </param>
        public static void SetHintsHiddenForCapture(bool hidden)
        {
            if (instance == null || instance.pointerHint == null)
                return;

            instance.hintsHidden = hidden;
            instance.pointerHint.transform.parent.gameObject.SetActive(!hidden && HandRoles.instance.showHints);
            instance.paletteHint.transform.parent.gameObject.SetActive(!hidden && HandRoles.instance.showHints && !PaletteCarousel.visible);
        }

        void Update()
        {
            HandRoles roles = HandRoles.instance;
            if (roles == null || roles.pointerController == null)
                return;

            Target target = FindTarget(roles);
            context = target.context;

            if (target.scalable != null)
                lastObject = target.scalable;

            Hand pointer = roles.pointerHand;
            LimitSelection(roles, target);

            HandleTrigger(roles, pointer, target);
            HandleGrip(roles, pointer, target);
            HandleA(roles, pointer, target);
            HandleDelete(roles, pointer, target);
            UpdateHints(roles, target);
        }

        // The grip also selects markers and labels through the XR Interaction Toolkit. Only allow that when the
        // first thing that the ray hits is a marker or label, so nothing behind an object is grabbed with it.
        void LimitSelection(HandRoles roles, Target target)
        {
            bool pointerHit = target.context == PointerContext.Marker || target.context == PointerContext.Label ||
                              target.context == PointerContext.Plane;

            foreach (XRRayInteractor ray in new[] { roles.pointerRay, roles.paletteRay })
            {
                if (ray == null)
                    continue;

                bool isPointer = ray == roles.pointerRay;
                ray.allowSelect = ray.hasSelection || (isPointer && pointerHit && grabbed == null);
            }
        }

        void OnDisable()
        {
            ReleaseObject();
        }

        // Find out what the pointer hand is pointing at.
        Target FindTarget(HandRoles roles)
        {
            // The ray starts where the ray of the XR Interaction Toolkit starts, so that this is what the user sees.
            Transform controller = roles.pointerController;
            Transform rayTransform = roles.pointerRay != null && roles.pointerRay.rayOriginTransform != null
                                     ? roles.pointerRay.rayOriginTransform : controller;
            Vector3 origin = rayTransform.position;

            // A menu of the palette, or a label, if the ray hits the user interface.
            float uiDistance = float.PositiveInfinity;
            GameObject uiObject = null;
            if (roles.pointerRay != null && roles.pointerRay.enabled &&
                roles.pointerRay.TryGetCurrentUIRaycastResult(out RaycastResult uiResult) && uiResult.isValid)
            {
                uiDistance = uiResult.distance;
                uiObject = uiResult.gameObject;
            }

            // The nearest physical object. Triggers are included, because labels have them.
            RaycastHit[] hits = ClippingPlane.exists
                ? ClippingPlane.RaycastAllWithBackfaces(origin, rayTransform.forward, 100f, layerMask, QueryTriggerInteraction.Collide)
                : Physics.RaycastAll(origin, rayTransform.forward, 100f, layerMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            RaycastHit? hit = null;
            foreach (RaycastHit h in hits)
            {
                // Skip the hands of the user.
                // Parts of objects that are cut away by the clipping plane are not there for the user.
                PointerTarget hitTarget = h.collider.GetComponentInParent<PointerTarget>();
                if (h.collider.GetComponentInParent<HandRoles>() == null &&
                    (h.collider.gameObject.layer != 2 || hitTarget != null) &&
                    (hitTarget != null || !ClippingPlane.IsClipped(h.point)))
                {
                    hit = h;
                    break;
                }
            }

            float hitDistance = hit.HasValue ? hit.Value.distance : float.PositiveInfinity;

            if (uiObject != null && uiDistance <= hitDistance)
            {
                PointerTarget uiTarget = uiObject.GetComponentInParent<PointerTarget>();
                if (uiTarget != null)
                    return new Target { context = ToContext(uiTarget.kind), gameObject = uiTarget.gameObject };

                return new Target { context = PointerContext.Palette };
            }

            if (hit.HasValue)
            {
                Collider collider = hit.Value.collider;
                PointerTarget pointerTarget = collider.GetComponentInParent<PointerTarget>();
                if (pointerTarget != null)
                    return new Target { context = ToContext(pointerTarget.kind), gameObject = pointerTarget.gameObject };

                ScalableObject scalable = collider.GetComponentInParent<ScalableObject>();
                if (scalable != null)
                    return new Target { context = PointerContext.Object, gameObject = scalable.gameObject, scalable = scalable };

                return new Target { context = PointerContext.Surface, gameObject = collider.gameObject };
            }

            return new Target { context = PointerContext.Empty };
        }

        static PointerContext ToContext(TargetKind kind)
        {
            switch (kind)
            {
                case TargetKind.Marker: return PointerContext.Marker;
                case TargetKind.Plane: return PointerContext.Plane;
                default: return PointerContext.Label;
            }
        }

        // The trigger clicks menus, which is done by the XR Interaction Toolkit.
        void HandleTrigger(HandRoles roles, Hand pointer, Target target)
        {
            if (!roles.WasPressed(pointer, HandButton.Trigger))
                return;

            switch (target.context)
            {
                case PointerContext.Marker:
                    manager.SelectUnselectMarker(target.gameObject);
                    roles.Haptic(pointer);
                    break;
                case PointerContext.Label:
                    manager.SelectUnselectMeasurement(target.gameObject);
                    roles.Haptic(pointer);
                    break;
                case PointerContext.Object:
                case PointerContext.Surface:
                    manager.AddMarker();
                    roles.Haptic(pointer);
                    break;
                case PointerContext.Empty:
                    // Markers can be placed in the air if snapping is off.
                    if (placer.currentSnapMode == MarkerPlacer.SnapOptions.none)
                    {
                        manager.AddMarker();
                        roles.Haptic(pointer);
                    }

                    break;
            }
        }

        // Grabbing markers and labels is done by the XR Interaction Toolkit. Objects are grabbed here.
        void HandleGrip(HandRoles roles, Hand pointer, Target target)
        {
            if (grabbed == null && roles.WasPressed(pointer, HandButton.Grip) && target.context == PointerContext.Object)
            {
                grabbed = target.scalable;
                grabbedParent = grabbed.transform.parent;
                grabbed.transform.SetParent(roles.pointerController, true);
                roles.Haptic(pointer);
            }

            if (grabbed == null)
                return;

            if (!roles.IsHeld(pointer, HandButton.Grip))
            {
                ReleaseObject();
                return;
            }

            // Scale the object with two hands: its size follows the distance between the hands.
            Hand other = roles.paletteHand;
            if (roles.IsHeld(other, HandButton.Grip))
            {
                float distance = Vector3.Distance(roles.pointerController.position, roles.paletteController.position);

                if (!scaling)
                {
                    scaling = true;
                    scaleStartDistance = Mathf.Max(distance, 0.05f);
                    scaleStartScale = grabbed.Scale;
                }
                else
                {
                    grabbed.SetScale(scaleStartScale * distance / scaleStartDistance);
                }
            }
            else
            {
                scaling = false;
            }
        }

        void ReleaseObject()
        {
            scaling = false;

            if (grabbed == null)
                return;

            ScalableObject released = grabbed;
            grabbed = null;

            if (released != null)
            {
                released.transform.SetParent(grabbedParent, true);
                manager.UpdateMeasurementsOfScalable(released, true);
            }
        }

        void HandleA(HandRoles roles, Hand pointer, Target target)
        {
            if (!roles.WasPressed(pointer, HandButton.Primary))
                return;

            switch (target.context)
            {
                case PointerContext.Surface:
                case PointerContext.Object:
                case PointerContext.Empty:
                    placer.CycleSnapMode();
                    break;
            }
        }

        // Hold the button to delete, so it does not happen by accident.
        void HandleDelete(HandRoles roles, Hand pointer, Target target)
        {
            if (roles.WasPressed(pointer, HandButton.Secondary))
            {
                deleting = true;
                deleted = false;
                deleteStart = Time.time;
                deleteTarget = target.gameObject;
                deleteContext = target.context;
                roles.Haptic(pointer, 0.15f, 0.03f);
            }

            if (!deleting)
                return;

            if (!roles.IsHeld(pointer, HandButton.Secondary))
            {
                deleting = false;
                return;
            }

            // Start over if the pointer moves to something else.
            if (target.context != deleteContext || target.gameObject != deleteTarget)
            {
                deleteTarget = target.gameObject;
                deleteContext = target.context;
                deleteStart = Time.time;
                deleted = false;
            }

            if (!deleted && Time.time - deleteStart >= holdTime)
            {
                deleted = true;
                roles.Haptic(pointer, 0.6f, 0.1f);

                switch (target.context)
                {
                    case PointerContext.Marker:
                        manager.DeleteMarker(target.gameObject);
                        break;
                    case PointerContext.Label:
                        manager.DeleteMeasurement(target.gameObject);
                        break;
                    case PointerContext.Plane:
                        ClippingPlane.Remove();
                        break;
                    case PointerContext.Object:
                        if (target.scalable == grabbed)
                            ReleaseObject();

                        manager.RemoveObject(target.scalable);
                        break;
                    default:
                        manager.Undo();
                        break;
                }
            }
        }

        float deleteProgress => deleting && !deleted ? Mathf.Clamp01((Time.time - deleteStart) / holdTime) : 0f;

        // ----- Hints at the controllers -----

        void UpdateHints(HandRoles roles, Target target)
        {
            if (pointerHint == null)
            {
                pointerHint = CreateHint("Pointer Hint");
                paletteHint = CreateHint("Palette Hint");
            }

            bool show = roles.showHints && !hintsHidden;
            // The menus are on the place of the hint of the palette hand while the ring is shown.
            pointerHint.transform.parent.gameObject.SetActive(show);
            paletteHint.transform.parent.gameObject.SetActive(show && !PaletteCarousel.visible);

            if (!show)
                return;

            Hand pointer = roles.pointerHand;
            Hand palette = roles.paletteHand;
            string a = HandRoles.ButtonName(pointer, HandButton.Primary);
            string b = HandRoles.ButtonName(pointer, HandButton.Secondary);

            List<string> lines = new List<string>();

            if (MeasVRe.Import.ModelImporter.progress >= 0f)
                lines.Add("<color=#4FC3F7>" + MeasVRe.Import.ModelImporter.progressDetail + " - " +
                          Mathf.RoundToInt(MeasVRe.Import.ModelImporter.progress * 100f) + "%</color>");

            if (SnapshotManager.countdown > 0)
                lines.Add("<color=#FFD54F>Snapshot in " + SnapshotManager.countdown + "</color>");

            if (MainManager.currentMessage != "")
                lines.Add("<color=#FFD54F>" + MainManager.currentMessage + "</color>");

            string snap = placer.currentSnapMode == MarkerPlacer.SnapOptions.none ? "free" : placer.currentSnapMode.ToString();
            string deleteLine = deleting && !deleted ? "Deleting " + Mathf.RoundToInt(deleteProgress * 100) + "%" : null;

            switch (target.context)
            {
                case PointerContext.Palette:
                    lines.Add("Trigger: click");
                    break;
                case PointerContext.Marker:
                    lines.Add("Trigger: select");
                    lines.Add("Grip: move");
                    lines.Add(b + " (hold): " + (deleteLine ?? "delete marker"));
                    break;
                case PointerContext.Label:
                    lines.Add("Trigger: select");
                    lines.Add("Grip: move");
                    lines.Add(b + " (hold): " + (deleteLine ?? "delete measurement"));
                    break;
                case PointerContext.Plane:
                    lines.Add("Grip: move and rotate the clipping plane");
                    lines.Add(b + " (hold): " + (deleteLine ?? "remove clipping plane"));
                    break;
                case PointerContext.Object:
                    lines.Add("Trigger: place marker");
                    lines.Add("Grip: move (+ other grip: scale)");
                    lines.Add(a + ": snap to " + snap);
                    lines.Add(b + " (hold): " + (deleteLine ?? "remove object"));
                    break;
                case PointerContext.Surface:
                    lines.Add("Trigger: place marker");
                    lines.Add(a + ": snap to " + snap);
                    lines.Add(b + " (hold): " + (deleteLine ?? "undo"));
                    break;
                default:
                    if (placer.currentSnapMode == MarkerPlacer.SnapOptions.none)
                        lines.Add("Trigger: place marker");

                    lines.Add(a + ": snap to " + snap);
                    lines.Add(b + " (hold): " + (deleteLine ?? "undo"));
                    break;
            }

            PlaceHint(pointerHint, roles.pointerController, string.Join("\n", lines));

            string x = HandRoles.ButtonName(palette, HandButton.Primary);
            string y = HandRoles.ButtonName(palette, HandButton.Secondary);
            PlaceHint(paletteHint, roles.paletteController,
                      "Raise hand: menus\nStick: flip menus / turn\nStick click: snapshot\n" + x + ": pin menus\n" + y + ": undo");
        }

        // A text in a world space canvas, so that it is drawn like the menus.
        TextMeshProUGUI CreateHint(string hintName)
        {
            GameObject go = new GameObject(hintName, typeof(RectTransform), typeof(Canvas));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;

            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(500f, 200f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.localScale = Vector3.one * 0.001f;

            TextMeshProUGUI text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(rt, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.fontSize = hintFontSize;
            text.alignment = TextAlignmentOptions.Bottom;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = Color.white;
            text.outlineWidth = 0.25f;
            text.outlineColor = Color.black;
            text.raycastTarget = false;
            return text;
        }

        void PlaceHint(TextMeshProUGUI hint, Transform controller, string text)
        {
            hint.text = text;
            Transform canvas = hint.transform.parent;
            canvas.position = controller.position + hintOffset;

            // A canvas is readable from the side that its forward vector points away from.
            Vector3 away = canvas.position - VisualizationUtils.GetCameraPosition();
            if (away.sqrMagnitude > 1e-6f)
                canvas.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
