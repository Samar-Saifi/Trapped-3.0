using System;
using UnityEngine;

[RequireComponent(typeof(FirstPersonController))]
public class ParkourAbilities : MonoBehaviour
{
    [Header("Surfaces")]
    [SerializeField] LayerMask obstacleMask = ~0;
    [SerializeField] LayerMask wallRunMask = ~0;

    [Header("Double Jump")]
    public bool enableDoubleJump = true;
    [SerializeField, ShowIfRange(1, 3, nameof(enableDoubleJump))] int maxAirJumps = 1;
    [SerializeField, ShowIfRange(0.3f, 3f, nameof(enableDoubleJump))] float doubleJumpHeight = 1.1f;

    [Header("Slide")]
    public bool enableSlide = true;
    [SerializeField, ShowIfRange(2f, 15f, nameof(enableSlide))] float slideMinEntrySpeed = 6f;
    [SerializeField, ShowIfRange(0f, 10f, nameof(enableSlide))] float slideBoost = 2.5f;
    [SerializeField, ShowIfRange(5f, 25f, nameof(enableSlide))] float slideMaxSpeed = 12f;
    [SerializeField, ShowIfRange(0.5f, 20f, nameof(enableSlide))] float slideFriction = 5f;
    [SerializeField, ShowIfRange(0.5f, 10f, nameof(enableSlide))] float slideEndSpeed = 3f;
    [SerializeField, ShowIfRange(0.2f, 3f, nameof(enableSlide))] float slideMaxDuration = 1.2f;
    [SerializeField, ShowIfRange(0f, 120f, nameof(enableSlide))] float slideSteerDegreesPerSecond = 40f;
    [SerializeField, ShowIfRange(0f, 30f, nameof(enableSlide))] float slideSlopeAcceleration = 12f;
    [SerializeField, ShowIfRange(0f, 3f, nameof(enableSlide))] float slideCooldown = 0.4f;

    [Header("Wall Running")]
    public bool enableWallRun = true;
    [SerializeField, ShowIfRange(0f, 15f, nameof(enableWallRun))] float wallRunMinEntrySpeed = 5f;
    [SerializeField, ShowIfRange(2f, 20f, nameof(enableWallRun))] float wallRunSpeed = 8f;
    [SerializeField, ShowIfRange(0.2f, 6f, nameof(enableWallRun))] float wallRunMaxDuration = 2f;
    [SerializeField, ShowIfRange(0f, 1f, nameof(enableWallRun))] float wallRunGravityScale = 0.1f;
    [SerializeField, ShowIfRange(0f, 10f, nameof(enableWallRun))] float wallStickForce = 3f;
    [SerializeField, ShowIfRange(0.1f, 1.5f, nameof(enableWallRun))] float wallCheckDistance = 0.6f;
    [SerializeField, ShowIfRange(0f, 4f, nameof(enableWallRun))] float wallRunMinHeight = 0.3f;
    [SerializeField, ShowIfRange(0f, 2f, nameof(enableWallRun))] float wallRunCooldown = 0.35f;
    [SerializeField, ShowIfRange(0f, 1f, nameof(enableWallRun))] float wallRunMinAlongRatio = 0.2f;
    [SerializeField, ShowIf(nameof(enableWallRun))] bool wallRunRequiresForwardInput = false;
    [SerializeField, ShowIf(nameof(enableWallRun))] bool wallRunRestoresAirJumps = true;
    [SerializeField, ShowIfRange(0f, 10f, nameof(enableWallRun))] float wallRunMaxFallSpeed = 1.5f;

