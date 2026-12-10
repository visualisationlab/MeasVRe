using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeasVRe
{
    /// <summary>
    /// The menus of the application, arranged on a ring (a carousel) at one of the hands, like the
    /// palette of Tilt Brush. The menu at the front can be used. The ring is shown when the palette hand
    /// is raised. Flick the thumbstick of the palette hand to the left or right to flip through the menus,
    /// and select with the pointer hand. X pins the menus in place and Y undoes the last
    /// marker or measurement (on the right controller these are A and B).
    /// </summary>
    public class PaletteCarousel : MonoBehaviour
    {
        /// <summary> A menu on the ring. </summary>
        [Serializable]
        public class Panel
        {
            [Tooltip("Name of the menu.")]
            public string name;

            [Tooltip("Object that positions the menu on the ring.")]
            public GameObject slot;

            [Tooltip("The menu itself.")]
            public GameObject content;

            [Tooltip("Temporary menus are only on the ring while their content is active, and they move to the " +
                     "front when they become active. This is used for the calibration and snapshot menus.")]
            public bool temporary;

            [NonSerialized] public BaseRaycaster[] raycasters;
            [NonSerialized] public CanvasGroup contentGroup;
            [NonSerialized] public Image backdrop;
            [NonSerialized] public RectTransform backdropRect;
            [NonSerialized] public GameObject frame;
        }

        [SerializeField] MainManager manager;

        [SerializeField]
        [Tooltip("The rotating ring. The slots of the menus are children of this object.")]
        Transform ring;

        [SerializeField] List<Panel> panels = new List<Panel>();

        [SerializeField]
        [Tooltip("The status message bar. It is kept just above the menu at the front.")]
        Transform messageSlot;

        [SerializeField]
        [Tooltip("Distance in metres between the top of the front menu and the centre of the message bar.")]
        float messageOffset = 0.03f;

        [Header("Layout")]
        [SerializeField]
        [Tooltip("Width and height of the background of every menu in metres, so that all menus are equally large.")]
        Vector2 panelSize = new Vector2(0.42f, 0.42f);

        [SerializeField]
        [Tooltip("Free space between neighbouring menus on the ring in metres. The radius of the ring grows " +
                 "with the number of menus, so that they do not overlap.")]
        float panelGap = 0.03f;

        [SerializeField]
        [Tooltip("Smallest radius of the ring in metres.")]
        float radius = 0.3f;

        [SerializeField]
        [Tooltip("Thickness of the frame of the menus that are not at the front, in metres.")]
        float frameThickness = 0.004f;

        [SerializeField]
        [Tooltip("Colour of the frame of the menus that are not at the front.")]
        Color frameColor = new Color(0.25f, 0.45f, 0.8f, 1f);

        [SerializeField]
        [Tooltip("Position of the front menu relative to the hand, in the space of the controller.")]
        Vector3 handOffset = new Vector3(0f, 0.12f, 0f);

        [SerializeField]
        [Tooltip("Menus further than this angle from the front are hidden.")]
        float hideAngle = 100f;

        [SerializeField]
        [Tooltip("How much smaller the menus next to the front menu are.")]
        float sideScale = 1f;

        [Header("Showing")]
        [SerializeField]
        [Tooltip("The menus are shown when the hand is higher than this distance below the head.")]
        float raiseHeight = 0.5f;

        [SerializeField]
        [Tooltip("The menus are shown when the hand is closer to the head than this horizontal distance.")]
        float raiseDistance = 0.8f;

        [Header("Flipping")]
        [SerializeField]
        [Range(0f, 1f)]
        float flipActivation = 0.7f;

        [SerializeField]
        [Range(0f, 1f)]
        float flipRelease = 0.4f;

        [SerializeField]
        [Tooltip("Speed of the animations.")]
        float animationSpeed = 12f;

        readonly List<Panel> active = new List<Panel>();
        readonly HashSet<Panel> wasActive = new HashSet<Panel>();

        Panel front;
        float position;
        float showAmount;
        float currentRadius;
        Vector3 savedScale = Vector3.one;
        static PaletteCarousel instance;
        bool raised;
        bool pinned;
        bool flicked;

        /// <summary> True while the ring is shown. </summary>
        public static bool visible { get; private set; }

        void Awake()
        {
            instance = this;

            foreach (Panel panel in panels)
            {
                panel.raycasters = panel.slot.GetComponentsInChildren<BaseRaycaster>(true);

                // The backgrounds are in canvases with a scale of 0.001, so their size is in millimetres.
                if (panel.slot.transform.Find("Backdrop") is RectTransform backdrop)
                {
                    backdrop.sizeDelta = panelSize * 1000f;
                    panel.backdropRect = backdrop;
                    panel.backdrop = backdrop.GetComponent<Image>();
                    panel.frame = CreateFrame(backdrop);
                }

                // Menus that are not at the front are only shown as a frame.
                Transform holder = panel.slot.transform.Find("Holder");
                if (holder != null)
                {
                    panel.contentGroup = holder.GetComponent<CanvasGroup>();
                    if (panel.contentGroup == null)
                        panel.contentGroup = holder.gameObject.AddComponent<CanvasGroup>();
                }
            }

            currentRadius = radius;

            if (panels.Count > 0)
                front = panels[0];
        }

        // Four thin bars along the edges of the background.
        GameObject CreateFrame(RectTransform backdrop)
        {
            GameObject frame = new GameObject("Frame", typeof(RectTransform));
            RectTransform rt = (RectTransform)frame.transform;
            rt.SetParent(backdrop, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            float w = frameThickness * 1000f;
            CreateBar(rt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0.5f), new Vector2(0f, w));
            CreateBar(rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, w));
            CreateBar(rt, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0f), new Vector2(w, 0f));
            CreateBar(rt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(w, 0f));

            frame.SetActive(false);
            return frame;
        }

        void CreateBar(RectTransform parent, Vector2 min, Vector2 max, Vector2 pivot, Vector2 size)
        {
            GameObject bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            RectTransform rt = (RectTransform)bar.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;

            Image image = bar.GetComponent<Image>();
            image.color = frameColor;
            image.raycastTarget = false;
        }

        void Update()
        {
            HandRoles roles = HandRoles.instance;
            if (roles == null || roles.paletteController == null || Camera.main == null)
                return;

            UpdateActivePanels();
            UpdateVisibility(roles);
            HandleInput(roles);
            UpdateRing(roles);
        }

        void OnDisable()
        {
            visible = false;
        }

        /// <summary> Bring a menu to the front. </summary>
        /// <param name="panelName"> The name of the menu. </param>
        public void ShowPanel(string panelName)
        {
            foreach (Panel panel in panels)
            {
                if (panel.name == panelName)
                    front = panel;
            }
        }

        // A temporary menu is open when its content is active. The content can also be a holder object that is always
        // active, with the actual menu as its child. Then the menu is open when one of its children is active.
        static bool IsOpen(Panel panel)
        {
            if (!panel.content.activeSelf)
                return false;

            Transform content = panel.content.transform;
            if (content.childCount == 0)
                return true;

            foreach (Transform child in content)
            {
                if (child.gameObject.activeSelf)
                    return true;
            }

            return false;
        }

        /// <summary> Hide the ring for a moment, for example to take a picture of the scene. </summary>
        /// <param name="hidden"> True to hide the ring, false to show it again. </param>
        public static void SetHiddenForCapture(bool hidden)
        {
            if (instance == null)
                return;

            if (hidden)
            {
                instance.savedScale = instance.ring.localScale;
                instance.ring.localScale = Vector3.one * 0.0001f;
            }
            else
            {
                instance.ring.localScale = instance.savedScale;
            }
        }

        // Find the menus that are on the ring. Temporary menus that just became active come to the front.
        void UpdateActivePanels()
        {
            active.Clear();

            foreach (Panel panel in panels)
            {
                bool isActive = !panel.temporary || IsOpen(panel);

                if (isActive)
                {
                    active.Add(panel);

                    if (panel.temporary && !wasActive.Contains(panel))
                        front = panel;
                }

                if (isActive)
                    wasActive.Add(panel);
                else
                    wasActive.Remove(panel);
            }

            if (!active.Contains(front))
                front = active.Count > 0 ? active[0] : null;
        }

        // The ring is shown when the palette hand is raised in front of the user or when it is pinned.
        void UpdateVisibility(HandRoles roles)
        {
            Transform head = Camera.main.transform;
            Vector3 hand = roles.paletteController.position;

            float below = head.position.y - hand.y;
            Vector3 flat = hand - head.position;
            flat.y = 0f;

            // The margins make the menus stay a bit longer when the hand sinks slightly.
            float margin = raised ? 0.1f : 0f;
            raised = below < raiseHeight + margin && flat.magnitude < raiseDistance + margin;

            bool target = raised || pinned;
            showAmount = Mathf.MoveTowards(showAmount, target ? 1f : 0f, Time.deltaTime * animationSpeed);
            visible = target && showAmount > 0.5f;
        }

        void HandleInput(HandRoles roles)
        {
            Hand hand = roles.paletteHand;

            // X: pin the menus in place or let them follow the hand again.
            if (roles.WasPressed(hand, HandButton.Primary))
                pinned = !pinned;

            // Stick click: take a snapshot, at any time.
            if (roles.WasPressed(hand, HandButton.StickClick))
                manager.TakeSnapshot();

            // Y: undo.
            if (roles.WasPressed(hand, HandButton.Secondary))
                manager.Undo();

            // Flick the thumbstick to flip through the menus.
            float x = roles.ReadStick(hand).x;

            if (flicked)
            {
                if (Mathf.Abs(x) < flipRelease)
                    flicked = false;
            }
            else if (visible && Mathf.Abs(x) > flipActivation && active.Count > 1)
            {
                int index = active.IndexOf(front);
                index = (index + (x > 0 ? 1 : -1) + active.Count) % active.Count;
                front = active[index];
                flicked = true;
                roles.Haptic(hand, 0.2f, 0.03f);
            }
        }

        void UpdateRing(HandRoles roles)
        {
            Transform head = Camera.main.transform;
            int count = active.Count;

            // The ring follows the position and orientation of the hand, unless it is pinned.
            // The front menu is just above the hand and faces the user when the hand is held up.
            if (!pinned)
            {
                Quaternion handRotation = roles.paletteController.rotation;
                // The menu at the front is on top of the ring, above the hand. The axis of the ring is in the pointing
                // direction of the controller (its local z axis).
                Vector3 target = roles.paletteController.position + handRotation * (handOffset + new Vector3(0f, -currentRadius, 0f));
                float t = Time.deltaTime * animationSpeed * 2f;
                ring.position = Vector3.Lerp(ring.position, target, t);
                ring.rotation = Quaternion.Slerp(ring.rotation, handRotation, t);
            }

            // The ring itself stays active, because this component may be on the same object.
            bool ringShown = showAmount > 0.01f;
            ring.localScale = Vector3.one * Mathf.Max(0.001f, Mathf.SmoothStep(0f, 1f, showAmount));

            if (count == 0)
                return;

            // Turn the ring towards the front menu along the shortest way around.
            int frontIndex = active.IndexOf(front);
            float delta = Mathf.Repeat(frontIndex - position + count / 2f, count) - count / 2f;
            position += delta * Mathf.Clamp01(Time.deltaTime * animationSpeed);

            float step = 360f / count;

            // The menus are flat, so neighbours of the ring do not overlap if the sides of the polygon through
            // the menus are wider than the menus. Fewer than three menus fit on the smallest ring.
            float neededRadius = count >= 3 ? (panelSize.x + panelGap) / (2f * Mathf.Tan(Mathf.PI / count)) : 0f;
            currentRadius = Mathf.Lerp(currentRadius, Mathf.Max(radius, neededRadius), Mathf.Clamp01(Time.deltaTime * animationSpeed));

            foreach (Panel panel in panels)
            {
                int index = active.IndexOf(panel);
                if (index < 0)
                {
                    panel.slot.SetActive(false);
                    continue;
                }

                float angle = Mathf.DeltaAngle(0f, Mathf.Repeat(index - position + count / 2f, count) * step - 180f);
                bool shown = ringShown && Mathf.Abs(angle) <= hideAngle;
                panel.slot.SetActive(shown);

                if (!shown)
                    continue;

                // The menus are on a ring around the z axis of the ring (the pointing direction). The menu
                // at angle 0 is on top, and its text faces the user who looks down at it from above.
                Vector3 outward = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
                panel.slot.transform.localPosition = outward * currentRadius;
                panel.slot.transform.localRotation = Quaternion.LookRotation(-outward, Vector3.forward);
                panel.slot.transform.localScale = Vector3.one * Mathf.Lerp(1f, sideScale, Mathf.Clamp01(Mathf.Abs(angle) / 60f));

                // Only the menu at the front can be used.
                bool usable = panel == front && visible;
                foreach (BaseRaycaster raycaster in panel.raycasters)
                    raycaster.enabled = usable;

                // The other menus are only a frame.
                bool wireframe = panel != front;
                if (panel.contentGroup != null)
                {
                    panel.contentGroup.alpha = wireframe ? 0f : 1f;
                    panel.contentGroup.interactable = !wireframe;
                    panel.contentGroup.blocksRaycasts = !wireframe;
                }

                if (panel.backdrop != null)
                    panel.backdrop.enabled = !wireframe;

                if (panel.frame != null)
                    panel.frame.SetActive(wireframe);
            }

            UpdateMessageSlot();
        }

        // The status messages are just above the menu at the front. Like that menu they face the user, with their
        // top towards the pointing direction.
        void UpdateMessageSlot()
        {
            if (messageSlot == null || front == null || front.backdropRect == null)
                return;

            RectTransform backdrop = front.backdropRect;
            Vector3 scale = backdrop.lossyScale;
            Vector3 top = backdrop.position + backdrop.up * (backdrop.rect.height * 0.5f * scale.y + messageOffset * ring.lossyScale.y);
            messageSlot.position = top;
            messageSlot.rotation = backdrop.rotation;
        }
    }
}
