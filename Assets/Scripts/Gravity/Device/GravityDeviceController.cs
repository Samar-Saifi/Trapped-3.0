using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class GravityDeviceController : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private FirstPersonController playerController;

    [Header("Device Settings")]
    [SerializeField] private bool deviceEnabled = true;

    [SerializeField] private bool startsUnlocked = false;

    private InputAction activateAction;
    private bool activationQueued;
    private bool isUnlocked;

    public event Action<bool> GravityStateChanged;

    public bool IsGravityInverted { get; private set; }

    public bool IsUnlocked => isUnlocked;

    public bool CanActivate =>
        deviceEnabled &&
        isUnlocked &&
        playerController != null &&
        playerController.CanFlipGravity;

    private void Awake()
    {
        if (playerController == null)
            playerController = GetComponent<FirstPersonController>();

        if (playerController == null)
            Debug.LogError("Gravity Device: FirstPersonController not found!", this);

        if (playerController != null)
            IsGravityInverted = playerController.IsGravityInverted;

        isUnlocked = startsUnlocked;

        activateAction = new InputAction(
            "Activate Gravity Device",
            InputActionType.Button,
            "<Keyboard>/f"
        );
    }

    private void OnEnable()
    {
        activateAction?.Enable();

        if (playerController != null)
            playerController.GravityChanged += HandleGravityChanged;
    }

    private void OnDisable()
    {
        activateAction?.Disable();

        if (playerController != null)
            playerController.GravityChanged -= HandleGravityChanged;
    }

    private void OnDestroy()
    {
        activateAction?.Dispose();
    }

    private void Update()
    {
        if (!deviceEnabled || !isUnlocked || activateAction == null)
            return;

        if (activateAction.WasPressedThisFrame())
            activationQueued = true;
    }

    private void FixedUpdate()
    {
        if (!activationQueued)
            return;

        activationQueued = false;

        if (!CanActivate)
            return;

        Vector3 targetUp = playerController.IsGravityInverted
            ? Vector3.up
            : Vector3.down;

        playerController.SetGravityUp(targetUp);
    }

    public void UnlockDevice()
    {
        if (isUnlocked)
            return;

        isUnlocked = true;

        Debug.Log("GRAVITY DEVICE ACQUIRED!", this);
    }

    private void HandleGravityChanged(Vector3 newUp)
    {
        bool inverted = Vector3.Dot(newUp, Vector3.down) > 0.5f;

        if (IsGravityInverted == inverted)
            return;

        IsGravityInverted = inverted;

        GravityStateChanged?.Invoke(inverted);
    }
}