    [Header("Wall Jump")]
    public bool enableWallJump = true;
    [SerializeField, ShowIfRange(0.3f, 3f, nameof(enableWallJump))] float wallJumpHeight = 1.2f;
    [SerializeField, ShowIfRange(0f, 15f, nameof(enableWallJump))] float wallJumpAwaySpeed = 7f;
    [SerializeField, ShowIfRange(0f, 15f, nameof(enableWallJump))] float wallJumpForwardSpeed = 4f;
    [SerializeField, ShowIfRange(0, 6, nameof(enableWallJump))] int maxWallJumps = 3;
    [SerializeField, ShowIf(nameof(enableWallJump))] bool wallJumpFromAnyWall = true;
    [SerializeField, ShowIfRange(0.1f, 1.5f, nameof(enableWallJump), nameof(wallJumpFromAnyWall))] float wallJumpDetectDistance = 0.6f;
    [SerializeField, ShowIf(nameof(enableWallJump))] bool wallJumpRestoresAirJumps = true;

    [Header("Vaulting")]
    public  bool enableVault = true;
    [SerializeField, ShowIfRange(0.2f, 1f, nameof(enableVault))] float vaultMinHeight = 0.5f;
    [SerializeField, ShowIfRange(0.6f, 1.6f, nameof(enableVault))] float vaultMaxHeight = 1.2f;
    [SerializeField, ShowIfRange(0.2f, 1.5f, nameof(enableVault))] float vaultReach = 0.8f;
    [SerializeField, ShowIfRange(0.1f, 1.5f, nameof(enableVault))] float vaultDuration = 0.4f;
    [SerializeField, ShowIfRange(0f, 10f, nameof(enableVault))] float vaultMinSpeed = 2f;
    [SerializeField, ShowIfRange(0f, 12f, nameof(enableVault))] float vaultExitSpeed = 4f;

    [Header("Ledge Grab")]
    public  bool enableLedgeGrab = true;
    [SerializeField, ShowIfRange(0.2f, 1.5f, nameof(enableLedgeGrab))] float ledgeGrabReach = 0.8f;
    [SerializeField, ShowIfRange(0f, 1f, nameof(enableLedgeGrab))] float ledgeGrabAboveHead = 0.5f;
    [SerializeField, ShowIfRange(0.05f, 0.6f, nameof(enableLedgeGrab))] float ledgeGrabTime = 0.15f;
    [SerializeField, ShowIfRange(0.2f, 2f, nameof(enableLedgeGrab))] float ledgePullUpDuration = 0.6f;
    [SerializeField, ShowIfRange(0f, 3f, nameof(enableLedgeGrab))] float ledgeDropCooldown = 0.6f;
    [SerializeField, ShowIf(nameof(enableLedgeGrab))] bool ledgeAutoPullUp;
    [SerializeField, ShowIf(nameof(enableLedgeGrab))] bool ledgeRequiresForwardInput = true;
    [SerializeField, ShowIf(nameof(enableLedgeGrab))] bool ledgeRequiresJumpInput = false;
    [SerializeField, ShowIf(nameof(enableLedgeGrab))] bool ledgeGrabRestoresAirJumps = true;

    [Header("Debug")]
    [SerializeField] bool drawGizmos = true;

    public event Action<int> DoubleJumped;
    public event Action SlideStarted, SlideEnded;
    public event Action WallRunStarted, WallRunEnded, WallJumped;
    public event Action VaultStarted, LedgeGrabbed, LedgeClimbStarted;

    public float WallRunSide => c != null && c.State == PlayerState.WallRunning ? wallSide : 0f;

    struct Probe
    {
        public Vector3 wallPoint, wallNormal, topPoint, standFeet;
    }

    FirstPersonController c;
    int airJumpsUsed, wallJumpsUsed;
    float slideCooldownTimer, wallCooldownTimer, ledgeCooldownTimer;

    Vector3 slideDir; float slideSpeed, slideTimer;
    Vector3 wallNormal, wallRunDir; float wallSide, wallRunTimer;
    Vector3 climbStart, climbMid, climbEnd, climbExit; float climbT, climbDuration;
    Vector3 hangStart, hangFeet, hangStandFeet; float hangBlendT;
    Probe lastProbe; bool lastProbeValid;

    Vector3 cachedHVel; float cachedHVelTimer;
    readonly Vector3[] probeDirs = new Vector3[6];
    readonly Vector3[] wallJumpDirs = new Vector3[4];

