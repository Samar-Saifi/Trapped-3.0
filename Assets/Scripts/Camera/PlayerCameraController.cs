using UnityEngine;

[DefaultExecutionOrder(-100)]
public class PlayerCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] PlayerInputHandler inputHandler;
    [SerializeField] FirstPersonController controller;
    [SerializeField] Camera playerCamera;

    [Header("Look")]
    [SerializeField, Range(0.01f, 1f)] float mouseSensitivity = 0.12f;
    [SerializeField] bool invertY;
    [SerializeField, Range(0.05f, 1.5f)] float gravityShiftDuration = 0.45f;

    [Header("Wall Run Tilt")]
    [SerializeField] bool enableWallRunTilt = true;
    [SerializeField, ShowIfRange(0f, 30f, nameof(enableWallRunTilt))] float wallRunTiltAngle = 12f;
    [SerializeField, ShowIfRange(1f, 30f, nameof(enableWallRunTilt))] float tiltSmoothing = 10f;

    [Header("Sprint FOV Change")]
    [SerializeField] bool enableFOVChange = true;
    [SerializeField, ShowIfRange(0f, 30f, nameof(enableFOVChange))] float fovAmount = 10f;
    [SerializeField, ShowIfRange(1f, 30f, nameof(enableFOVChange))] float fovSmoothing = 8f;

    [Header("Landing Dip")]
    [SerializeField] bool enableLandingDip = true;
    [SerializeField, ShowIfRange(0f, 15f, nameof(enableLandingDip))] float minImpactSpeed = 4f;
    [SerializeField, ShowIfRange(0f, 0.1f, nameof(enableLandingDip))] float dipPerSpeed = 0.012f;
    [SerializeField, ShowIfRange(0f, 1f, nameof(enableLandingDip))] float maxDip = 0.6f;
    [SerializeField, ShowIfRange(0.02f, 0.6f, nameof(enableLandingDip))] float dipRecoverTime = 0.15f;
    
    float pitch;
    float tilt, baseFov, currentFov;
    float landDip, landDipVel;
    float bobPhase, bobWeight;

    bool shiftPending;
    float shiftT = 1f;
    Vector3 shiftPosOffset, lastPos;
    Quaternion shiftRotOffset = Quaternion.identity, lastRot = Quaternion.identity;

    void Awake()
    {
        if (!controller) controller = GetComponent<FirstPersonController>();
        if (!inputHandler) inputHandler = GetComponent<PlayerInputHandler>();
        if (!playerCamera) playerCamera = GetComponentInChildren<Camera>();
        baseFov = currentFov = playerCamera.fieldOfView;
    }

    void OnEnable()
    {
        controller.Landed += OnLanded;
        controller.GravityChanged += OnGravityChanged;
    }

    void OnDisable()
    {
        controller.Landed -= OnLanded;
        controller.GravityChanged -= OnGravityChanged;
    }

    void OnGravityChanged(Vector3 newUp) => shiftPending = true;

    void OnLanded(float impactSpeed)
    {
        if (!enableLandingDip || impactSpeed < minImpactSpeed) return;
        landDip = Mathf.Clamp((impactSpeed - minImpactSpeed) * dipPerSpeed, 0f, maxDip);
        landDipVel = 0f;
    }

    void Update()
    {
        if (!inputHandler.LookEnabled) return;

        float dt = Time.deltaTime;
        Vector2 look = inputHandler.Look;
        Vector2 delta = look * mouseSensitivity;

        controller.AddYaw(delta.x);                       
        pitch -= delta.y * (invertY ? -1f : 1f);
        pitch = Mathf.Clamp(pitch, -85, 85);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 up = controller.Up;

        Vector3 pos = controller.transform.position + up * (controller.Height - 0.15f);

        landDip = Mathf.SmoothDamp(landDip, 0f, ref landDipVel, dipRecoverTime);
        pos -= up * landDip;

        float speed = controller.HorizontalSpeed;

        float wallSide = (enableWallRunTilt && controller.Parkour != null) ? controller.Parkour.WallRunSide : 0f;
        tilt = Mathf.Lerp(tilt, wallSide * wallRunTiltAngle, 1f - Mathf.Exp(-tiltSmoothing * dt));

        Quaternion rot = Quaternion.LookRotation(controller.Facing, up) * Quaternion.Euler(pitch, 0f, tilt);

        if (shiftPending)
        {
            shiftPending = false;
            shiftPosOffset = lastPos - pos;
            shiftRotOffset = lastRot * Quaternion.Inverse(rot);
            shiftT = 0f;
        }
        if (shiftT < 1f)
        {
            shiftT = Mathf.Min(1f, shiftT + dt / Mathf.Max(0.01f, gravityShiftDuration));
            float e = Mathf.SmoothStep(0f, 1f, shiftT);
            pos += shiftPosOffset * (1f - e);
            rot = Quaternion.Slerp(shiftRotOffset, Quaternion.identity, e) * rot;
        }

        playerCamera.transform.SetPositionAndRotation(pos, rot);
        lastPos = pos;
        lastRot = rot;

        float targetFov = baseFov;
        if (enableFOVChange)
            targetFov += fovAmount * Mathf.InverseLerp(controller.WalkSpeed, controller.SprintSpeed, speed);
        currentFov = Mathf.Lerp(currentFov, targetFov, 1f - Mathf.Exp(-fovSmoothing * dt));
        playerCamera.fieldOfView = currentFov;
    }
}