using UnityEngine;
using UnityEngine.InputSystem;

namespace MeasVRe
{
    /// <summary>
    /// Lets the user move around. Add this component to the XR rig.
    /// The thumbstick of the pointer hand (the right hand by default) moves the user forward and backward in
    /// the direction they are looking, and turns the user in steps (snap turn) when pushed left or right. The
    /// thumbstick of the other hand also turns.
    /// While the palette with the menus is up, that thumbstick flips through the menus instead. The
    /// hands are swapped for left-handed users, see <see cref="HandRoles"/>. In the Unity Editor the
    /// W, A, S, D keys move and the Q and E keys turn.
    /// </summary>
    public class RigNavigation : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField]
        [Tooltip("Speed in metres per second when the thumbstick is fully pushed.")]
        float moveSpeed = 1.5f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("The thumbstick must be pushed further than this before the user moves.")]
        float moveDeadZone = 0.15f;

        [Header("Snap turn")]
        [SerializeField]
        [Tooltip("Angle in degrees of one turn.")]
        float turnAngle = 45f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("The thumbstick must be pushed sideways further than this to turn.")]
        float turnActivation = 0.75f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("The thumbstick must return closer to the center than this before the next turn is possible.")]
        float turnRelease = 0.4f;

        InputAction moveKeys;
        InputAction turnKeys;

        Transform head;
        bool turned;

        void Awake()
        {
            // The actions are created in code so that they do not have to be configured in the editor.
            // Keyboard fallback for testing in the editor.
            moveKeys = new InputAction("Move (keyboard)", InputActionType.Value);
            moveKeys.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/w")
                    .With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a")
                    .With("Right", "<Keyboard>/d");

            turnKeys = new InputAction("Turn (keyboard)", InputActionType.Value);
            turnKeys.AddCompositeBinding("1DAxis")
                    .With("Negative", "<Keyboard>/q")
                    .With("Positive", "<Keyboard>/e");
        }

        void OnEnable()
        {
            moveKeys.Enable();
            turnKeys.Enable();
        }

        void OnDisable()
        {
            moveKeys.Disable();
            turnKeys.Disable();
        }

        void OnDestroy()
        {
            moveKeys.Dispose();
            turnKeys.Dispose();
        }

        void Update()
        {
            if (head == null)
            {
                if (Camera.main == null)
                    return;

                head = Camera.main.transform;
            }

            Move();
            Turn();
        }

        // Continuous movement relative to where the user is looking, at a constant height.
        void Move()
        {
            HandRoles roles = HandRoles.instance;
            // Only forward and backward on the pointer stick; left and right turn (see Turn).
            Vector2 stick = roles != null ? roles.ReadStick(roles.pointerHand) : Vector2.zero;
            Vector2 input = new Vector2(0f, stick.y) + moveKeys.ReadValue<Vector2>();
            if (input.magnitude < moveDeadZone)
                return;

            input = Vector2.ClampMagnitude(input, 1f);

            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.ProjectOnPlane(head.up, Vector3.up);

            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            transform.position += (forward * input.y + right * input.x) * (moveSpeed * Time.deltaTime);
        }

        // Turn by a fixed angle each time the thumbstick is pushed to the side.
        void Turn()
        {
            HandRoles roles = HandRoles.instance;

            // Left and right on the pointer stick turn. The other stick also turns, unless the palette is up and
            // uses it for flipping through the menus.
            Vector2 stick = roles != null ? roles.ReadStick(roles.pointerHand) : Vector2.zero;
            if (roles != null && !PaletteCarousel.visible)
            {
                Vector2 other = roles.ReadStick(roles.paletteHand);
                if (other.magnitude > stick.magnitude)
                    stick = other;
            }

            float x = stick.x + turnKeys.ReadValue<float>();

            if (turned)
            {
                if (Mathf.Abs(x) < turnRelease)
                    turned = false;

                return;
            }

            if (Mathf.Abs(x) > turnActivation && Mathf.Abs(x) > Mathf.Abs(stick.y))
            {
                // Rotate around the user's head so that the user stays in place.
                transform.RotateAround(head.position, Vector3.up, Mathf.Sign(x) * turnAngle);
                turned = true;
            }
        }
    }
}
