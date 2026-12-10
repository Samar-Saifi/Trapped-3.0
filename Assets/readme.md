# Trapped 3.0 Project Guide

**Unity Version:** `6000.0.78f1` | **Render Pipeline:** URP (`17.0.4`) | **Input:** Unity Input System (`1.19.0`)

This document explains how the player movement and parkour architecture works, and how to keep the repository clean and maintainable.

---

## 1. Project Structure

```text
Assets/
├── Editor/
│   └── ShowIfDrawer.cs               # Custom PropertyDrawer for [ShowIf] / [ShowIfRange]
├── Prefabs/
│   └── Player.prefab                 # Pre-configured Player prefab (Layer: Player)
├── Scenes/
│   ├── SampleScene.unity             # Base template scene
│   └── Test.unity                    # Movement & parkour test playground
├── Scripts/
│   ├── Camera/
│   │   └── PlayerCameraController.cs # Look, FOV, landing dip, wall-run tilt, gravity-shift smoothing
│   ├── Helper/
│   │   └── ShowIfAttribute.cs        # Conditional Inspector attributes
│   ├── Movement/
│   │   ├── FirstPersonController.cs  # Core physics, ground/slope/step handling, gravity frame, states
│   │   └── ParkourAbilities.cs       # Double jump, slide, wall-run, wall-jump, vault, ledge grab/climb
│   └── PlayerInputHandler.cs         # InputAction setup, bindings, and cursor lock management
├── Settings/                         # URP assets, renderers, and volume profiles
└── TutorialInfo/ & Readme.asset      # Default Unity URP template assets
```

### Player Prefab Hierarchy (`Assets/Prefabs/Player.prefab`)
- **`Player`** (Layer `3: Player`): `Rigidbody`, `CapsuleCollider` (`height = 1.8`, `radius = 0.35`, `center = (0, 0.9, 0)`), `FirstPersonController`, `PlayerCameraController`, `PlayerInputHandler`, `ParkourAbilities`.
- **`Visuals`** (Layer `3: Player`): Capsule mesh and collider for visual representation.
- **`Main Camera`** (`MainCamera` tag, local pos `(0, 1.5, 0)`): URP camera driven by `PlayerCameraController`.

---

## 2. How the Movement System Works

The movement stack is split into four decoupled components with explicit script execution ordering:

1. **`PlayerInputHandler`** (`[DefaultExecutionOrder(-200)]`)
2. **`PlayerCameraController`** (`[DefaultExecutionOrder(-100)]`)
3. **`FirstPersonController`** (default execution order)
4. **`ParkourAbilities`** (ticked directly by `FirstPersonController`)

### A. Input (`PlayerInputHandler.cs`)
`PlayerInputHandler` builds `InputAction` instances in `Awake()` using the Unity Input System and exposes clean properties (`Move`, `Look`, `JumpPressed`, `JumpHeld`, `SprintPressed`, `SprintHeld`, `CrouchPressed`, `CrouchHeld`, `GravityFlipPressed`, `GravityLeftPressed`, `GravityRightPressed`).

Default bindings:
- **Move:** `WASD` / Gamepad Left Stick
- **Look:** Mouse Delta / Gamepad Right Stick
- **Jump:** `Space` / Gamepad South
- **Sprint:** `Left Shift` / Gamepad Left Stick Press
- **Crouch / Slide:** `Left Ctrl` or `C` / Gamepad East
- **Gravity Shift:** `G` (invert `180°`), `Z` (shift left), `X` (shift right)
- **Cursor Lock:** `Escape` unlocks cursor; Left Mouse Button re-locks it when `lockCursor` is enabled.

> **Note:** `FirstPersonController.Update()` currently also listens directly to `Keyboard.current.rKey.wasPressedThisFrame` as a temporary debug reset to teleport the player back to its starting `position`.

### B. Core Physics & Orientation (`FirstPersonController.cs`)
`FirstPersonController` runs custom kinematic-style velocity control on a dynamic `Rigidbody`:
- Disables `Rigidbody.useGravity`, freezes Rigidbody rotation, enables `Interpolate` and `ContinuousDynamic` collision detection, and assigns a zero-friction `PhysicsMaterial("PlayerNoFriction")` at runtime so the capsule never snags on walls.
- Automatically removes `gameObject.layer` from `groundMask` in `Awake()`.
- Tracks a custom orientation basis instead of assuming world Y is always up:
  - `Up` — current gravity-up normal (defaults to `Vector3.up`, changed via `SetGravityUp(Vector3)`).
  - `Facing` / `Forward` — horizontal look direction projected onto the plane perpendicular to `Up`.
  - `Right` — `Vector3.Cross(Up, Facing)`.

