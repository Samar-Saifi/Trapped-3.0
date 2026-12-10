TRAPPED 3.0 PROJECT GUIDE

Unity Version: 6000.0.78f1
Render Pipeline: URP 17.0.4
Input System: Unity Input System 1.19.0

This document explains how the player movement and parkour systems work, along with guidelines for keeping the project organized and maintainable.


1. PROJECT STRUCTURE

Assets/
Editor/
ShowIfDrawer.cs - Custom Inspector drawer for ShowIf and ShowIfRange attributes.

    Prefabs/
        Player.prefab - Pre-configured player prefab on Layer 3 (Player).

    Scenes/
        SampleScene.unity - Base template scene.
        Test.unity - Movement and parkour testing scene.

    Scripts/
        Camera/
            PlayerCameraController.cs - Handles camera movement, look, FOV, landing effects, wall-run tilt and gravity transitions.

        Helper/
            ShowIfAttribute.cs - Conditional Inspector attributes.

        Movement/
            FirstPersonController.cs - Handles core physics, ground detection, slopes, steps and gravity orientation.
            ParkourAbilities.cs - Handles double jump, slide, wall-run, wall-jump, vault and ledge grab/climb.

        PlayerInputHandler.cs - Handles input actions, key bindings and cursor locking.

    Settings/
        Contains URP assets, renderers and volume profiles.

    TutorialInfo/
        Contains the default Unity template information and Readme assets.


PLAYER PREFAB HIERARCHY

The Player prefab is located at Assets/Prefabs/Player.prefab.

Player:
- Layer: 3 (Player)
- Rigidbody
- CapsuleCollider
- Capsule height: 1.8
- Capsule radius: 0.35
- Capsule center: (0, 0.9, 0)
- FirstPersonController
- PlayerCameraController
- PlayerInputHandler
- ParkourAbilities

Visuals:
- Layer: 3 (Player)
- Contains the capsule mesh and collider used for visual representation.

Main Camera:
- Tagged MainCamera.
- Local position: (0, 1.5, 0).
- Controlled by PlayerCameraController.


2. HOW THE MOVEMENT SYSTEM WORKS

The movement system consists of four separate components.

1. PlayerInputHandler runs first, with execution order -200.
2. PlayerCameraController runs second, with execution order -100.
3. FirstPersonController handles the main movement logic.
4. ParkourAbilities handles parkour mechanics and is updated directly by FirstPersonController.


A. INPUT SYSTEM

PlayerInputHandler.cs

PlayerInputHandler creates InputAction instances in Awake() using Unity's Input System.

It provides the following input properties:

Move
Look
JumpPressed
JumpHeld
SprintPressed
SprintHeld
CrouchPressed
CrouchHeld
GravityFlipPressed
GravityLeftPressed
GravityRightPressed

DEFAULT CONTROLS

Movement: WASD or Gamepad Left Stick.
Looking: Mouse Delta or Gamepad Right Stick.
Jump: Space or Gamepad South.
Sprint: Left Shift or Gamepad Left Stick Press.
Crouch and Slide: Left Ctrl or C, or Gamepad East.
Gravity Shift:
- G: Invert gravity by 180 degrees.
- Z: Shift gravity left.
- X: Shift gravity right.

Cursor:
- Escape unlocks the cursor.
- Left Mouse Button locks the cursor again when lockCursor is enabled.

NOTE:
FirstPersonController.Update() also listens directly for the R key. Pressing R teleports the player back to its starting position. This is currently a temporary debug feature.


B. CORE PHYSICS AND ORIENTATION

FirstPersonController.cs

FirstPersonController uses custom velocity control with a dynamic Rigidbody.

It performs the following setup:
- Disables Rigidbody.useGravity.
- Freezes Rigidbody rotation.
- Enables Rigidbody interpolation.
- Uses Continuous Dynamic collision detection.
- Creates a zero-friction PhysicsMaterial called PlayerNoFriction to prevent the capsule from getting stuck against walls.
- Removes the player's own layer from groundMask during Awake().

