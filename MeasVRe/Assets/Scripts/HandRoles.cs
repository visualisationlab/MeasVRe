using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace MeasVRe
{
    /// <summary> The two hands. </summary>
    public enum Hand { Left, Right }

    /// <summary> The controller buttons that are used. </summary>
    public enum HandButton { Trigger, Grip, Primary, Secondary, StickClick }

    /// <summary>
    /// Decides which hand is the pointer hand and which hand carries the palette with the menus, and
    /// reads the buttons of both hands. By default the right hand is the pointer hand. In left-handed
    /// mode the roles are swapped. Add this component to the XR rig.
    /// </summary>
    public class HandRoles : MonoBehaviour
    {
        const string leftHandedKey = "MeasVRe.LeftHanded";
        const string hintsKey = "MeasVRe.ShowHints";
        const string snapshotUiKey = "MeasVRe.ShowUiInSnapshots";

        [Header("Controllers")]
        [SerializeField] Transform leftController;
        [SerializeField] Transform rightController;

        [SerializeField]
        [Tooltip("The tip of the index finger of each hand model. Markers are placed from here.")]
        Transform leftAnchor, rightAnchor;

        // The front end of each controller model, on the pointing axis. Created at runtime.
        Transform leftTip, rightTip;

        [Header("Pointing")]
        [SerializeField]
        [Tooltip("The ray interactors of the hands. Only the ray of the pointer hand is enabled.")]
        XRRayInteractor leftRay, rightRay;

        [SerializeField]
        [Tooltip("Other components that are only enabled on the pointer hand, such as the line visuals.")]
        Behaviour[] leftPointerComponents, rightPointerComponents;

        [Header("Settings menu")]
        [SerializeField] Toggle leftHandedToggle;
        [SerializeField] Toggle showHintsToggle;

        static HandRoles s_instance;

        readonly InputAction[] sticks = new InputAction[2];
        readonly InputAction[,] buttons = new InputAction[2, 5];

        /// <summary> The one HandRoles component in the scene. </summary>
        public static HandRoles instance
        {
            get
            {
                if (s_instance == null)
                    s_instance = FindFirstObjectByType<HandRoles>();

                return s_instance;
            }
        }

        /// <summary> True if the left hand is the pointer hand. </summary>
        public bool leftHanded { get; private set; }

        /// <summary> True if the hints with the button functions are shown at the controllers. </summary>
        public bool showHints { get; private set; } = true;

        /// <summary> Whether the controllers and the menu carousel are visible in snapshots. </summary>
        public bool showUiInSnapshots { get; private set; } = false;

        readonly List<Renderer> hiddenRenderers = new List<Renderer>();

        /// <summary> Raised when the left-handed setting is changed. </summary>
        public event Action Changed;

        /// <summary> The hand that points at things and acts on them. </summary>
        public Hand pointerHand => leftHanded ? Hand.Left : Hand.Right;

        /// <summary> The hand that carries the menus. </summary>
        public Hand paletteHand => leftHanded ? Hand.Right : Hand.Left;

        public Transform pointerController => GetController(pointerHand);
        public Transform paletteController => GetController(paletteHand);

        /// <summary> The fingertip of the pointer hand, or the controller if there is none. </summary>
        public Transform pointerAnchor => GetAnchor(pointerHand);

        /// <summary> The tip of the pointer hand's controller model, or the controller if there is none. </summary>
        public Transform pointerTip => (pointerHand == Hand.Left ? leftTip : rightTip) ?? pointerController;

        /// <summary> The ray interactor of the pointer hand. </summary>
        public XRRayInteractor paletteRay => pointerHand == Hand.Left ? rightRay : leftRay;
        public XRRayInteractor pointerRay => pointerHand == Hand.Left ? leftRay : rightRay;

        public Transform GetController(Hand hand) => hand == Hand.Left ? leftController : rightController;

        // Create a transform at the front end of the controller model (the largest z in controller space).
        static Transform CreateTip(Transform controller)
        {
            if (controller == null)
                return null;

            bool found = false;
            Vector3 min = Vector3.zero, max = Vector3.zero;

            foreach (MeshFilter filter in controller.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null)
                    Encapsulate(controller, filter.transform, filter.sharedMesh.bounds, ref found, ref min, ref max);
            }

            foreach (SkinnedMeshRenderer skinned in controller.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.sharedMesh != null)
                    Encapsulate(controller, skinned.transform, skinned.sharedMesh.bounds, ref found, ref min, ref max);
            }

            if (!found)
                return null;

            GameObject tip = new GameObject("Controller Tip");
            tip.transform.SetParent(controller, false);
            tip.transform.localPosition = new Vector3(0f, 0f, max.z);
            return tip.transform;
        }

        static void Encapsulate(Transform controller, Transform meshTransform, Bounds bounds, ref bool found,
                                ref Vector3 min, ref Vector3 max)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 local = controller.InverseTransformPoint(meshTransform.TransformPoint(corner));

                min = found ? Vector3.Min(min, local) : local;
                max = found ? Vector3.Max(max, local) : local;
                found = true;
            }
        }

        public Transform GetAnchor(Hand hand)
        {
            Transform anchor = hand == Hand.Left ? leftAnchor : rightAnchor;
            return anchor != null ? anchor : GetController(hand);
        }

        void Awake()
        {
            s_instance = this;
            leftHanded = PlayerPrefs.GetInt(leftHandedKey, 0) == 1;
            showHints = PlayerPrefs.GetInt(hintsKey, 1) == 1;
            showUiInSnapshots = PlayerPrefs.GetInt(snapshotUiKey, 0) == 1;

            // Markers are placed from the tip of the controller model, not from the old finger tips.
            leftTip = CreateTip(leftController);
            rightTip = CreateTip(rightController);

            foreach (Hand hand in new[] { Hand.Left, Hand.Right })
            {
                string path = "<XRController>{" + (hand == Hand.Left ? "LeftHand" : "RightHand") + "}/";
                sticks[(int)hand] = new InputAction("Stick", InputActionType.Value, path + "thumbstick");
                buttons[(int)hand, (int)HandButton.Trigger] = CreateButton(path + "triggerPressed");
                buttons[(int)hand, (int)HandButton.Grip] = CreateButton(path + "gripPressed");
                buttons[(int)hand, (int)HandButton.Primary] = CreateButton(path + "primaryButton");
                buttons[(int)hand, (int)HandButton.Secondary] = CreateButton(path + "secondaryButton");
                buttons[(int)hand, (int)HandButton.StickClick] = CreateButton(path + "thumbstickClicked");
            }

            ApplyRoles();
        }

        void Start()
        {
            if (leftHandedToggle != null)
            {
                leftHandedToggle.SetIsOnWithoutNotify(leftHanded);
                leftHandedToggle.onValueChanged.AddListener(SetLeftHanded);
            }

            if (showHintsToggle != null)
            {
                showHintsToggle.SetIsOnWithoutNotify(showHints);
                showHintsToggle.onValueChanged.AddListener(SetShowHints);
                CreateSnapshotUiToggle();
            }
        }

        // Add a toggle to the Settings menu by copying the hints toggle.
        void CreateSnapshotUiToggle()
        {
            Transform source = showHintsToggle.transform;
            Toggle copy = Instantiate(showHintsToggle, source.parent);
            copy.name = "Snapshot UI Toggle";
            copy.onValueChanged.RemoveAllListeners();

            // The settings panel has a vertical layout, so the copy ends up below the other toggles.
            TMP_Text label = copy.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = "Controllers + menus in snapshots";

            copy.SetIsOnWithoutNotify(showUiInSnapshots);
            copy.onValueChanged.AddListener(value =>
            {
                showUiInSnapshots = value;
                PlayerPrefs.SetInt(snapshotUiKey, value ? 1 : 0);
            });
        }

        /// <summary> Hide the controllers (and the rays) for a moment, for example to take a snapshot. </summary>
        /// <param name="hidden"> True to hide them, false to show them again. </param>
        public void SetControllersHidden(bool hidden)
        {
            if (hidden)
            {
                hiddenRenderers.Clear();
                foreach (Transform controller in new[] { leftController, rightController })
                {
                    if (controller == null)
                        continue;

                    foreach (Renderer r in controller.GetComponentsInChildren<Renderer>())
                    {
                        if (r.enabled)
                        {
                            r.enabled = false;
                            hiddenRenderers.Add(r);
                        }
                    }
                }
            }
            else
            {
                foreach (Renderer r in hiddenRenderers)
                {
                    if (r != null)
                        r.enabled = true;
                }

                hiddenRenderers.Clear();
            }
        }

        static InputAction CreateButton(string path)
        {
            return new InputAction("Button", InputActionType.Button, path);
        }

        void OnEnable()
        {
            foreach (InputAction action in sticks)
                action?.Enable();

            foreach (InputAction action in buttons)
                action?.Enable();
        }

        void OnDisable()
        {
            foreach (InputAction action in sticks)
                action?.Disable();

            foreach (InputAction action in buttons)
                action?.Disable();
        }

        void OnDestroy()
        {
            foreach (InputAction action in sticks)
                action?.Dispose();

            foreach (InputAction action in buttons)
                action?.Dispose();
        }

        /// <summary> Switch between right-handed (the default) and left-handed. </summary>
        public void SetLeftHanded(bool value)
        {
            if (leftHanded == value)
                return;

            leftHanded = value;
            PlayerPrefs.SetInt(leftHandedKey, value ? 1 : 0);
            ApplyRoles();
            Changed?.Invoke();
        }

        /// <summary> Show or hide the hints with the button functions. </summary>
        public void SetShowHints(bool value)
        {
            showHints = value;
            PlayerPrefs.SetInt(hintsKey, value ? 1 : 0);
        }

        // Only the pointer hand has a ray.
        void ApplyRoles()
        {
            SetPointer(leftRay, leftPointerComponents, leftHanded);
            SetPointer(rightRay, rightPointerComponents, !leftHanded);
        }

        static void SetPointer(XRRayInteractor ray, Behaviour[] components, bool isPointer)
        {
            if (ray != null)
                ray.enabled = isPointer;

            if (components != null)
            {
                foreach (Behaviour component in components)
                {
                    if (component != null)
                        component.enabled = isPointer;
                }
            }
        }

        /// <summary> Read the thumbstick of a hand. </summary>
        public Vector2 ReadStick(Hand hand) => sticks[(int)hand].ReadValue<Vector2>();

        /// <summary> True during the frame that the button was pressed. </summary>
        public bool WasPressed(Hand hand, HandButton button) => buttons[(int)hand, (int)button].WasPressedThisFrame();

        /// <summary> True during the frame that the button was released. </summary>
        public bool WasReleased(Hand hand, HandButton button) => buttons[(int)hand, (int)button].WasReleasedThisFrame();

        /// <summary> True while the button is held down. </summary>
        public bool IsHeld(Hand hand, HandButton button) => buttons[(int)hand, (int)button].IsPressed();

        /// <summary> The name of a button on the controller of the given hand, as printed on it. </summary>
        public static string ButtonName(Hand hand, HandButton button)
        {
            switch (button)
            {
                case HandButton.Primary: return hand == Hand.Right ? "A" : "X";
                case HandButton.Secondary: return hand == Hand.Right ? "B" : "Y";
                case HandButton.StickClick: return "Stick click";
                default: return button.ToString();
            }
        }

        /// <summary> Vibrate the controller of a hand. </summary>
        public void Haptic(Hand hand, float amplitude = 0.3f, float duration = 0.05f)
        {
            XRController device = hand == Hand.Left ? XRController.leftHand : XRController.rightHand;
            (device as XRControllerWithRumble)?.SendImpulse(amplitude, duration);
        }
    }
}