    void Awake()
    {
        c = GetComponent<FirstPersonController>();
        obstacleMask &= ~(1 << gameObject.layer);
        wallRunMask &= ~(1 << gameObject.layer);
    }

    void OnValidate()
    {
        vaultMaxHeight = Mathf.Max(vaultMaxHeight, vaultMinHeight + 0.05f);
        slideEndSpeed = Mathf.Min(slideEndSpeed, slideMinEntrySpeed - 0.5f);
    }

    public void Tick(float dt)
    {
        slideCooldownTimer -= dt;
        wallCooldownTimer -= dt;
        ledgeCooldownTimer -= dt;

        if (c.IsGrounded) { airJumpsUsed = 0; wallJumpsUsed = 0; }

        CacheAirVelocity(dt);

        switch (c.State)
        {
            case PlayerState.Vaulting:
            case PlayerState.LedgeClimbing: TickClimb(dt); return;
            case PlayerState.LedgeHanging:  TickHang(dt);  return;
            case PlayerState.WallRunning:   TickWallRun(dt); return;
            case PlayerState.Sliding:       TickSlide(dt); return;
        }

        if (TryStartVault())     { TickClimb(dt); return; }
        if (TryStartLedgeGrab()) { TickHang(dt); return; }
        if (TryStartWallRun())   { TickWallRun(dt); return; }
        if (TryStartSlide())     { TickSlide(dt); }
    }

    void CacheAirVelocity(float dt)
    {
        Vector3 v = c.HorizontalVelocity;
        if (c.IsGrounded || v.sqrMagnitude >= cachedHVel.sqrMagnitude)
        {
            cachedHVel = v;
            cachedHVelTimer = 0.25f;
        }
        else
        {
            cachedHVelTimer -= dt;
            if (cachedHVelTimer <= 0f) cachedHVel = v;
        }
    }

    public bool TryJumpOverride()
    {
        if (c.State == PlayerState.WallRunning) return TryWallJump(wallNormal, wallRunDir);
        if (c.State != PlayerState.Normal && c.State != PlayerState.Sliding) return false;

        if (c.IsGrounded) return false;
        return TryWallJumpFromNearbyWall();
    }

    public bool TryDoubleJump()
    {
        if (!enableDoubleJump || c.IsGrounded || airJumpsUsed >= maxAirJumps) return false;
        if (c.State == PlayerState.WallRunning) EndWallRun();

        airJumpsUsed++;
        c.SetVerticalVelocity(c.JumpVelocityFor(doubleJumpHeight));
        DoubleJumped?.Invoke(airJumpsUsed);
        return true;
    }

    bool TryStartSlide()
    {
        if (!enableSlide || !c.IsGrounded || slideCooldownTimer > 0f) return false;
        if (!c.InputHandler.CrouchPressed || c.HorizontalSpeed < slideMinEntrySpeed) return false;

        slideDir = FlatDir(c.HorizontalVelocity);
        slideSpeed = Mathf.Min(c.HorizontalSpeed + slideBoost, slideMaxSpeed);
        slideTimer = 0f;
        c.State = PlayerState.Sliding;
        SlideStarted?.Invoke();
        return true;
    }

