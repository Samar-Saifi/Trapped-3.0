using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-200)]
public class PlayerInputHandler : MonoBehaviour
{
    [SerializeField] bool lockCursor = true;

    InputAction moveAction, lookAction, jumpAction, sprintAction, crouchAction, flipAction, gravLeftAction, gravRightAction;
    
    public Vector2 Move => moveAction.ReadValue<Vector2>();
    public Vector2 Look => lookAction.ReadValue<Vector2>();
    public bool LookIsGamepad => lookAction.activeControl != null && lookAction.activeControl.device is Gamepad;
    public bool LookEnabled => !lockCursor || Cursor.lockState == CursorLockMode.Locked;

    public bool JumpPressed => jumpAction.WasPressedThisFrame();
    public bool JumpHeld => jumpAction.IsPressed();
    public bool SprintPressed => sprintAction.WasPressedThisFrame();
    public bool SprintHeld => sprintAction.IsPressed();
    public bool CrouchPressed => crouchAction.WasPressedThisFrame();
    public bool CrouchHeld => crouchAction.IsPressed();
    public bool GravityFlipPressed => flipAction.WasPressedThisFrame();
    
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

        flipAction = new InputAction("GravityFlip", InputActionType.Button);
        flipAction.AddBinding("<Keyboard>/g");
        
        gravLeftAction = new InputAction("GravityLeft", InputActionType.Button);
        gravLeftAction.AddBinding("<Keyboard>/z");
        gravRightAction = new InputAction("GravityRight", InputActionType.Button);
        gravRightAction.AddBinding("<Keyboard>/x");
    }

    void OnEnable()
    {
        moveAction.Enable(); lookAction.Enable(); jumpAction.Enable();
        sprintAction.Enable(); crouchAction.Enable(); flipAction.Enable();
        SetCursor(lockCursor);
    }

    void OnDisable()
    {
        moveAction.Disable(); lookAction.Disable(); jumpAction.Disable();
        sprintAction.Disable(); crouchAction.Disable(); flipAction.Disable();
        gravLeftAction.Enable(); gravRightAction.Enable();
        gravLeftAction.Disable(); gravRightAction.Disable();
        SetCursor(false);
    }

    void OnDestroy()
    {
        moveAction.Dispose(); lookAction.Dispose(); jumpAction.Dispose();
        sprintAction.Dispose(); crouchAction.Dispose(); flipAction.Dispose();
        gravLeftAction.Dispose(); gravRightAction.Dispose();
    }

    void Update()
    {
        if (!lockCursor) return;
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