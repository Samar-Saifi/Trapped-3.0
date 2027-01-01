using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-200)]
public class PlayerInputHandler : MonoBehaviour
{
    [SerializeField] bool lockCursor = true;

    InputAction moveAction, lookAction, jumpAction, sprintAction, crouchAction, interactAction, flipAction, gravLeftAction, gravRightAction, guideAction;
    
    public Vector2 Move => moveAction.ReadValue<Vector2>();
    public Vector2 Look => lookInputEnabled ? lookAction.ReadValue<Vector2>() : Vector2.zero;
    public bool LookIsGamepad => lookAction.activeControl != null && lookAction.activeControl.device is Gamepad;
    public bool LookEnabled => (!lockCursor || Cursor.lockState == CursorLockMode.Locked) && !IsGamePaused;

    // Interaction also checks LookEnabled. Gate rotation input without invalidating focus.
    private bool lookInputEnabled = true;
    public bool SetLookEnabled(bool enabled)
    {
        bool previous = lookInputEnabled;
        lookInputEnabled = enabled;
        return previous;
    }

    static bool IsGamePaused => GameManager.Instance != null && GameManager.Instance.IsPaused;

    public bool JumpPressed => jumpAction.WasPressedThisFrame();
    public bool JumpHeld => jumpAction.IsPressed();
    public bool SprintPressed => sprintAction.WasPressedThisFrame();
    public bool SprintHeld => sprintAction.IsPressed();
    public bool CrouchPressed => crouchAction.WasPressedThisFrame();
    public bool CrouchHeld => crouchAction.IsPressed();
    public bool InteractPressed => interactAction.WasPressedThisFrame();
    public bool InteractHeld => interactAction.IsPressed();
    public bool GravityFlipPressed => flipAction.WasPressedThisFrame();
    public bool GuidePressed => guideAction != null && guideAction.WasPressedThisFrame();
    
    public bool GravityLeftPressed => gravLeftAction.WasPressedThisFrame();
    public bool GravityRightPressed => gravRightAction.WasPressedThisFrame();

    void Awake()
    {
        moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        moveAction.AddBinding("<Gamepad>/leftStick");

        lookAction = new InputAction("Look", InputActionType.Value, expectedControlType: "Vector2");
        lookAction.AddBinding("<Mouse>/delta");
        lookAction.AddBinding("<Gamepad>/rightStick");

        jumpAction = new InputAction("Jump", InputActionType.Button);
        jumpAction.AddBinding("<Keyboard>/space");
        jumpAction.AddBinding("<Gamepad>/buttonSouth");

        sprintAction = new InputAction("Sprint", InputActionType.Button);
        sprintAction.AddBinding("<Keyboard>/leftShift");
        sprintAction.AddBinding("<Gamepad>/leftStickPress");

        crouchAction = new InputAction("Crouch", InputActionType.Button);
        crouchAction.AddBinding("<Keyboard>/leftCtrl");
        crouchAction.AddBinding("<Keyboard>/c");
        crouchAction.AddBinding("<Gamepad>/buttonEast");

        interactAction = new InputAction("Interact", InputActionType.Button);
        interactAction.AddBinding("<Keyboard>/e");
        interactAction.AddBinding("<Gamepad>/buttonWest");

        flipAction = new InputAction("GravityFlip", InputActionType.Button);
        flipAction.AddBinding("<Keyboard>/g");
        
        gravLeftAction = new InputAction("GravityLeft", InputActionType.Button);
        gravLeftAction.AddBinding("<Keyboard>/z");
        gravRightAction = new InputAction("GravityRight", InputActionType.Button);
        gravRightAction.AddBinding("<Keyboard>/x");

        guideAction = new InputAction("Guide", InputActionType.Button, "<Keyboard>/h");
    }

    void OnEnable()
    {
        moveAction.Enable(); lookAction.Enable(); jumpAction.Enable();
        sprintAction.Enable(); crouchAction.Enable(); interactAction.Enable(); flipAction.Enable();
        gravLeftAction.Enable(); gravRightAction.Enable(); guideAction.Enable();
        SetCursor(lockCursor);
    }

    void OnDisable()
    {
        moveAction.Disable(); lookAction.Disable(); jumpAction.Disable();
        sprintAction.Disable(); crouchAction.Disable(); interactAction.Disable(); flipAction.Disable();
        gravLeftAction.Disable(); gravRightAction.Disable(); guideAction.Disable();
        SetCursor(false);
    }

    void OnDestroy()
    {
        moveAction.Dispose(); lookAction.Dispose(); jumpAction.Dispose();
        sprintAction.Dispose(); crouchAction.Dispose(); interactAction.Dispose(); flipAction.Dispose();
        gravLeftAction.Dispose(); gravRightAction.Dispose(); guideAction.Dispose();
    }

    void Update()
    {
        if (!lockCursor || IsGamePaused) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            SetCursor(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                 && Cursor.lockState != CursorLockMode.Locked)
            SetCursor(true);
    }

    static void SetCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