PLAYER ORIENTATION

The controller does not assume that world Y is always the upward direction.

It maintains three orientation vectors:

Up:
The current gravity-up direction. It defaults to Vector3.up and can be changed using SetGravityUp().

Facing / Forward:
The horizontal direction in which the player is looking, projected onto the plane perpendicular to Up.

Right:
Calculated using Vector3.Cross(Up, Facing).


FRAME AND PHYSICS PIPELINE

1. Update()

Reads player input and stores single-frame button presses in boolean flags.

This prevents FixedUpdate() from missing inputs between rendered frames.

2. FixedUpdate() and SimulateUpdate(dt)

The physics simulation follows these steps:

- Resets ForceCrouch to false.
- ReadInputIntent(dt) processes sprint and crouch inputs and updates the jump buffer timer.
- HandleGravityInput() handles gravity changes when the corresponding keys are pressed.
- GroundCheck(dt) checks the ground using SphereCast and Raycast.
- Updates IsGrounded, OnSteepSlope and GroundNormal.
- Updates the coyote timer and fires the Landed event.
- parkour.Tick(dt) updates parkour abilities.
- rb.MoveRotation() rotates the player according to Facing and Up.

SCRIPTED MOVEMENT

When an ability such as Vault or Ledge Grab takes control of the player's position, normal movement is paused.

This happens when BeginScriptedMove() is called.

Normal movement resumes when EndScriptedMove() is called.

NORMAL MOVEMENT

When scripted movement is inactive, the following operations take place:

UpdateCrouch(dt):
Smoothly changes the CapsuleCollider height between standing and crouching heights. CanStand() checks whether there is enough space to stand.

UpdateHorizontal(dt):
Handles ground acceleration, deceleration, steep-slope movement and air control.

HandleJump():
First checks whether a parkour ability overrides jumping. If not, it handles normal ground jumping, coyote jumping and double jumping.

UpdateVertical(dt):
Handles gravity, falling and jump height control when the player releases the jump button early.

TryStepUp():
Allows the player to smoothly step onto low obstacles.

ApplyVelocity(dt):
Applies the final movement velocity to the Rigidbody.

3. COLLISION HANDLING

OnCollisionEnter() and OnCollisionStay() call HandleContacts().

Ceilings:
When the player hits a ceiling, a head-bonk bounce is triggered and the HeadBonked event is invoked.

Walls:
The controller removes inward velocity when hitting walls so the player can slide along them.


C. PARKOUR ABILITIES

ParkourAbilities.cs

ParkourAbilities is a state machine that works alongside FirstPersonController.

PLAYER STATES

Normal
Sliding
WallRunning
Vaulting
LedgeHanging
LedgeClimbing

DOUBLE JUMP

Allows the player to jump in mid-air up to maxAirJumps.

The airJumpsUsed counter resets when the player lands. It can also optionally reset after wall-running, wall-jumping or grabbing a ledge.

SLIDE

Triggered when the player presses Crouch while moving above slideMinEntrySpeed on the ground.

It applies:
- Slide boost.
- Slide friction.
- Slope acceleration.
- Limited steering.

The player is also forced into the crouching position.

WALL RUN

The system checks six directions around the player to detect nearby walls.

Wall running is possible when:
- The player is airborne.
- The player is above wallRunMinHeight.
- The player is moving fast enough.
- A suitable wall is detected using wallRunMask.

During wall running:
- The player is held against the wall.
- Gravity is reduced.
- WallRunSide is set to +1 or -1 to control camera tilt.

WALL JUMP

Can be triggered while wall-running or near a vertical wall.

It pushes the player away from the wall while adding forward and upward movement.

VAULT

Triggered when the player presses Jump while grounded, in Normal state and moving above vaultMinSpeed.