#### Frame & Physics Pipeline
1. **`Update()` (Input Latching):** Single-frame button presses (`JumpPressed`, `CrouchPressed`, `SprintPressed`, gravity keys) are latched into boolean flags so `FixedUpdate()` never drops inputs between render frames.
2. **`FixedUpdate()` → `SimulateUpdate(dt)`:**
   - Resets `ForceCrouch = false`.
   - `ReadInputIntent(dt)` — evaluates hold/toggle sprint & crouch intent and updates `jumpBufferTimer`.
   - `HandleGravityInput()` — calls `SetGravityUp(...)` when gravity-shift keys are pressed (subject to `flipCooldown` and `CanFlipGravity`).
   - `GroundCheck(dt)` — `SphereCast` + surface `Raycast` along `-Up` (with optional `groundSnapDistance`), sets `IsGrounded`, `OnSteepSlope`, `GroundNormal`, updates `coyoteTimer`, and fires `Landed(peakFallSpeed)`.
   - `parkour.Tick(dt)` — allows `ParkourAbilities` to update active parkour states or initiate transitions.
   - `rb.MoveRotation(Quaternion.LookRotation(Facing, Up))`.
   - **Scripted Move Gate (`if (ScriptedMoveActive) return;`):** When an ability (such as Vault or Ledge Grab/Climb) takes direct positional control via `BeginScriptedMove()`, standard movement, crouch, step-up, and velocity integration are paused until `EndScriptedMove(...)` is called.
   - Standard simulation (when not in a scripted move):
     - `UpdateCrouch(dt)` — smooths `CapsuleCollider.height` between `standHeight` and `crouchHeight`, with `CanStand()` `CheckCapsule` clearance check.
     - `UpdateHorizontal(dt)` — ground acceleration/deceleration, steep-slope anti-uphill projection + slide acceleration, and air control.
     - `HandleJump()` — delegates first to `parkour.TryJumpOverride()`, then standard ground/coyote jump, then `parkour.TryDoubleJump()`.
     - `UpdateVertical(dt)` — applies ground stick velocity, fall gravity multiplier, and jump cut when jump is released early.
     - `TryStepUp()` — steps smoothly onto low ledges up to `stepHeight` when grounded and moving.
     - `ApplyVelocity(dt)` — projects horizontal velocity onto `GroundNormal` when grounded and writes `rb.linearVelocity`.
3. **`OnCollisionEnter` / `OnCollisionStay` → `HandleContacts()`:**
   - Ceilings (`Vector3.Dot(n, Up) < -0.7f`) trigger head-bonk bounce and invoke `HeadBonked`.
   - Walls (`|dot| < 0.7f`) strip inward velocity so the player glides cleanly along walls.

### C. Parkour Abilities (`ParkourAbilities.cs`)
`ParkourAbilities` is a state machine layered on top of `FirstPersonController` using the `PlayerState` enum:
`Normal`, `Sliding`, `WallRunning`, `Vaulting`, `LedgeHanging`, `LedgeClimbing`.