    void TickSlide(float dt)
    {
        slideTimer += dt;

        Vector2 move = c.InputHandler.Move;
        if (slideSteerDegreesPerSecond > 0f && move.sqrMagnitude > 0.01f)
        {
            Vector3 right = Vector3.Cross(c.Up, c.Forward);
            Vector3 wish = FlatDir(c.Forward * move.y + right * move.x);
            if (wish != Vector3.zero)
                slideDir = Vector3.RotateTowards(slideDir, wish, slideSteerDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
        }

        slideSpeed -= slideFriction * dt;
        float slopeAngle = Vector3.Angle(c.GroundNormal, c.Up);
        if (slideSlopeAcceleration > 0f && slopeAngle > 1f)
        {
            Vector3 downhill = FlatDir(Vector3.ProjectOnPlane(-c.Up, c.GroundNormal));
            slideSpeed += slideSlopeAcceleration * Mathf.Sin(slopeAngle * Mathf.Deg2Rad) * Vector3.Dot(slideDir, downhill) * dt;
        }
        slideSpeed = Mathf.Clamp(slideSpeed, 0f, slideMaxSpeed);
        c.SetHorizontalVelocity(slideDir * slideSpeed);

        bool released = !c.CrouchToggleMode && !c.InputHandler.CrouchHeld;
        if (!c.IsGrounded || slideSpeed <= slideEndSpeed || slideTimer >= slideMaxDuration || released)
        {
            c.State = PlayerState.Normal;
            slideCooldownTimer = slideCooldown;
            SlideEnded?.Invoke();
            return;
        }

        c.ForceCrouch = true;
    }

    bool IsVerticalWall(Vector3 normal) => Mathf.Abs(Vector3.Dot(normal, c.Up)) < 0.3f;

    bool DetectWall(out RaycastHit best)
    {
        best = default;
        Vector3 fwd = FlatDir(c.Forward);
        if (fwd == Vector3.zero) return false;
        Vector3 right = Vector3.Cross(c.Up, fwd);

        probeDirs[0] = right;
        probeDirs[1] = -right;
        probeDirs[2] = fwd;
        probeDirs[3] = (fwd + right).normalized;
        probeDirs[4] = (fwd - right).normalized;
        probeDirs[5] = FlatDir(cachedHVel);

        float dist = c.Radius + wallCheckDistance;
        float bestDist = float.MaxValue;
        bool found = false;

        foreach (Vector3 d in probeDirs)
        {
            if (d == Vector3.zero) continue;
            if (Physics.Raycast(c.CapsuleCenter, d, out RaycastHit h, dist, wallRunMask, QueryTriggerInteraction.Ignore)
                && IsVerticalWall(h.normal) && h.distance < bestDist)
            {
                best = h; bestDist = h.distance; found = true;
            }
        }
        return found;
    }

    bool TryStartWallRun()
    {
        if (!enableWallRun || c.IsGrounded || wallCooldownTimer > 0f) return false;

        float speed = cachedHVel.magnitude;
        if (speed < wallRunMinEntrySpeed) return false;
        if (wallRunRequiresForwardInput && c.InputHandler.Move.y < 0.1f) return false;
        if (wallRunMinHeight > 0f &&
            Physics.Raycast(c.CapsuleCenter, -c.Up, c.Height * 0.5f + wallRunMinHeight, c.GroundMask, QueryTriggerInteraction.Ignore))
            return false;
        if (!DetectWall(out RaycastHit hit)) return false;

        Vector3 n = FlatDir(hit.normal);
        if (n == Vector3.zero) return false;
        if (Vector3.Dot(cachedHVel, n) > speed * 0.3f) return false;   

        Vector3 dir = FlatDir(Vector3.ProjectOnPlane(cachedHVel, n));
        if (dir == Vector3.zero) return false;                            
        if (Vector3.Dot(cachedHVel, dir) / speed < wallRunMinAlongRatio) return false;

        wallNormal = n;
        wallRunDir = dir;
        wallSide = Vector3.Dot(-n, Vector3.Cross(c.Up, c.Forward)) > 0f ? 1f : -1f;
        wallRunTimer = 0f;

        c.SetVerticalVelocity(Mathf.Max(c.VerticalVelocity, 0f)); 
        c.State = PlayerState.WallRunning;
        if (wallRunRestoresAirJumps) airJumpsUsed = 0;
        WallRunStarted?.Invoke();
        return true;
    }

    void TickWallRun(float dt)
    {
        wallRunTimer += dt;
        var input = c.InputHandler;

        bool stillOnWall = Physics.Raycast(c.CapsuleCenter, -wallNormal, out RaycastHit hit,
                               c.Radius + wallCheckDistance + 0.2f, wallRunMask, QueryTriggerInteraction.Ignore)
                           && IsVerticalWall(hit.normal);

        if (!stillOnWall || c.IsGrounded || wallRunTimer > wallRunMaxDuration || input.CrouchPressed ||
            (wallRunRequiresForwardInput && input.Move.y < 0.1f))
        {
            EndWallRun();
            return;
        }

        wallNormal = FlatDir(hit.normal);
        Vector3 newDir = Vector3.Cross(wallNormal, c.Up);
        wallRunDir = Vector3.Dot(newDir, wallRunDir) >= 0f ? newDir : -newDir;

        float along = Mathf.MoveTowards(Mathf.Max(0f, Vector3.Dot(c.HorizontalVelocity, wallRunDir)), wallRunSpeed, 30f * dt);
        c.SetHorizontalVelocity(wallRunDir * along - wallNormal * wallStickForce);

        float vy = c.VerticalVelocity - Mathf.Abs(c.Gravity) * wallRunGravityScale * dt;
        c.SetVerticalVelocity(Mathf.Max(vy, -wallRunMaxFallSpeed));
    }

    void EndWallRun()
    {
        c.State = PlayerState.Normal;
        wallCooldownTimer = wallRunCooldown;
        WallRunEnded?.Invoke();
    }

    bool CanWallJump() => enableWallJump && (maxWallJumps <= 0 || wallJumpsUsed < maxWallJumps);

    bool TryWallJump(Vector3 normal, Vector3 along)
    {
        if (!CanWallJump()) return false;
        return PerformWallJump(normal, along);
    }

    bool TryWallJumpFromNearbyWall()
    {
        if (!wallJumpFromAnyWall || !CanWallJump()) return false;

        Vector3 fwd = c.Forward;
        Vector3 right = Vector3.Cross(c.Up, fwd);
        wallJumpDirs[0] = right;
        wallJumpDirs[1] = -right;
        wallJumpDirs[2] = fwd;
        wallJumpDirs[3] = -fwd;

        float dist = c.Radius + wallJumpDetectDistance;
        float best = float.MaxValue;
        RaycastHit bestHit = default;
        bool found = false;

        foreach (Vector3 d in wallJumpDirs)
        {
            if (Physics.Raycast(c.CapsuleCenter, d, out RaycastHit h, dist, obstacleMask, QueryTriggerInteraction.Ignore)
                && IsVerticalWall(h.normal) && h.distance < best)
            {
                best = h.distance; bestHit = h; found = true;
            }
        }
        if (!found) return false;

        Vector3 n = FlatDir(bestHit.normal);
        Vector3 along = FlatDir(Vector3.ProjectOnPlane(fwd, n));
        return PerformWallJump(n, along);
    }

    bool PerformWallJump(Vector3 normal, Vector3 along)
    {
        wallJumpsUsed++;
        float alongSpeed = Mathf.Max(wallJumpForwardSpeed, Vector3.Dot(c.HorizontalVelocity, along));
        c.SetHorizontalVelocity(normal * wallJumpAwaySpeed + along * alongSpeed);
        c.SetVerticalVelocity(c.JumpVelocityFor(wallJumpHeight));
        if (wallJumpRestoresAirJumps) airJumpsUsed = 0;
        if (c.State == PlayerState.WallRunning) EndWallRun();
        wallCooldownTimer = Mathf.Max(wallCooldownTimer, wallRunCooldown);
        WallJumped?.Invoke();
        return true;
    }

    bool ProbeObstacle(Vector3 dir, float reach, float minHeight, float maxHeight, out Probe probe)
    {
        probe = default;
        Vector3 up = c.Up;
        Vector3 feet = c.FeetPosition;
        float radius = c.Radius;

        Vector3 origin = feet + up * Mathf.Max(0.15f, minHeight * 0.6f);
        if (!Physics.SphereCast(origin, 0.1f, dir, out RaycastHit wall, radius + reach, obstacleMask, QueryTriggerInteraction.Ignore))
            return false;
        if (!IsVerticalWall(wall.normal)) return false;
        if (Vector3.Dot(wall.normal, -dir) < 0.5f) return false;

        Vector3 inward = -FlatDir(wall.normal);
        Vector3 topOrigin = wall.point + inward * (radius + 0.1f);
        topOrigin = Vector3.ProjectOnPlane(topOrigin, up) + up * (Vector3.Dot(feet, up) + maxHeight + 0.1f);
        float castDist = maxHeight + 0.1f - minHeight;
        if (!Physics.Raycast(topOrigin, -up, out RaycastHit top, castDist, obstacleMask, QueryTriggerInteraction.Ignore))
            return false;
        if (Vector3.Dot(top.normal, up) < 0.7f) return false;

        float height = Vector3.Dot(top.point - feet, up);
        if (height < minHeight || height > maxHeight) return false;

        Vector3 standFeet = top.point + up * 0.03f;
        Vector3 bottom = standFeet + up * (radius + 0.03f);
        Vector3 topSphere = standFeet + up * (c.Height - radius);
        if (Physics.CheckCapsule(bottom, topSphere, radius * 0.9f, obstacleMask, QueryTriggerInteraction.Ignore))
            return false;

        probe = new Probe
        {
            wallPoint = wall.point, wallNormal = FlatDir(wall.normal),
            topPoint = top.point, standFeet = standFeet
        };
        lastProbe = probe; lastProbeValid = true;
        return true;
    }

    bool TryStartVault()
    {
        if (!enableVault || c.IsGrounded) return false;
        if (c.InputHandler.Move.y <= 0.1f) return false;
        if (c.HorizontalSpeed < vaultMinSpeed * 0.5f) return false;
        if (!ProbeObstacle(c.Forward, vaultReach, vaultMinHeight, vaultMaxHeight, out Probe p)) return false;

        StartClimb(p.standFeet, vaultDuration, PlayerState.Vaulting, c.Forward * vaultExitSpeed);
        VaultStarted?.Invoke();
        return true;
    }

    bool TryStartLedgeGrab()
    {
        if (!enableLedgeGrab || c.IsGrounded || ledgeCooldownTimer > 0f) return false;
        if (c.VerticalVelocity > 1.5f) return false;   
        if (ledgeRequiresForwardInput && c.InputHandler.Move.y < 0.1f) return false;
        if (ledgeRequiresJumpInput && !c.InputHandler.JumpHeld) return false;

        float stand = c.StandHeight;
        if (!ProbeObstacle(c.Forward, ledgeGrabReach, stand * 0.7f, stand + ledgeGrabAboveHead, out Probe p)) return false;

        Vector3 up = c.Up;
        Vector3 flat = Vector3.ProjectOnPlane(p.wallPoint + p.wallNormal * (c.Radius + 0.05f), up);
        hangFeet = flat + up * (Vector3.Dot(p.topPoint, up) + 0.1f - c.Height);
        hangStandFeet = p.standFeet;
        hangStart = c.FeetPosition;
        hangBlendT = 0f;

        c.BeginScriptedMove();
        c.State = PlayerState.LedgeHanging;
        if (ledgeGrabRestoresAirJumps) airJumpsUsed = 0;
        LedgeGrabbed?.Invoke();
        return true;
    }

    void TickHang(float dt)
    {
        hangBlendT += dt / Mathf.Max(0.01f, ledgeGrabTime);
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(hangBlendT));
        c.SetFeetPosition(Vector3.Lerp(hangStart, hangFeet, t));
        if (hangBlendT < 1f) return;

        var input = c.InputHandler;
        if (input.CrouchPressed || input.Move.y < -0.5f)
        {
            c.EndScriptedMove(Vector3.zero);
            c.State = PlayerState.Normal;
            ledgeCooldownTimer = ledgeDropCooldown;
            return;
        }

        if (input.JumpPressed || ledgeAutoPullUp)
        {
            StartClimb(hangStandFeet, ledgePullUpDuration, PlayerState.LedgeClimbing, Vector3.zero);
            LedgeClimbStarted?.Invoke();
        }
    }