The system checks:
- Whether the obstacle height is within the allowed range.
- Whether there is enough clearance above the obstacle.

The player then performs a two-stage climbing movement and exits with vaultExitSpeed.

LEDGE GRAB AND CLIMB

Triggered when the player is airborne and their VerticalVelocity is 1.5 or lower.

The system checks for ledges between chest and head height.

When a ledge is detected:
- The player enters LedgeHanging.
- Scripted movement begins.
- Pressing Crouch or moving backward allows the player to drop.
- Pressing Jump or enabling ledgeAutoPullUp allows the player to climb up.

EXTENSION NOTE

The helper function ParkourAbilities.FlatDir currently removes the Y component of a direction vector.

This means parkour directional detection assumes normal Vector3.up gravity. It should be updated to project directions relative to c.Up if full custom gravity support is required.


D. CAMERA SYSTEM

PlayerCameraController.cs

The camera controller runs after PlayerInputHandler.

It updates camera rotation in Update() and camera position and FOV in LateUpdate().

It handles:

- Mouse look and camera rotation.
- Horizontal rotation through controller.AddYaw().
- Landing camera dip using the Landed event.
- Camera roll during wall running.
- Sprint FOV changes based on WalkSpeed and SprintSpeed.
- Smooth camera position and rotation transitions when gravity changes.

The controller ensures that FirstPersonController remains responsible for the player's Facing direction.


3. ADDING FEATURES WITHOUT BREAKING THE ORIGINAL SYSTEM

New features should remain modular, easy to merge and easy to remove.

PATTERN 1: USE EVENTS

For audio, visual effects, UI, stamina and animations, do not modify FirstPersonController.cs or ParkourAbilities.cs just to trigger additional effects.

Instead, create separate MonoBehaviour scripts and subscribe to existing events.

For example:
Assets/Scripts/Audio/PlayerMovementAudio.cs

FIRSTPERSONCONTROLLER EVENTS

Jumped:
Invoked when the player jumps.

Landed:
Passes peakFallSpeed when the player lands.

HeadBonked:
Invoked when the player hits a ceiling.

CrouchChanged:
Passes the current crouching state.

GravityChanged:
Passes the new Up direction.

PARKOURABILITIES EVENTS

DoubleJumped:
Passes the current airJumpsUsed value.

SlideStarted and SlideEnded:
Invoked when sliding starts and ends.

WallRunStarted and WallRunEnded:
Invoked when wall running starts and ends.

WallJumped:
Invoked when the player performs a wall jump.

VaultStarted:
Invoked when vaulting starts.

LedgeGrabbed:
Invoked when the player grabs a ledge.

LedgeClimbStarted:
Invoked when ledge climbing starts.

USEFUL READ-ONLY PROPERTIES

FirstPersonController exposes the following properties:

State
IsGrounded
OnSteepSlope
GroundNormal
Up
Forward
Right
Facing
HorizontalVelocity
HorizontalSpeed
VerticalVelocity
IsCrouching
IsSprinting
ScriptedMoveActive
Height
StandHeight
FeetPosition
CapsuleCenter


PATTERN 2: USE THE PUBLIC MOVEMENT API

For features such as jump pads, teleporters, gravity zones and dashes, use the public methods provided by FirstPersonController.

Do not directly modify Rigidbody.linearVelocity or transform.position while FirstPersonController is simulating.

Doing so can conflict with the controller's internal horizontal and vertical velocity calculations.

IMPULSES AND KNOCKBACK

Use controller.AddImpulse(Vector3 impulse).

This automatically separates the impulse into vertical and horizontal components and removes grounded status when pushing upward.

For controlled velocity changes, use:

controller.SetHorizontalVelocity(Vector3 v)

controller.SetVerticalVelocity(float v)

CUSTOM GRAVITY ZONES

Use controller.SetGravityUp(Vector3 newUp).