- **Double Jump:** Mid-air jumps up to `maxAirJumps` (`airJumpsUsed` resets on ground, and optionally on wall-run, wall-jump, or ledge grab).
- **Slide (`PlayerState.Sliding`):** Triggered on ground with `CrouchPressed` above `slideMinEntrySpeed`. Applies `slideBoost`, `slideFriction`, slope acceleration, limited steering (`slideSteerDegreesPerSecond`), and sets `c.ForceCrouch = true`.
- **Wall Run (`PlayerState.WallRunning`):** Probes 6 directions around the player against `wallRunMask` when airborne above `wallRunMinHeight` and moving fast enough (`wallRunMinEntrySpeed`, `wallRunMinAlongRatio`). Holds the player to the wall (`wallStickForce`), reduces gravity (`wallRunGravityScale`), and sets `WallRunSide` (`+1` / `-1`) for camera tilt.
- **Wall Jump:** Triggered from a wall run or any nearby vertical wall within `wallJumpDetectDistance` (`wallJumpFromAnyWall`), pushing away along the wall normal and forward/up.
- **Vault (`PlayerState.Vaulting`):** On ground in `Normal` state when pressing Jump while moving above `vaultMinSpeed`. `ProbeObstacle` checks obstacle height (`vaultMinHeight`..`vaultMaxHeight`) and top clearance, then runs a scripted two-stage climb (`StartClimb`/`TickClimb`) exiting with `vaultExitSpeed`.
- **Ledge Grab & Climb (`PlayerState.LedgeHanging` → `PlayerState.LedgeClimbing`):** Airborne with `VerticalVelocity <= 1.5f`. Probes above chest-to-above-head height, enters `LedgeHanging` via `BeginScriptedMove()`, and lets the player drop (`CrouchPressed` / back input) or pull up (`JumpPressed` / `ledgeAutoPullUp`).

> **Extension Note:** Helper `ParkourAbilities.FlatDir` currently projects by zeroing `.y`, so parkour directional probes assume standard `Vector3.up` gravity unless updated to project onto `c.Up`.

### D. Camera (`PlayerCameraController.cs`)
Runs after `PlayerInputHandler` (`-100`) and updates look yaw/pitch in `Update()` and camera transform/FOV in `LateUpdate()`:
- Calls `controller.AddYaw(...)` for horizontal rotation so the controller's `Facing` stays authoritative.
- Smooths landing dip (subscribed to `controller.Landed`), wall-run camera roll tilt (reading `Parkour.WallRunSide`), sprint FOV boost (interpolated between `WalkSpeed` and `SprintSpeed`), and smooth position/rotation transitions on gravity shifts (subscribed to `controller.GravityChanged`).

---

## 3. Adding Your Own Features Without Breaking the Original

Follow these patterns so your additions stay modular, merge-friendly, and reversible.

### Pattern 1: React via Events (Audio, VFX, UI, Stamina, Animations)
Do **not** edit `FirstPersonController.cs` or `ParkourAbilities.cs` just to trigger sounds, particles, camera shakes, or HUD updates. Create a separate `MonoBehaviour` (e.g., `Assets/Scripts/Audio/PlayerMovementAudio.cs`) and subscribe to the built-in C# events:

- **`FirstPersonController` events:**
  - `event Action Jumped`
  - `event Action<float> Landed` *(passes `peakFallSpeed`)*
  - `event Action HeadBonked`
  - `event Action<bool> CrouchChanged` *(passes `isCrouching`)*
  - `event Action<Vector3> GravityChanged` *(passes new `Up` vector)*
- **`ParkourAbilities` events:**
  - `event Action<int> DoubleJumped` *(passes `airJumpsUsed`)*
  - `event Action SlideStarted`, `SlideEnded`
  - `event Action WallRunStarted`, `WallRunEnded`, `WallJumped`
  - `event Action VaultStarted`, `LedgeGrabbed`, `LedgeClimbStarted`

Useful read-only properties on `FirstPersonController`:
`State`, `IsGrounded`, `OnSteepSlope`, `GroundNormal`, `Up`, `Forward`, `Right`, `Facing`, `HorizontalVelocity`, `HorizontalSpeed`, `VerticalVelocity`, `IsCrouching`, `IsSprinting`, `ScriptedMoveActive`, `Height`, `StandHeight`, `FeetPosition`, `CapsuleCenter`.

### Pattern 2: Interact via the Public Movement API (Jump Pads, Teleporters, Gravity Zones, Dashes)
Never modify `Rigidbody.linearVelocity` or `transform.position` directly on the player while `FirstPersonController` is simulating—it will overwrite or conflict with `horizontalVelocity` / `verticalVelocity`. Instead, use the controller's public methods:

- **Impulses / Knockback / Boost Pads:**
  - `controller.AddImpulse(Vector3 impulse)` — automatically splits impulse along `Up` and the horizontal plane, and ungrounds if pushing upward.
  - `controller.SetHorizontalVelocity(Vector3 v)` / `controller.SetVerticalVelocity(float v)` — for controlled velocity overrides (e.g., dash or bounce).
- **Custom Gravity Zones / Triggers:**
  - `controller.SetGravityUp(Vector3 newUp)` — handles capsule reorientation around center, velocity re-projection, cooldown checks, and notifies `PlayerCameraController` for smooth blending.