    public void SetAutoLedgePullUp(bool value)
    {
        ledgeAutoPullUp = value;
    }

    public void SetLedgeRequiresJumpInput(bool value)
    {
        ledgeRequiresJumpInput = value;
    }

    void StartClimb(Vector3 endFeet, float duration, PlayerState state, Vector3 exitVelocity)
    {
        Vector3 up = c.Up;
        climbStart = c.FeetPosition;
        climbEnd = endFeet;
        climbMid = Vector3.ProjectOnPlane(climbStart, up) + up * (Vector3.Dot(endFeet, up) + 0.05f);
        climbExit = exitVelocity;
        climbDuration = Mathf.Max(0.05f, duration);
        climbT = 0f;

        if (!c.ScriptedMoveActive) c.BeginScriptedMove();
        c.State = state;
    }

    void TickClimb(float dt)
    {
        climbT += dt / climbDuration;
        float t = Mathf.Clamp01(climbT);
        const float split = 0.55f;

        Vector3 p = t < split
            ? Vector3.Lerp(climbStart, climbMid, Mathf.SmoothStep(0f, 1f, t / split))
            : Vector3.Lerp(climbMid, climbEnd, Mathf.SmoothStep(0f, 1f, (t - split) / (1f - split)));
        c.SetFeetPosition(p);

        if (t >= 1f)
        {
            c.EndScriptedMove(climbExit);
            c.State = PlayerState.Normal;
        }
    }

