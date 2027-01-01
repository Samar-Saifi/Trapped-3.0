using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum PlayerState { Normal, Sliding, WallRunning, Vaulting, LedgeHanging, LedgeClimbing }

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class FirstPersonController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] PlayerInputHandler inputHandler;
    [SerializeField] ParkourAbilities parkour;

    [Header("Environment")]
    [SerializeField] LayerMask groundMask = ~0;
    [SerializeField, Range(0.02f, 0.5f)] float groundCheckDistance = 0.1f;

    [Header("Walking")]
    [SerializeField, Range(0.5f, 15f)] float walkSpeed = 5f;

    [Header("Sprint")]
    [SerializeField] bool enableSprint = true;
    [SerializeField, ShowIfRange(1f, 20f, nameof(enableSprint))] float sprintSpeed = 8f;
    [SerializeField, ShowIf(nameof(enableSprint))] bool sprintRequiresForwardInput = true;
    [SerializeField, ShowIf(nameof(enableSprint))] bool sprintToggleMode;

    [Header("Acceleration")]
    [SerializeField] bool enableAcceleration = true;
    [SerializeField, ShowIfRange(1f, 200f, nameof(enableAcceleration))] float groundAcceleration = 60f;
    [SerializeField, ShowIfRange(1f, 200f, nameof(enableAcceleration))] float groundDeceleration = 70f;

    [Header("Air Control")]
    [SerializeField] bool enableAirControl = true;
    [SerializeField, ShowIfRange(0f, 100f, nameof(enableAirControl))] float airAcceleration = 20f;

    [Header("Jump")]
    [SerializeField] bool enableJump = true;
    [SerializeField, ShowIfRange(0.2f, 4f, nameof(enableJump))] float jumpHeight = 1.3f;
    [SerializeField, ShowIf(nameof(enableJump))] bool enableCoyoteTime = true;
    [SerializeField, ShowIfRange(0.01f, 0.4f, nameof(enableJump), nameof(enableCoyoteTime))] float coyoteTime = 0.12f;
    [SerializeField, ShowIf(nameof(enableJump))] bool enableJumpBuffer = true;
    [SerializeField, ShowIfRange(0.01f, 0.4f, nameof(enableJump), nameof(enableJumpBuffer))] float jumpBufferTime = 0.15f;

   [Header("Gravity")]
    [SerializeField, Range(5f, 60f)] float gravity = 15f;
    [SerializeField, Range(5f, 100f)] float terminalVelocity = 50f;
    [SerializeField, Range(0f, 10f)] float groundStickVelocity = 2f;
    [SerializeField] bool enableVariableGravity = true;
    [SerializeField, ShowIfRange(1f, 4f, nameof(enableVariableGravity))] float fallGravityMultiplier = 1.6f;
    [SerializeField, ShowIf(nameof(enableVariableGravity))] bool enableJumpCut = true;
    [SerializeField, ShowIfRange(1f, 6f, nameof(enableVariableGravity), nameof(enableJumpCut))] float jumpCutMultiplier = 2.5f;

    [Header("Gravity Shift (flip / left / right)")]
    [SerializeField] bool enableGravityFlip = true;
    [SerializeField, ShowIf(nameof(enableGravityFlip))] bool flipWithKey = true;
    [SerializeField, ShowIf(nameof(enableGravityFlip))] bool enableSidewaysGravity = true;
    [SerializeField, ShowIfRange(0f, 5f, nameof(enableGravityFlip))] float flipCooldown = 0.5f;

    [Header("Crouch")]
    [SerializeField] bool enableCrouch = true;
    [SerializeField, ShowIfRange(0.5f, 8f, nameof(enableCrouch))] float crouchSpeed = 2.5f;
    [SerializeField, ShowIf(nameof(enableCrouch))] bool crouchToggleMode;
    [SerializeField, Range(0.6f, 1.6f)] float crouchHeight = 1.1f;
    [SerializeField, Range(1f, 30f)] float crouchTransitionSpeed = 8f;
    [SerializeField] bool enableUncrouchCheck = true;
    [SerializeField, ShowIfRange(0f, 0.3f, nameof(enableUncrouchCheck))] float uncrouchClearance = 0.05f;

    [Header("Slope Handling")]
    [SerializeField] bool enableSlopeHandling = true;
    [SerializeField, ShowIfRange(10f, 89f, nameof(enableSlopeHandling))] float slopeLimit = 45f;
    [SerializeField, ShowIfRange(0f, 60f, nameof(enableSlopeHandling))] float slopeSlideAcceleration = 20f;
    [SerializeField] bool enableGroundSnap = true;
    [SerializeField, ShowIfRange(0.05f, 1f, nameof(enableGroundSnap))] float groundSnapDistance = 0.3f;

    [Header("Step Up")]
    [SerializeField] bool enableStepUp = true;
    [SerializeField, ShowIfRange(0.05f, 0.5f, nameof(enableStepUp))] float stepHeight = 0.3f;

    [Header("Head Bonk")]
    [SerializeField] bool enableHeadBonk = true;
    [SerializeField, ShowIfRange(0f, 1f, nameof(enableHeadBonk))] float headBonkBounce = 0.1f;

    [Header("Moving Platforms")]
    [SerializeField] bool inheritPlatformVelocityOnJump = true;

    [Header("Debug")]
    [SerializeField] bool drawGizmos = true;

    public event Action Jumped;
    public event Action<float> Landed;          
    public event Action HeadBonked;
    public event Action<bool> CrouchChanged;
    public event Action<Vector3> GravityChanged; 

    public bool IsGrounded { get; private set; }
    public bool OnSteepSlope { get; private set; }
    public Vector3 GroundNormal { get; private set; } = Vector3.up;
    public Vector3 Up { get; private set; } = Vector3.up;
    public Vector3 Facing { get; private set; } = Vector3.forward;   
    public PlayerState State { get; set; }
    public bool ScriptedMoveActive { get; private set; }

    public bool ForceCrouch { get; set; }

    public bool JumpPressed => jumpLatch;
    public bool CrouchPressed => crouchLatch;

    public bool IsGravityInverted => Vector3.Dot(Up, Vector3.up) < -0.5f;
    public Vector3 Forward => Facing;
    public Vector3 Right => Vector3.Cross(Up, Facing);
    public PlayerInputHandler InputHandler => inputHandler;
    public ParkourAbilities Parkour => parkour;
    public LayerMask GroundMask => groundMask;
    public float Radius => col.radius;
    public float Height => col.height;
    public float StandHeight => standHeight;
    public Vector3 CapsuleCenter => transform.TransformPoint(col.center);
    public Vector3 FeetPosition => transform.position;          
    public Vector3 HorizontalVelocity => horizontalVelocity;
    public float HorizontalSpeed => horizontalVelocity.magnitude;
    public float VerticalVelocity => verticalVelocity;
    public float Gravity => gravity;
    public float TerminalVelocity => terminalVelocity;
    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => enableSprint ? sprintSpeed : walkSpeed;
    public bool IsCrouching => isCrouchTarget;
    public bool CrouchToggleMode => enableCrouch && crouchToggleMode;
    public bool IsSprinting => enableSprint && sprintIntent && !isCrouchTarget &&
                               (!sprintRequiresForwardInput || inputHandler.Move.y > 0.1f);
    
    //Temporary Variable to reset position
    private Vector3 position;

    Rigidbody rb;
    CapsuleCollider col;
    private GravityDeviceController gravityDevice;
    Vector3 horizontalVelocity;       
    float verticalVelocity;          
    float standHeight;
    bool isCrouchTarget, crouchIntent, sprintIntent, wasGrounded, jumpPressedThisStep;
    bool jumpLatch, crouchLatch, sprintLatch, flipLatch, leftLatch, rightLatch;
    float jumpBufferTimer, coyoteTimer, ignoreGroundTimer, nextFlipTime, peakFallSpeed, groundGap;

    Transform groundTransform;
    Rigidbody groundRb;
    Vector3 lastGroundLocalPoint;
    Vector3 lastGroundWorldPoint;
    Vector3 platformVelocity;

    bool JumpRequested => jumpPressedThisStep || jumpBufferTimer > 0f;
    bool CanGroundJump => IsGrounded || (enableCoyoteTime && coyoteTimer > 0f);

    float CurrentMaxSpeed
    {
        get
        {
            if (isCrouchTarget) return crouchSpeed;
            if (IsSprinting) return sprintSpeed;
            return walkSpeed;
        }
    }

    Vector3 BodyVelocity
    {
        set
        {
            rb.linearVelocity = value;
        }
    }

    void Reset()
    {
        var r = GetComponent<Rigidbody>();
        if (r)
        {
            r.useGravity = false;
            r.constraints = RigidbodyConstraints.FreezeRotation;
            r.interpolation = RigidbodyInterpolation.Interpolate;
            r.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        var c = GetComponent<CapsuleCollider>();
        if (c)
        {
            c.direction = 1; c.height = 1.8f; c.radius = 0.35f; c.center = new Vector3(0f, 0.9f, 0f);
        }
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();
        if (!inputHandler) inputHandler = GetComponent<PlayerInputHandler>();
        if (!parkour) parkour = GetComponent<ParkourAbilities>();
        gravityDevice = GetComponent<GravityDeviceController>();
        if (!inputHandler) Debug.LogError("FirstPersonController needs a PlayerInputHandler.", this);
        
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        col.direction = 1;
        standHeight = col.height;
        crouchHeight = Mathf.Clamp(crouchHeight, col.radius * 2f + 0.05f, standHeight);
        col.center = new Vector3(0f, col.height * 0.5f, 0f);

        var mat = new PhysicsMaterial("PlayerNoFriction")
        { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
          frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
        col.sharedMaterial = mat;

        groundMask &= ~(1 << gameObject.layer);   

        Up = Vector3.up;
        Facing = Vector3.ProjectOnPlane(transform.forward, Up);
        if (Facing.sqrMagnitude < 1e-4f) Facing = Vector3.forward;
        Facing.Normalize();
        
        position = transform.position;
    }

    void Update()
    {
        if (inputHandler.JumpPressed) jumpLatch = true;
        if (inputHandler.CrouchPressed) crouchLatch = true;
        if (inputHandler.SprintPressed) sprintLatch = true;
        if (inputHandler.GravityFlipPressed) flipLatch = true;
        if (inputHandler.GravityLeftPressed) leftLatch = true;
        if (inputHandler.GravityRightPressed) rightLatch = true;
    }

    public void AddYaw(float degrees)
    {
        Facing = (Quaternion.AngleAxis(degrees, Up) * Facing).normalized;
    }

    void FixedUpdate()
    {
        SimulateUpdate(Time.fixedDeltaTime);
        jumpLatch = crouchLatch = sprintLatch = flipLatch = leftLatch = rightLatch = false;
    }

    void SimulateUpdate(float dt)
    {
        ForceCrouch = false;

        ReadInputIntent(dt);
        HandleGravityInput();
        GroundCheck(dt);

        if (parkour != null) parkour.Tick(dt);

        rb.MoveRotation(Quaternion.LookRotation(Facing, Up));
        if (ScriptedMoveActive) return;      

        UpdateCrouch(dt);
        UpdateHorizontal(dt);
        HandleJump();
        UpdateVertical(dt);
        if (enableStepUp && IsGrounded) TryStepUp();
        ApplyVelocity(dt);
    }

    void ReadInputIntent(float dt)
    {
        Vector2 move = inputHandler.Move;

        if (!enableSprint) sprintIntent = false;
        else if (sprintToggleMode)
        {
            if (sprintLatch) sprintIntent = !sprintIntent;
            if (move.sqrMagnitude < 0.01f) sprintIntent = false;
        }
        else sprintIntent = inputHandler.SprintHeld;

        if (!enableCrouch) crouchIntent = false;
        else if (crouchToggleMode) { if (crouchLatch) crouchIntent = !crouchIntent; }
        else crouchIntent = inputHandler.CrouchHeld;

        jumpPressedThisStep = jumpLatch;
        if (jumpLatch && enableJumpBuffer) jumpBufferTimer = jumpBufferTime;
        else jumpBufferTimer -= dt;
    }

    void ConsumeJump() { jumpPressedThisStep = false; jumpLatch = false; jumpBufferTimer = 0f; }

    void HandleGravityInput()
    {
        if (!enableGravityFlip)
            return;

        bool gravityKeyPressed =
            (flipWithKey && flipLatch) ||
            (enableSidewaysGravity && (leftLatch || rightLatch));

        if (!gravityKeyPressed)
            return;

        if (gravityDevice == null)
            gravityDevice = GetComponent<GravityDeviceController>();

        if (gravityDevice == null)
        {
            Debug.LogError("[Gravity Debug] GravityDeviceController NOT FOUND!");
            return;
        }

        Debug.Log(
            $"[Gravity Debug] Input detected. Device unlocked: {gravityDevice.IsUnlocked}"
        );

        if (!gravityDevice.IsUnlocked)
        {
            Debug.LogWarning("[Gravity Debug] Device is still LOCKED!");
            return;
        }

        if (flipWithKey && flipLatch)
        {
            Debug.Log("[Gravity Debug] G accepted.");
            SetGravityUp(-Up);
            return;
        }

        if (!enableSidewaysGravity)
            return;

        if (leftLatch)
        {
            Debug.Log("[Gravity Debug] Z accepted.");
            SetGravityUp(Right);
        }
        else if (rightLatch)
        {
            Debug.Log("[Gravity Debug] X accepted.");
            SetGravityUp(-Right);
        }
    }
    
    void GroundCheck(float dt)
    {
        wasGrounded = IsGrounded;
        ignoreGroundTimer -= dt;
        IsGrounded = false;
        OnSteepSlope = false;
        GroundNormal = Up;
        groundGap = 0f;

        if (!ScriptedMoveActive && ignoreGroundTimer <= 0f && verticalVelocity <= 0.1f)
        {
            float r = col.radius * 0.95f;
            float snap = (enableGroundSnap && wasGrounded) ? groundSnapDistance : 0f;
            float dist = col.height * 0.5f - r + groundCheckDistance + snap;

            if (Physics.SphereCast(CapsuleCenter, r, -Up, out RaycastHit hit, dist, groundMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 normal = hit.normal;
                if (Physics.Raycast(hit.point + Up * 0.05f, -Up, out RaycastHit rh, 0.25f, groundMask, QueryTriggerInteraction.Ignore))
                    normal = rh.normal;

                float angle = Vector3.Angle(normal, Up);
                bool walkable = !enableSlopeHandling || angle <= slopeLimit;
                IsGrounded = walkable;
                OnSteepSlope = !walkable;
                GroundNormal = normal;
                groundGap = Mathf.Max(0f, hit.distance + r - col.height * 0.5f);

                if (walkable)
                    UpdatePlatformTracking(hit.transform, dt);
            }
        }

        if (IsGrounded)
        {
            coyoteTimer = enableCoyoteTime ? coyoteTime : 0f;
            if (!wasGrounded && peakFallSpeed > 0.5f) Landed?.Invoke(peakFallSpeed);
            peakFallSpeed = 0f;
        }
        else
        {
            if (wasGrounded)
                TransferPlatformMomentum(includeUpward: false);

            ClearPlatformTracking();
            coyoteTimer -= dt;
            peakFallSpeed = Mathf.Max(peakFallSpeed, -verticalVelocity);
        }
    }

    void UpdatePlatformTracking(Transform hitTransform, float dt)
    {
        if (hitTransform == null)
        {
            ClearPlatformTracking();
            return;
        }

        if (hitTransform == groundTransform && dt > 0f)
        {
            if (groundRb != null && !groundRb.isKinematic)
            {
                platformVelocity = groundRb.GetPointVelocity(FeetPosition);
            }
            else
            {
                Vector3 currentWorldPoint = groundTransform.TransformPoint(lastGroundLocalPoint);
                platformVelocity = (currentWorldPoint - lastGroundWorldPoint) / dt;
            }
        }
        else
        {
            groundTransform = hitTransform;
            groundRb = hitTransform.GetComponentInParent<Rigidbody>();
            platformVelocity = Vector3.zero;
        }

        lastGroundLocalPoint = groundTransform.InverseTransformPoint(FeetPosition);
        lastGroundWorldPoint = FeetPosition;
    }

    void TransferPlatformMomentum(bool includeUpward)
    {
        if (!inheritPlatformVelocityOnJump || platformVelocity.sqrMagnitude < 0.0001f)
            return;

        horizontalVelocity += Vector3.ProjectOnPlane(platformVelocity, Up);
        if (includeUpward)
        {
            float upVel = Vector3.Dot(platformVelocity, Up);
            if (upVel > 0f) verticalVelocity += upVel;
        }
    }

    void ClearPlatformTracking()
    {
        groundTransform = null;
        groundRb = null;
        platformVelocity = Vector3.zero;
    }

    void UpdateCrouch(float dt)
    {
        bool want = (enableCrouch && crouchIntent) || ForceCrouch;
        if (!want && isCrouchTarget && enableUncrouchCheck && !CanStand()) want = true;

        if (want != isCrouchTarget)
        {
            isCrouchTarget = want;
            CrouchChanged?.Invoke(want);
        }

        float target = isCrouchTarget ? crouchHeight : standHeight;
        if (!Mathf.Approximately(col.height, target))
        {
            float h = Mathf.MoveTowards(col.height, target, crouchTransitionSpeed * dt);
            col.height = h;
            col.center = new Vector3(0f, h * 0.5f, 0f);   
        }
    }

    bool CanStand()
    {
        float r = col.radius * 0.95f;
        Vector3 feet = FeetPosition;
        Vector3 bottom = feet + Up * (r + 0.02f);
        Vector3 top = feet + Up * (standHeight - r + uncrouchClearance);
        return !Physics.CheckCapsule(bottom, top, r, groundMask, QueryTriggerInteraction.Ignore);
    }

    void UpdateHorizontal(float dt)
    {
        Vector2 move = inputHandler.Move;
        Vector3 wish = Facing * move.y + Right * move.x;
        if (wish.sqrMagnitude > 1f) wish.Normalize();

        if (OnSteepSlope)
        {
            Vector3 downhill = Flat(Vector3.ProjectOnPlane(-Up, GroundNormal));
            float uphill = Vector3.Dot(wish, -downhill);
            if (uphill > 0f) wish += downhill * uphill;                  
            horizontalVelocity += downhill * (slopeSlideAcceleration * dt);
        }

        float maxSpeed = CurrentMaxSpeed;

        if (IsGrounded)
        {
            Vector3 target = wish * maxSpeed;
            if (enableAcceleration)
            {
                float rate = target.magnitude >= horizontalVelocity.magnitude ? groundAcceleration : groundDeceleration;
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, target, rate * dt);
            }
            else horizontalVelocity = target;
        }
        else if (enableAirControl && wish.sqrMagnitude > 0.0001f)
        {
            float prevSpeed = horizontalVelocity.magnitude;
            horizontalVelocity += wish * (airAcceleration * dt);
            float limit = Mathf.Max(prevSpeed, maxSpeed);
            if (horizontalVelocity.magnitude > limit) horizontalVelocity = horizontalVelocity.normalized * limit;
        }
    }

    void HandleJump()
    {
        if (!JumpRequested) return;

        if (parkour != null && parkour.TryJumpOverride()) { ConsumeJump(); return; }

        if (enableJump && CanGroundJump)
        {
            DoJump(jumpHeight);
            ConsumeJump();
            return;
        }

        if (parkour != null && parkour.TryDoubleJump()) ConsumeJump();
    }

    void DoJump(float height)
    {
        verticalVelocity = JumpVelocityFor(height);
        TransferPlatformMomentum(includeUpward: true);
        ClearPlatformTracking();
        IsGrounded = false;
        ignoreGroundTimer = 0.1f;
        coyoteTimer = 0f;
        Jumped?.Invoke();
    }
    
    void UpdateVertical(float dt)
    {
        if (IsGrounded && verticalVelocity <= 0f)
        {
            verticalVelocity = -groundStickVelocity;
            return;
        }

        float g = gravity;
        if (enableVariableGravity)
        {
            if (verticalVelocity < 0f) g *= fallGravityMultiplier;
            else if (enableJumpCut && !inputHandler.JumpHeld) g *= jumpCutMultiplier;
        }
        verticalVelocity = Mathf.Max(verticalVelocity - g * dt, -terminalVelocity);
    }

    void TryStepUp()
    {
        if (horizontalVelocity.magnitude < 0.5f) return;
        Vector3 dir = Flat(horizontalVelocity);
        if (dir == Vector3.zero) return;

        float r = col.radius;
        Vector3 feet = FeetPosition;
        float reach = r + 0.15f;

        if (!Physics.Raycast(feet + Up * 0.05f, dir, out RaycastHit low, reach, groundMask, QueryTriggerInteraction.Ignore)) return;
        if (Mathf.Abs(Vector3.Dot(low.normal, Up)) > 0.3f) return;      
        Vector3 upper = feet + Up * (stepHeight + 0.05f);
        if (Physics.Raycast(upper, dir, reach + 0.05f, groundMask, QueryTriggerInteraction.Ignore)) return;

        Vector3 downOrigin = upper + dir * (low.distance + 0.1f);
        if (!Physics.Raycast(downOrigin, -Up, out RaycastHit top, stepHeight + 0.05f, groundMask, QueryTriggerInteraction.Ignore)) return;
        if (Vector3.Dot(top.normal, Up) < 0.7f) return;

        float rise = Vector3.Dot(top.point - feet, Up);
        if (rise <= 0.01f || rise > stepHeight) return;

        Vector3 bottom = feet + Up * (rise + r + 0.02f);
        Vector3 topSphere = feet + Up * (rise + col.height - r);
        if (Physics.CheckCapsule(bottom, topSphere, r * 0.9f, groundMask, QueryTriggerInteraction.Ignore)) return;

        rb.position = feet + Up * (rise + 0.02f);
        Physics.SyncTransforms();
    }

    void ApplyVelocity(float dt)
    {
        Vector3 v;
        if (IsGrounded && verticalVelocity <= 0f)
        {
            Vector3 along = Vector3.ProjectOnPlane(horizontalVelocity, GroundNormal);
            if (along.sqrMagnitude > 1e-4f) along = along.normalized * horizontalVelocity.magnitude;
            v = along - GroundNormal * groundStickVelocity;
            if (enableGroundSnap && groundGap > 0.01f) v -= Up * Mathf.Min(groundGap / dt, 10f);
            v += platformVelocity;
        }
        else v = horizontalVelocity + Up * verticalVelocity;

        BodyVelocity = v;
    }

    void OnCollisionEnter(Collision collision) => HandleContacts(collision);
    void OnCollisionStay(Collision collision) => HandleContacts(collision);

    void HandleContacts(Collision collision)
    {
        if (ScriptedMoveActive) return;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 n = collision.GetContact(i).normal;
            float up = Vector3.Dot(n, Up);

            if (up < -0.7f)
            {
                if (enableHeadBonk && verticalVelocity > 0f)
                {
                    verticalVelocity = Mathf.Min(0f, -verticalVelocity * headBonkBounce);
                    HeadBonked?.Invoke();
                }
            }
            else if (Mathf.Abs(up) < 0.7f) 
            {
                Vector3 flatN = Flat(n);
                float into = Vector3.Dot(horizontalVelocity, flatN);
                if (into < 0f) horizontalVelocity -= flatN * into;
            }
        }
    }

    public bool CanFlipGravity =>
        enableGravityFlip && !ScriptedMoveActive && Time.time >= nextFlipTime &&
        (State == PlayerState.Normal || State == PlayerState.Sliding);


    public void SetGravityUp(Vector3 newUp)
    {
        if (newUp.sqrMagnitude < 1e-6f) return;
        newUp.Normalize();
        if (Vector3.Dot(newUp, Up) > 0.9999f || !CanFlipGravity) return;

        Vector3 oldUp = Up;
        Vector3 center = CapsuleCenter;
        Vector3 worldVel = IsGrounded ? horizontalVelocity : horizontalVelocity + oldUp * verticalVelocity;

        Up = newUp;
        Vector3 f = Vector3.ProjectOnPlane(Facing, Up);
        if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(oldUp, Up);   
        Facing = f.normalized;

        Quaternion rot = Quaternion.LookRotation(Facing, Up);
        Vector3 pos = center - rot * col.center;
        transform.SetPositionAndRotation(pos, rot);
        rb.position = pos;
        rb.rotation = rot;
        Physics.SyncTransforms();

        horizontalVelocity = Vector3.ProjectOnPlane(worldVel, Up);
        verticalVelocity = Vector3.Dot(worldVel, Up);
        IsGrounded = false;
        ClearPlatformTracking();
        GroundNormal = Up;
        coyoteTimer = 0f;
        peakFallSpeed = 0f;
        ignoreGroundTimer = 0.05f;
        nextFlipTime = Time.time + flipCooldown;
        GravityChanged?.Invoke(Up);
    }

    public float JumpVelocityFor(float height) => Mathf.Sqrt(2f * gravity * Mathf.Max(0.01f, height));

    public void SetHorizontalVelocity(Vector3 v) => horizontalVelocity = Vector3.ProjectOnPlane(v, Up);
    public void SetVerticalVelocity(float v) => verticalVelocity = v;

    public void AddImpulse(Vector3 impulse)
    {
        float up = Vector3.Dot(impulse, Up);
        verticalVelocity += up;
        horizontalVelocity += Vector3.ProjectOnPlane(impulse, Up);
        if (up > 0.01f) { IsGrounded = false; ignoreGroundTimer = 0.1f; }
    }

    public void BeginScriptedMove()
    {
        ClearPlatformTracking();
        ScriptedMoveActive = true;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        BodyVelocity = Vector3.zero;
        rb.isKinematic = true;
    }

    public void EndScriptedMove(Vector3 exitHorizontalVelocity)
    {
        rb.isKinematic = false;
        ScriptedMoveActive = false;
        horizontalVelocity = Vector3.ProjectOnPlane(exitHorizontalVelocity, Up);
        verticalVelocity = 0f;
        peakFallSpeed = 0f;
        BodyVelocity = horizontalVelocity;
    }

    public void SetFeetPosition(Vector3 feet) => rb.position = feet;

    public Vector3 Flat(Vector3 v)
    {
        v = Vector3.ProjectOnPlane(v, Up);
        return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero;
    }
    
    public void SetSprintSpeed(float speed) => sprintSpeed = speed;

    void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;
        var c = col ? col : GetComponent<CapsuleCollider>();
        if (!c) return;

        bool play = Application.isPlaying;
        Vector3 up = play ? Up : transform.up;
        Vector3 center = transform.TransformPoint(c.center);
        float r = c.radius * 0.95f;
        float dist = c.height * 0.5f - r + groundCheckDistance;

        Gizmos.color = play && IsGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(center - up * dist, r);

        if (enableGroundSnap)
        {
            Gizmos.color = new Color(1f, 0.92f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(center - up * (dist + groundSnapDistance), r);
        }

        Vector3 feet = transform.position;
        if (enableUncrouchCheck)
        {
            float h = play ? standHeight : c.height;
            Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.8f);
            Gizmos.DrawWireSphere(feet + up * (r + 0.02f), r);
            Gizmos.DrawWireSphere(feet + up * (h - r + uncrouchClearance), r);
        }

        if (enableStepUp)
        {
            Vector3 fwd = play ? Facing : transform.forward;
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.9f);
            Gizmos.DrawRay(feet + up * 0.05f, fwd * (c.radius + 0.15f));
            Gizmos.DrawRay(feet + up * (stepHeight + 0.05f), fwd * (c.radius + 0.2f));
        }

        if (play && (IsGrounded || OnSteepSlope))
        {
            Gizmos.color = OnSteepSlope ? Color.red : Color.blue;
            Gizmos.DrawRay(feet, GroundNormal);
        }
    }
}