This method handles:
- Capsule reorientation around its center.
- Velocity reprojection.
- Cooldown checks.
- Camera transition notifications.

SCRIPTED MOVEMENT

For ziplines, grappling hooks, cutscenes and ladders:

1. Call controller.BeginScriptedMove().
2. Set controller.State appropriately, or add a dedicated state if necessary.
3. Move the player using controller.SetFeetPosition(Vector3 feet).
4. Finish with controller.EndScriptedMove(Vector3 exitHorizontalVelocity).

IMPORTANT NOTE ABOUT ForceCrouch

FirstPersonController.SimulateUpdate() resets ForceCrouch to false at the beginning of each FixedUpdate() before parkour.Tick(dt) and UpdateCrouch(dt).

If you create an external crouch-tunnel trigger, make sure its FixedUpdate() runs after FirstPersonController or use an appropriate event or integration method.


PATTERN 3: USE PREFAB VARIANTS

Do not directly modify Assets/Prefabs/Player.prefab when testing experimental features.

Instead, create a Prefab Variant.

For example:

Assets/Prefabs/Variants/Player_GrappleTest.prefab

This variant inherits from the original Player prefab.

You can attach additional scripts and modify Inspector values without affecting the original prefab.


PATTERN 4: ORGANIZE NEW CODE

Place new systems inside feature-specific folders under Assets/Scripts/.

Examples:

Assets/Scripts/Abilities/
Assets/Scripts/Interactables/
Assets/Scripts/UI/

Keep custom InputActions inside separate input components or Input Actions assets.

Avoid adding direct key checks inside FirstPersonController.Update().

Use ShowIf and ShowIfRange attributes from ShowIfAttribute.cs to keep Inspector panels organized and consistent.


4. PROJECT MAINTENANCE GUIDELINES

FOLDER AND SCRIPT PLACEMENT

Never place runtime scripts directly inside Assets/.

Put them under:

Assets/Scripts/Category/

Keep UnityEditor scripts inside Assets/Editor/ or an Editor-only assembly.

Leaving UnityEditor references inside runtime folders can break player builds.

Keep the following folders organized by asset type and feature:

Assets/Prefabs/
Assets/Scenes/
Assets/Settings/


UNITY META FILES AND REFACTORING

Always rename or move files using the Unity Editor.

If moving files manually, move their corresponding .meta files at the same time.

Moving a C# script without its .meta file generates a new GUID and can break references in Player.prefab and Unity scenes.

Always commit .meta files together with new scripts, assets and folders.


LAYER, COLLIDER AND PHYSICS RULES

Layer 3 is reserved for Player.

Keep both Player and Visuals on Layer 3.

Never place level floors or walls on the Player layer.

The groundMask, obstacleMask and wallRunMask automatically exclude the player's own layer.

Do not:
- Re-enable Rigidbody.useGravity.
- Unfreeze Rigidbody rotation constraints.
- Assign a high-friction material to the player collider.

FirstPersonController already manages gravity orientation, player rotation and frictionless wall sliding.

Keep physics logic inside FixedUpdate().

Handle single-frame input latching inside Update().

Update the camera inside LateUpdate().


SCENE AND GIT HYGIENE

Never commit generated folders that are already excluded in .gitignore.

These include:

Library/
Temp/
Obj/
Logs/
UserSettings/
.idea/
*.csproj
*.sln

BRANCH BEFORE BUILDING

Develop new mechanics using separate feature branches.

Examples:

feature/grapple-hook
fix/ledge-probe

Test new mechanics in duplicated test scenes or Prefab Variants before merging into main.


PRE-COMMIT CHECKLIST

1. No missing-script warnings on Assets/Prefabs/Player.prefab or Assets/Scenes/Test.unity.
2. No Unity Console errors or compile warnings in Play Mode.
3. No leftover debug keys, unnecessary Debug.Log messages or temporary files inside Assets/.
4. Inspector defaults on Player.prefab remain intentional and playable.