    static Vector3 FlatDir(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero;
    }

    // ═════════════ Gizmos ═════════════
    void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;
        bool play = Application.isPlaying && c != null;
        Vector3 up = play ? c.Up : Vector3.up;
        Vector3 feet = play ? c.FeetPosition : transform.position;
        float radius = play ? c.Radius : 0.35f;
        float height = play ? c.Height : 1.8f;
        float stand = play ? c.StandHeight : 1.8f;
        Vector3 fwd = transform.forward;
        Vector3 right = Vector3.Cross(up, fwd);
        Vector3 center = feet + up * (height * 0.5f);

        if (enableWallRun)
        {
            Gizmos.color = Color.cyan;
            float d = radius + wallCheckDistance;
            Gizmos.DrawRay(center, right * d);
            Gizmos.DrawRay(center, -right * d);
            Gizmos.DrawRay(center, fwd * d);
            Gizmos.DrawRay(center, (fwd + right).normalized * d);
            Gizmos.DrawRay(center, (fwd - right).normalized * d);
            if (play && cachedHVel.sqrMagnitude > 0.01f)
            {
                Gizmos.color = new Color(0f, 1f, 1f, 0.4f);
                Gizmos.DrawRay(center, FlatDir(cachedHVel) * d);
            }
        }
        if (enableWallJump && wallJumpFromAnyWall)
        {
            Gizmos.color = Color.yellow;
            Vector3 o = center + up * 0.15f;
            float d = radius + wallJumpDetectDistance;
            Gizmos.DrawRay(o, right * d); Gizmos.DrawRay(o, -right * d);
            Gizmos.DrawRay(o, fwd * d);   Gizmos.DrawRay(o, -fwd * d);
        }
        if (enableVault)
        {
            Gizmos.color = Color.green;
            DrawProbeBand(feet, up, fwd, radius + vaultReach, vaultMinHeight, vaultMaxHeight);
        }
        if (enableLedgeGrab)
        {
            Gizmos.color = Color.magenta;
            DrawProbeBand(feet, up, fwd, radius + ledgeGrabReach, stand * 0.7f, stand + ledgeGrabAboveHead);
        }
        if (play && lastProbeValid)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(lastProbe.topPoint, 0.07f);
            Gizmos.DrawWireSphere(lastProbe.wallPoint, 0.05f);
            Gizmos.DrawLine(lastProbe.wallPoint, lastProbe.topPoint);
        }
    }

    static void DrawProbeBand(Vector3 feet, Vector3 up, Vector3 fwd, float dist, float minH, float maxH)
    {
        Vector3 a = feet + up * minH, b = feet + up * maxH;
        Gizmos.DrawLine(a, a + fwd * dist);
        Gizmos.DrawLine(b, b + fwd * dist);
        Gizmos.DrawLine(a + fwd * dist, b + fwd * dist);
    }
}