- **Scripted Movement (Ziplines, Grappling Hooks, Cutscenes, Ladders):**
  1. Call `controller.BeginScriptedMove()` (sets `ScriptedMoveActive = true`, zeroes velocity, sets `rb.isKinematic = true`).
  2. Set `controller.State` appropriately (or add a dedicated state if needed).
  3. Move the player using `controller.SetFeetPosition(Vector3 feet)`.
  4. Finish with `controller.EndScriptedMove(Vector3 exitHorizontalVelocity)`.

> **Important Note on `ForceCrouch`:** `FirstPersonController.SimulateUpdate()` resets `ForceCrouch = false` at the start of `FixedUpdate()` right before `parkour.Tick(dt)` and `UpdateCrouch(dt)`. If you build an external crouch-tunnel trigger, either run its `FixedUpdate` after `FirstPersonController` or hook it cleanly rather than assuming `ForceCrouch` persists across frames.

### Pattern 3: Use Prefab Variants for Custom Player Setups
- Never modify `Assets/Prefabs/Player.prefab` directly just to test an experimental loadout or attach prototype scripts.
- Create a **Prefab Variant** (e.g., `Assets/Prefabs/Variants/Player_GrappleTest.prefab`) inheriting from `Player.prefab`, attach your additive scripts there, and tweak Inspector sliders safely.

### Pattern 4: Isolate New Code in Dedicated Folders & Inputs
- Put new systems in feature-named folders under `Assets/Scripts/` (for example: `Assets/Scripts/Abilities/`, `Assets/Scripts/Interactables/`, `Assets/Scripts/UI/`).
- Keep your own `InputAction`s in a separate input component (or Input Actions asset) instead of adding keychecks directly inside `FirstPersonController.Update()`.
- Use `[ShowIf(nameof(enableMyFeature))]` and `[ShowIfRange(min, max, nameof(enableMyFeature))]` from `ShowIfAttribute.cs` to keep Inspector panels tidy and consistent with the core scripts.

---

## 4. Project Maintenance Guidelines

### Folder & Script Placement
- **Never place scripts in `Assets/` root.** Put runtime scripts under `Assets/Scripts/<Category>/`.
- **Keep `UnityEditor` scripts strictly inside `Assets/Editor/`** (or an Editor-only assembly). Leaving `UnityEditor` references in runtime folders will break player builds.
- Keep `Assets/Prefabs/`, `Assets/Scenes/`, and `Assets/Settings/` organized by asset type/feature.

### Unity `.meta` Files & Refactoring
- **Always rename or move files inside the Unity Editor** (or move the file and its `.meta` file together in the same operation). Moving a `.cs` file without its `.meta` file regenerates its GUID and breaks script references on `Player.prefab` and `.unity` scenes.
- Always stage and commit `.meta` files together with new assets, scripts, and folders.

### Layer, Collider, and Physics Rules
- **Layer `3` is `Player`.** Keep `Player` and `Visuals` on Layer `3`, and never put level floors/walls on the `Player` layer (`groundMask`, `obstacleMask`, and `wallRunMask` automatically exclude the player's own layer).
- Do not re-enable `Rigidbody.useGravity`, unfreeze rotation constraints, or assign a high-friction material to the player collider—`FirstPersonController` manages gravity orientation, upright rotation, and frictionless wall sliding in code.
- Keep physics logic in `FixedUpdate()`, single-frame input latching in `Update()`, and camera updates in `LateUpdate()`.

### Scene & Git Hygiene
- **Never commit generated folders** already excluded in `.gitignore` (`Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `.idea/`, `*.csproj`, `*.sln`).
- **Branch before building:** Develop new mechanics on feature branches (e.g., `feature/grapple-hook`, `fix/ledge-probe`) and test in a duplicated test scene or Prefab Variant before merging into `main`.
- **Pre-commit checklist:**
  1. No missing-script warnings on `Assets/Prefabs/Player.prefab` or in `Assets/Scenes/Test.unity`.
  2. No Unity Console errors or compile warnings in Play Mode.
  3. No stray debug keys, `Debug.Log` spam, or temporary files left in `Assets/`.
  4. Inspector defaults on `Player.prefab` remain intentional and playable.

