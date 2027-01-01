using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class P4PhysicalInputPlayModeTests
{
    private const string ScenePath = "Assets/Scenes/Sandboxes/Sandbox_Surya_GravityPuzzle4.unity";
    private InputTestFixture fixture;
    private Keyboard keyboard;
    private Mouse mouse;
    private Scene scene;
    private Component player, handler, device, interactor, manager, hud;
    private Camera camera;
    private readonly HashSet<string> stabilitySamples = new HashSet<string>();
    private float priorDelta;
    private Vector3 Position => player.transform.position;
    private Vector3 Up => Read<Vector3>(player, "Up");
    private bool Grounded => Read<bool>(player, "IsGrounded");
    private Component Target => Read<Component>(interactor, "CurrentTarget");
    private void Keys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
    private void MouseDelta(Vector2 delta) => InputSystem.QueueDeltaStateEvent(mouse.delta, delta);
    private static void Log(string message) => Debug.Log("[P4 INPUT] " + message);
    private static bool IsCyanGlow(Renderer renderer)
    {
        Color emission = renderer.material.GetColor("_EmissionColor");
        return emission.g > 1f && emission.b > 1f && emission.r < .1f;
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        try
        {
            if (scene.IsValid() && scene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(scene);
        }
        finally
        {
            Time.captureDeltaTime = priorDelta;
            fixture?.TearDown();
        }
    }

    [UnityTest]
    public IEnumerator ActualPlayerInputDiagnostic() => VerifyInput();

    private IEnumerator VerifyInput()
    {
        priorDelta = Time.captureDeltaTime;
        Assert.IsTrue(Application.isPlaying);
        Assert.IsNull(FindComponent("FirstPersonController"), "Run in an empty Play Mode test host.");
        Assert.IsNull(FindComponent("PlayerInputHandler"));
        Time.captureDeltaTime = Time.fixedDeltaTime;
        fixture = new InputTestFixture();
        fixture.Setup();
        Assert.AreEqual(0, InputSystem.devices.Count);
        keyboard = InputSystem.AddDevice<Keyboard>("P4DiagnosticKeyboard");
        mouse = InputSystem.AddDevice<Mouse>("P4DiagnosticMouse");
        Assert.AreSame(keyboard, Keyboard.current);
        Assert.AreSame(mouse, Mouse.current);
        Assert.IsFalse(keyboard.rKey.isPressed);

        scene = LoadSceneInPlayMode(ScenePath);
        Assert.IsTrue(scene.IsValid());
        for (int i = 0; !scene.isLoaded && i < 300; i++) yield return null;
        Assert.IsTrue(scene.isLoaded && SceneManager.SetActiveScene(scene));
        Assert.AreEqual(ScenePath, SceneManager.GetActiveScene().path);
        player = FindComponent("FirstPersonController");
        handler = FindComponent("PlayerInputHandler");
        device = FindComponent("GravityDeviceController");
        interactor = FindComponent("Interactor");
        manager = FindComponent("P4StabilizerManager");
        hud = FindComponent("P4HUDController");
        Assert.AreSame(handler, Read<Component>(player, "InputHandler"), "Controller must poll the scene instance.");
        Assert.AreSame(player.gameObject, handler.gameObject);
        Assert.AreEqual(scene, player.gameObject.scene);
        Assert.IsTrue(((Behaviour)player).isActiveAndEnabled && ((Behaviour)handler).isActiveAndEnabled);
        camera = player.GetComponentInChildren<Camera>();
        var move = Action(handler, "moveAction");
        var jump = Action(handler, "jumpAction");
        var interact = Action(handler, "interactAction");
        var activate = Action(device, "activateAction");
        var look = Action(handler, "lookAction");
        AssertBound(move, keyboard, "/w", "Move/W");
        AssertBound(jump, keyboard, "/space", "Jump/Space");
        AssertBound(interact, keyboard, "/e", "Interact/E");
        AssertBound(activate, keyboard, "/f", "Device/F");
        Assert.IsTrue(look.enabled && look.controls.Contains(mouse.delta));
        for (int i = 0; i < 8; i++)
        {
            yield return null;
            Assert.AreSame(keyboard, Keyboard.current);
            Assert.AreSame(mouse, Mouse.current);
            Assert.IsTrue(keyboard.added && !keyboard.rKey.isPressed);
            Assert.IsFalse(Read<bool>(handler, "JumpPressed"));
        }
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        yield return null;
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return null;
        Log($"ready move={move.phase} jump={jump.phase} lookEnabled={Read<bool>(handler,"LookEnabled")} cursor={Cursor.lockState}");
        Vector3 start = Position;
        Record("Entrance");
        Keys(Key.W);
        yield return null;
        // Value actions return to Started after performing while the key stays held.
        Assert.IsTrue(move.WasPerformedThisFrame() && move.IsPressed());
        Vector2 movement = Read<Vector2>(handler, "Move");
        Assert.Greater(movement.y, .9f);
        for (int i = 0; i < 20; i++) yield return new WaitForFixedUpdate();
        Vector3 difference = Position - start;
        Assert.Greater(Vector3.Dot(difference, Vector3.forward), .05f);
        Keys();
        yield return null;
        yield return new WaitForFixedUpdate();
        Assert.Less(Read<Vector2>(handler, "Move").sqrMagnitude, .0001f);
        Log($"W Move={movement} displacement={difference.magnitude:F3} from={start} to={start+difference} release={Read<Vector2>(handler,"Move")}");

        // Approach the pickup trigger, then jump over its solid plinth.
        Keys(Key.W);
        for (int i = 0; i < 50 && Position.z < -13.95f; i++) yield return null;
        Record("Pickup approach");

        Keys(Key.W, Key.Space);
        yield return null;
        Assert.IsTrue(Read<bool>(handler,"JumpPressed"));
        Keys(Key.W);
        for (int i = 0; i < 110 && Position.z < -7.75f; i++) yield return null;
        Keys();
        for (int i = 0; i < 15; i++) yield return null;
        Record("Anchor approach");
        Assert.IsTrue(Read<bool>(device, "IsUnlocked"));
        Assert.IsTrue(Grounded);
        Assert.IsTrue(Read<bool>(handler, "LookEnabled"), "Use a non-batch Editor Game view for cursor lock.");
        var anchor = GameObject.Find("Anchor stabilizer console");
        Assert.IsNotNull(anchor);
        Quaternion before = camera.transform.rotation;
        Vector2 received = Vector2.zero;
        void Observe(InputAction.CallbackContext ctx) => received = ctx.ReadValue<Vector2>();
        look.performed += Observe;
        yield return Aim(anchor.transform.position + Vector3.up * .2f);
        look.performed -= Observe;
        float rotation = Quaternion.Angle(before, camera.transform.rotation);
        Log($"Mouse Look={received} cameraDelta={rotation:F2} target={Target} hit={Read<RaycastHit>(interactor,"CurrentHit").collider}");
        Assert.Greater(received.magnitude, .1f);
        Assert.Greater(rotation, .25f);
        Assert.IsNotNull(Target);
        Assert.AreSame(anchor, Target.gameObject);
        var panel = Read<GameObject>(hud, "promptPanel");
        string prompt = Read<string>(Read<Component>(hud, "prompt"), "text");
        Assert.IsTrue(panel.activeInHierarchy && prompt.Contains("Activate Anchor"));
        Assert.IsFalse(Read<bool>(manager, "AnchorOnline"));
        if (stabilitySamples.Add("Anchor stabilizer console")) yield return ObserveFocusStability("Anchor stabilizer console", anchor.gameObject);
        yield return Tap(Key.E, interact);
        Log($"E prompt={prompt} visibleAfter={panel.activeInHierarchy} count={Read<int>(manager,"Count")}");
        Assert.IsTrue(Read<bool>(manager, "AnchorOnline"));
        Assert.IsTrue(panel.activeInHierarchy);
        Assert.AreEqual("E  —  Anchor stabilized", Read<string>(Read<Component>(hud,"prompt"),"text"));
        yield return Tap(Key.E, interact);
        Assert.AreEqual(1, Read<int>(manager,"Count"));
        Assert.IsTrue(Read<string>(Read<Component>(hud,"notification"),"text").Contains("ALREADY STABILIZED"));
        Record("Anchor");
        Assert.IsTrue(Read<bool>(device, "CanActivate"));
        Assert.AreEqual(Vector3.up, Up);
        yield return Tap(Key.F, activate);
        Record("F flip");
        Assert.IsTrue(Read<bool>(device,"IsGravityInverted"));
        Assert.AreEqual(Vector3.down, Up);
        Assert.Greater(Vector3.Dot(player.transform.up, Up), .99f);
    }

    [UnityTest]
    public IEnumerator CeilingGapRecovery()
    {
        yield return VerifyInput();
        yield return Land(Vector3.down);
        var checkpoints = FindComponent("P4CheckpointManager");
        Vector3 saved = Read<Vector3>(checkpoints, "position");
        yield return Aim(camera.transform.position + Vector3.forward * 5);
        Keys(Key.W);
        for (int i = 0; i < 150 && Read<float>(checkpoints,"nextRecovery") == 0; i++) yield return null;
        Keys();
        Record("Ceiling gap recovery");
        Assert.Greater(Read<float>(checkpoints,"nextRecovery"), 0);
        Assert.Less(Vector3.Distance(saved, Position), .5f);
        Assert.AreEqual(Vector3.up, Up);
        Assert.IsTrue(Read<bool>(manager,"AnchorOnline"));
    }

    [UnityTest]
    public IEnumerator PhysicalRoute()
    {
        yield return VerifyInput();
        var echoEnergy = GameObject.Find("Echo energy channel").GetComponent<Renderer>();
        var echoWallConduit = GameObject.Find("Energy conduit 4").GetComponent<Renderer>();
        Assert.IsFalse(IsCyanGlow(echoEnergy), "Local Echo energy starts inactive");
        Assert.IsFalse(IsCyanGlow(echoWallConduit), "Right-wall conduit starts inactive");
        Log("Echo local channel and right-wall conduit both start inactive");
        yield return Land(Vector3.down);
        yield return Flip(Vector3.up);
        yield return Aim(Position + Vector3.forward * 5);
        yield return Tap(Key.Z, Action(handler, "gravLeftAction"));
        yield return Land(Vector3.right);
        probe = player.gameObject.AddComponent<P4WallProbe>();
        probe.player = player;
        probe.interactor = interactor;
        probe.view = camera;
        probe.hud = hud;
        yield return Capture("Counterweight-approach");
        for (int i = 1; i <= 3; i++)
        {
            yield return Walk(-14.6f, 2.5f + (i-1)*4.2f, -6.25f);
            if (i == 1)
            {
                var firstHandle = GameObject.Find("Counterweight shutter 1 handle");
                var firstGrip = firstHandle.transform.Find("Illuminated grip");
                yield return Aim(firstGrip.GetComponent<Renderer>().bounds.center);
                Assert.AreSame(firstHandle, Target?.gameObject);
                Keys(Key.Space);
                for (int frame = 0; frame < 12 && Grounded; frame++) yield return null;
                Keys();
                Assert.IsFalse(Grounded, "Airborne shutter diagnostic requires a real jump from the left wall");
                yield return new WaitForEndOfFrame();
                Assert.AreSame(firstHandle, Target?.gameObject, "The handle should remain focused during the first airborne frame");
                Assert.IsTrue(Read<string>(Read<Component>(hud,"prompt"),"text").Contains("Land on the LEFT WALL"));
                Record("Shutter 1 airborne before E");
                Log($"SHUTTER AIRBORNE PRE-E focus={Target?.gameObject.name} grounded={Grounded} up={Up:F4} requiredUp={Read<Vector3>(Target,"requiredUp"):F4} dot={Vector3.Dot(Up,Read<Vector3>(Target,"requiredUp")):F4} prompt={Read<string>(Read<Component>(hud,"prompt"),"text")}");
                Assert.AreEqual(0, Read<int>(manager,"shuttersOpened"), "The airborne state check does not open a shutter");
                yield return Land(Vector3.right);
                Record("Grounded shutter 1 approach");
            }
            yield return Use($"Counterweight shutter {i} handle");
            Assert.AreEqual(i, Read<int>(manager, "shuttersOpened"));
            var handle = Target;
            var leaf = Read<Transform>(handle, "movingPart");
            Assert.Greater(Read<Renderer>(handle, "indicator").material.color.g, .8f);
            Assert.IsNotNull(handle);
            for (int frame = 0; frame < 25; frame++) yield return null;
            Assert.IsTrue(Read<GameObject>(hud,"promptPanel").activeInHierarchy);
            Assert.AreEqual("E  —  Release Shutter " + i + " open", Read<string>(Read<Component>(hud,"prompt"),"text"));
            Assert.AreEqual(-14.85f, leaf.position.x, .02f);
            Log($"Shutter {i} opened at {leaf.position:F3}; completed prompt remains available");
            yield return Capture($"Shutter-{i}-open");
            yield return Tap(Key.E, Action(handler,"interactAction"));
            Assert.AreEqual(i, Read<int>(manager, "shuttersOpened"));
            Assert.IsTrue(Read<string>(Read<Component>(hud,"notification"),"text").Contains("ALREADY OPEN"));
        }
        yield return Walk(-14.6f, 15, -6.25f);
        yield return Walk(-14.6f, 15, -3.1f);
        yield return Use("Counterweight stabilizer console");
        Assert.AreEqual(2, Read<int>(manager, "Count"));
        yield return Walk(-14.6f, 15, -5);
        yield return Flip(Vector3.down);
        yield return Walk(4.6f, 24, -4.25f);
        yield return Use("Crown iris control 1");
        Assert.AreEqual(1, Read<int>(manager, "irisesOpened"));
        yield return Walk(0, 24, -4.25f);
        yield return WaitForBridge(1);
        yield return Walk(0, 24, 0, true);
        yield return Walk(0, 24, 4.7f);
        yield return Walk(3.4f, 24, 4.7f);
        yield return Use("Crown iris control 2");
        Assert.AreEqual(2, Read<int>(manager, "irisesOpened"));
        yield return Walk(1.5f, 24, 5.9f);
        yield return WaitForBridge(2);
        yield return Walk(1.5f, 24, 10, true);
        yield return Walk(1.5f, 24, 14.3f);
        yield return Use("Crown stabilizer console");
        Assert.AreEqual(3, Read<int>(manager, "Count"));
        yield return Aim(Position + Vector3.forward * 5);
        yield return Tap(Key.Z, Action(handler, "gravLeftAction"));
        yield return Land(Vector3.left);
        yield return Walk(14.6f, 14.5f, 17);
        yield return Aim(new Vector3(13.7f, 15, 7.5f));
        yield return Capture("Echo-approach");
        yield return Walk(14.6f, 21, 17);
        yield return Walk(14.6f, 21, 10.35f);
        yield return Aim(GameObject.Find("Echo target diagram backing").transform.position);
        yield return Capture("Echo-reference");

        // Leave ring 3 unsolved until the other two have cycled through all four states.
        yield return Walk(14.6f, 10, 10.35f);
        var resetPuzzle = FindComponent("P4EchoAlignmentPuzzle");
        var readState = resetPuzzle.GetType().GetMethod("State");
        var firstRing = GameObject.Find("Echo ring 1 focus plate");
        var firstRingComponent = firstRing.GetComponent(FindComponent("P4EchoRing").GetType());
        FieldInfo requiredUpField = firstRingComponent.GetType().GetField("requiredUp", BindingFlags.Instance | BindingFlags.NonPublic);
        Vector3 originalRequiredUp = (Vector3)requiredUpField.GetValue(firstRingComponent);
        requiredUpField.SetValue(firstRingComponent, Vector3.right);
        yield return Use("Echo ring 1 focus plate");
        Assert.AreEqual(0, (int)readState.Invoke(resetPuzzle, new object[]{0}), "An ineligible E press gives feedback and does not rotate the ring");
        Assert.IsTrue(Read<GameObject>(hud,"promptPanel").activeInHierarchy, "The focused ring prompt remains visible while its gravity requirement is unmet");
        Assert.IsTrue(Read<string>(Read<Component>(hud,"notification"),"text").Contains("USE LEFT WALL GRAVITY"), "The overridden +X requirement is left-wall Up and must report that exact surface");
        requiredUpField.SetValue(firstRingComponent, originalRequiredUp);
        Log("Ineligible ring E press preserved focus prompt and showed feedback for its required left-wall Up");
        yield return Use("Echo ring 1 focus plate");
        Assert.AreEqual(1, readState.Invoke(resetPuzzle, new object[]{0}));
        var ringOne = GameObject.Find("Echo ring 1 focus plate");
        var ringOneComponent = ringOne.GetComponent(FindComponent("P4EchoRing").GetType());
        var ringOneRotor = Read<Transform>(ringOneComponent,"rotor");
        for (int frame = 0; frame < 24; frame++) yield return null;
        Quaternion beforeAirRotation = ringOneRotor.localRotation;
        Keys(Key.Space);
        for (int frame = 0; frame < 12 && Grounded; frame++) yield return null;
        Keys();
        Assert.IsFalse(Grounded, "Diagnostic E press must occur during the brief airborne interval after a real jump");
        yield return Aim(ringOne.GetComponent<Renderer>().bounds.center);
        Assert.AreSame(ringOne, Target?.gameObject);
        Assert.IsNotNull(ringOneRotor);
        Assert.IsNotNull(ringOneRotor.Find("Echo pointer tip"));
        bool ringCanInteract = (bool)Target.GetType().GetMethod("CanInteract").Invoke(Target, new object[]{interactor});
        Assert.IsTrue(ringCanInteract);
        Assert.IsTrue(Read<GameObject>(hud,"promptPanel").activeInHierarchy);
        int ringBeforeAirE = (int)readState.Invoke(resetPuzzle, new object[]{0});
        Log($"ECHO AIRBORNE DIAG before E focus={Target?.gameObject.name} CanInteract={ringCanInteract} prompt={Read<string>(Read<Component>(hud,"prompt"),"text")} grounded={Grounded} upDot={Vector3.Dot(Up,Vector3.left):F4} state={ringBeforeAirE}");
        yield return Tap(Key.E, Action(handler,"interactAction"));
        int ringAfterAirE = (int)readState.Invoke(resetPuzzle, new object[]{0});
        Log($"ECHO AIRBORNE DIAG after E state={ringAfterAirE} notification={Read<string>(Read<Component>(hud,"notification"),"text")}");
        Assert.AreEqual(ringBeforeAirE, ringAfterAirE, "An airborne E press must not rotate an Echo ring");
        Assert.AreEqual(0, (int)readState.Invoke(resetPuzzle, new object[]{1}));
        Assert.AreEqual(0, (int)readState.Invoke(resetPuzzle, new object[]{2}));
        for (int frame = 0; frame < 24; frame++) yield return null;
        float airborneStep = Quaternion.Angle(beforeAirRotation, ringOneRotor.localRotation);
        Assert.Less(airborneStep, 2f, "An airborne E press does not move the ring rotor");
        Assert.IsTrue(Read<string>(Read<Component>(hud,"notification"),"text").Contains("LAND ON THE RIGHT WALL SURFACE"));
        yield return CheckRing(1, ringAfterAirE);
        yield return Land(Vector3.left);
        Quaternion beforeGroundedRingE = ringOneRotor.localRotation;
        yield return Use("Echo ring 1 focus plate");
        Assert.AreEqual((ringBeforeAirE + 1) % 4, (int)readState.Invoke(resetPuzzle, new object[]{0}), "A grounded right-wall E press rotates the selected ring");
        for (int frame = 0; frame < 24; frame++) yield return null;
        Assert.AreEqual(90f, Quaternion.Angle(beforeGroundedRingE, ringOneRotor.localRotation), 2f);
        yield return Walk(14.6f, 17.5f, 10.75f);
        yield return Use("Echo stabilizer console");
        Assert.IsFalse(Read<bool>(manager, "EchoSolved"));
        Assert.AreEqual(3, Read<int>(manager, "Count"), "An incorrect Echo attempt cannot change progression");
        Assert.IsFalse(IsCyanGlow(echoEnergy), "An incorrect ring combination leaves local energy inactive");
        Assert.IsFalse(IsCyanGlow(echoWallConduit), "An incorrect ring combination leaves the right-wall conduit inactive");
        Assert.IsTrue(Read<string>(Read<Component>(hud,"notification"),"text").Contains("ECHO IS MISALIGNED"), "Wrong Echo attempt gives helpful feedback");
        Log("Incorrect Echo stabilizer attempt displayed feedback and preserved rings/progression");
        yield return Walk(14.6f, 10, 10.35f);
        yield return Walk(14.6f, 6.8f, 10.35f);
        yield return Walk(14.6f, 6.8f, 5.5f);
        yield return Use("Echo reset console");
        for (int j = 0; j < 3; j++)
            Assert.AreEqual(0, readState.Invoke(resetPuzzle, new object[]{j}));
        Log("Reset cleared all three rings via E");
        yield return Walk(14.6f, 6.8f, 10.35f);
        bool firstVisit = true;
        foreach (int i in new[] { 3, 2, 1, 3 })
        {
            yield return Walk(14.6f, 5.5f + 4.5f*i, 10.35f);
            if (i == 1)
            {
                yield return Use("Echo progressive hint console");
                Assert.AreEqual(1, Read<int>(Target,"level"));
                yield return Observe("Reset-from-route", GameObject.Find("Echo reset console").GetComponent<Renderer>().bounds.center);
            }
            var face = GameObject.Find($"Echo ring {i} focus plate");
            var surfaces = face.GetComponentsInChildren<Renderer>();
            foreach (string part in new[] { "Echo pointer tip", "Echo center marker", "Echo bezel near side" })
            {
                yield return ObserveRingPromptStability(i, face, surfaces.First(r => r.name == part).bounds.center, part);
                Assert.AreSame(face, Target?.gameObject, part);
            }
            var farRim = surfaces.First(r => r.name == "Echo bezel far side");
            yield return ObserveRingPromptStability(i, face, farRim.bounds.center, "Echo bezel far side");
            if (i > 1) yield return Observe($"Gap-{i}", new Vector3(13.2f, 3.25f + 4.5f*i, 7.85f));
            yield return Aim(surfaces.First(r => r.name == "Echo center marker").bounds.center);
            yield return CheckRing(i, 0);
            int presses = firstVisit ? 4 : i == 3 ? 3 : 4 + i;
            firstVisit = false;
            for (int turn = 1; turn <= presses; turn++)
            {
                var puzzle = FindComponent("P4EchoAlignmentPuzzle");
                var state = puzzle.GetType().GetMethod("State");
                var ringComponent = face.GetComponent(FindComponent("P4EchoRing").GetType());
                var rotor = Read<Transform>(ringComponent,"rotor");
                Quaternion beforeRotation = rotor.localRotation;
                int[] before = Enumerable.Range(0,3).Select(j => (int)state.Invoke(puzzle,new object[]{j})).ToArray();
                Assert.AreSame(face, Target?.gameObject, $"Ring {i} must own focus when E is pressed");
                yield return Use($"Echo ring {i} focus plate");
                for (int j = 0; j < 3; j++)
                    Assert.AreEqual((before[j] + (j == i-1 ? 1 : 0)) % 4, state.Invoke(puzzle,new object[]{j}));
                for (int frame = 0; frame < 24; frame++) yield return null;
                Assert.AreEqual(90f, Quaternion.Angle(beforeRotation, rotor.localRotation), 2f, $"E visibly rotates only Ring {i} by 90 degrees");
                yield return CheckRing(i, turn % 4);
            }
        }
        Assert.IsTrue(Read<bool>(manager,"EchoSolved"));
        yield return Use("Echo ring 3 focus plate");
        Assert.IsFalse(Read<bool>(manager,"EchoSolved"), "A solved ring remains rotatable and can return Echo to an unsolved state");
        Assert.IsTrue(IsCyanGlow(echoWallConduit), "The wall conduit stays active after later ring experimentation");
        Assert.IsFalse((bool)manager.GetType().GetMethod("CanActivate").Invoke(manager, new object[]{"Echo"}));
        yield return Walk(14.6f, 14.5f, 10.35f);
        yield return Walk(14.6f, 10, 10.35f);
        yield return Walk(14.6f, 6.8f, 10.35f);
        yield return Walk(14.6f, 6.8f, 5.5f);
        yield return Use("Echo reset console");
        for (int j = 0; j < 3; j++) Assert.AreEqual(0, readState.Invoke(resetPuzzle, new object[]{j}));
        yield return Walk(14.6f, 6.8f, 10.35f);
        foreach (int ring in new[] { 1, 2, 3 })
        {
            yield return Walk(14.6f, 5.5f + 4.5f * ring, 10.35f);
            for (int press = 0; press < ring; press++) yield return Use($"Echo ring {ring} focus plate");
        }
        Assert.IsTrue(Read<bool>(manager,"EchoSolved"), "Echo can be solved again after a solved state is rotated and reset");
        Assert.IsTrue(IsCyanGlow(echoEnergy), "Correct alignment activates the local Echo energy channel");
        Assert.IsTrue(IsCyanGlow(echoWallConduit), "Correct alignment activates the right-wall conduit");
        var reactor = FindComponent("P4ReactorController");
        for (int progress = 1; progress <= 3; progress++)
        {
            reactor.GetType().GetMethod("RefreshPartial").Invoke(reactor, new object[]{progress});
            Assert.IsTrue(IsCyanGlow(echoWallConduit), $"Later stabilizer progress {progress} preserves the Echo conduit");
        }
        Log("Correct Echo alignment latched the wall conduit through later reactor progress updates");
        yield return Walk(14.6f, 14.5f, 17);
        yield return Aim(new Vector3(13.7f, 15, 7.5f));
        Assert.IsTrue(IsCyanGlow(echoEnergy));
        yield return Capture("Echo-aligned");
        yield return Walk(14.6f, 17.5f, 17);
        yield return Walk(14.6f, 17.5f, 10.75f);
        yield return Walk(14.6f, 15, 10.75f);
        yield return Use("Echo stabilizer console");
        Assert.AreEqual(4, Read<int>(manager, "Count"));
        Assert.IsTrue(IsCyanGlow(echoWallConduit), "Completing Echo leaves its conduit active");
        var checkpointManager = FindComponent("P4CheckpointManager");
        checkpointManager.GetType().GetMethod("Recover").Invoke(checkpointManager, new object[]{player});
        for (int frame = 0; frame < 3; frame++) yield return null;
        Assert.IsTrue(IsCyanGlow(echoWallConduit), "Checkpoint recovery preserves the activated Echo conduit");
        yield return Walk(14.6f, 14.5f, 10.35f);
        var postCheckpointRing = GameObject.Find("Echo ring 2 focus plate");
        var postCheckpointCenter = postCheckpointRing.GetComponentsInChildren<Transform>(true).First(t => t.name == "Echo center marker");
        int postCheckpointState = (int)readState.Invoke(resetPuzzle, new object[]{1});
        yield return ObserveRingPromptStability(2, postCheckpointRing, postCheckpointCenter.position, "post-checkpoint center");
        yield return Use("Echo ring 2 focus plate");
        Assert.AreEqual((postCheckpointState + 1) % 4, (int)readState.Invoke(resetPuzzle, new object[]{1}), "Ring 2 still rotates through real E input after checkpoint recovery");
        Assert.IsTrue(IsCyanGlow(echoWallConduit), "Ring experimentation after checkpoint recovery does not deactivate the conduit");
        yield return Walk(14.6f, 15, 10.75f);
        yield return Use("Echo stabilizer console");
        Assert.AreEqual(4, Read<int>(manager,"Count"));
        Assert.IsTrue(Read<string>(Read<Component>(hud,"notification"),"text").Contains("ALREADY STABILIZED"));
        // Move around the solid Echo console before switching back to vertical gravity.
        yield return Walk(14.6f, 17.5f, 10.75f);
        yield return Walk(14.6f, 17.5f, 14.7f);
        yield return Flip(Vector3.down);
        yield return Flip(Vector3.up);
        yield return Walk(4, 0, 1);
        yield return Walk(0, 0, 1);
        Assert.IsTrue(Read<bool>(FindComponent("P4ReactorController"), "Powered"));
        yield return Walk(0, 0, 26.2f);
        Assert.IsTrue(Read<bool>(FindComponent("P4CompletionTrigger"), "completed"));
        Assert.Greater(Read<float>(FindComponent("P4CheckpointManager"), "nextRecovery"), 0f, "Explicit checkpoint recovery ran during conduit persistence verification.");
        Log("Reactor powered, exit trigger completed after explicit checkpoint recovery.");
    }

    private IEnumerator WaitForBridge(int number)
    {
        var bridge = GameObject.Find("Crown extending walkway " + number).GetComponent<Collider>();
        for (int i = 0; i < 180 && Mathf.Abs(bridge.bounds.center.x) > .01f; i++) yield return null;
        Log($"Bridge {number} enabled={bridge.enabled} bounds={bridge.bounds}");
        Assert.IsTrue(bridge.enabled && Mathf.Abs(bridge.bounds.center.x) <= .01f);
    }
    private IEnumerator Flip(Vector3 expected)
    {
        yield return Tap(Key.F, Action(device,"activateAction"));
        yield return Land(expected);
    }

    private IEnumerator Land(Vector3 expected)
    {
        Vector3 from = Position;
        for (int i = 0; i < 180 && !Grounded; i++) yield return null;
        for (int i = 0; i < 30; i++) yield return null;
        Record($"Land from {from} delta={Position-from}");
        Assert.Greater(Vector3.Dot(expected, Up), .999f);
        Assert.IsTrue(Grounded);
    }

    private IEnumerator Walk(float x, float y, float z, bool jump = false)
    {
        Vector3 from = Position;
        Vector3 target = new Vector3(x,y,z);
        Vector3 delta = Vector3.ProjectOnPlane(target-from, Up);
        if (delta.magnitude < .25f) yield break;
        yield return Aim(camera.transform.position + delta);
        Keys(Key.W);
        for (int i = 0; i < 330 && Vector3.Dot(target-Position, delta.normalized) > .28f; i++)
        {
            if (jump && i == 4) Keys(Key.W, Key.Space);
            if (jump && i == 6) Keys(Key.W);
            yield return null;
        }
        Keys();
        for (int i = 0; i < 16; i++) yield return null;
        Record($"W jump={jump} from={from} delta={Position-from} goal={target}");
        Assert.Less(Vector3.ProjectOnPlane(target-Position, Up).magnitude, .55f);
        Assert.IsTrue(Grounded);
    }

    private P4WallProbe probe;

    private IEnumerator Observe(string label, Vector3 point)
    {
        yield return Aim(point);
        probe.Sample(label);
        yield return Capture(label);
    }

    private IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        var image = ScreenCapture.CaptureScreenshotAsTexture();
        string path = "Artifacts/Puzzle4_AutomatedTestReport/OrderIndependent/PhysicalRouteScreenshots/";
        System.IO.Directory.CreateDirectory(path);
        System.IO.File.WriteAllBytes(path + name + ".png", image.EncodeToPNG());
        UnityEngine.Object.Destroy(image);
    }

    private IEnumerator CheckRing(int number, int state)
    {
        var plate = GameObject.Find($"Echo ring {number} focus plate");
        var ring = plate.GetComponent(FindComponent("P4EchoRing").GetType());
        var puzzle = Read<Component>(ring, "puzzle");
        var rotor = Read<Transform>(ring, "rotor");
        var tip = rotor.Find("Echo pointer tip");
        var direction = (tip.position - rotor.position).normalized;
        var expected = plate.transform.rotation * new[] { Vector3.up, Vector3.forward, Vector3.down, Vector3.back }[state];
        int actual = (int)puzzle.GetType().GetMethod("State").Invoke(puzzle, new object[] { number - 1 });
        var viewport = camera.WorldToViewportPoint(tip.position);
        var lamp = plate.transform.Find($"Echo alignment lamp {number}").GetComponent<Renderer>();
        Assert.AreEqual(state == number, lamp.material.color.g > .8f);
        Assert.AreEqual(number + 1, plate.GetComponentsInChildren<Transform>().Count(t => t.name == "Ring identity notch"));
        Log($"Ring {number} state={actual} tip={tip.position:F3} direction={direction} viewport={viewport}");
        Assert.AreEqual(state, actual);
        Assert.Greater(Vector3.Dot(direction, expected), .999f);
        Assert.IsTrue(tip.GetComponent<Renderer>().enabled);
        Assert.IsTrue(viewport.z > 0 && viewport.x > 0 && viewport.x < 1 && viewport.y > 0 && viewport.y < 1);
        Assert.IsFalse(Physics.Linecast(camera.transform.position, tip.position, Read<LayerMask>(player,"GroundMask"), QueryTriggerInteraction.Ignore));
        if (!Read<bool>(manager,"EchoSolved"))
            Assert.IsFalse((bool)manager.GetType().GetMethod("CanActivate").Invoke(manager, new object[]{"Echo"}));
        yield return Capture($"Echo-{number}-state-{state}");
    }

    private IEnumerator Use(string name)
    {
        var obj = GameObject.Find(name);
        Assert.IsNotNull(obj, name);
        var grip = obj.transform.Find("Illuminated grip");
        var hub = obj.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "Echo center marker");
        if (grip) yield return Observe(name + "-grip", grip.GetComponent<Renderer>().bounds.center);
        else if (hub) yield return Observe(name + "-hub", hub.bounds.center);
        else if (name.StartsWith("Echo") && name != "Echo stabilizer console") yield return Observe(name, obj.GetComponent<Renderer>().bounds.center);
        else if (!grip) yield return Aim(obj.transform.position);


        Record($"Aim {name} hit={Read<RaycastHit>(interactor,"CurrentHit").collider}");
        Assert.IsNotNull(Target, name);
        Assert.AreSame(obj, Target.gameObject);
        Assert.IsTrue(Read<GameObject>(hud,"promptPanel").activeInHierarchy, name);
        if (hub) Assert.AreEqual("E  —  Rotate Ring " + name.Split(' ')[2], Read<string>(Read<Component>(hud,"prompt"),"text"));
        bool echoAlreadyComplete = name == "Echo stabilizer console" && (bool)manager.GetType().GetMethod("IsComplete").Invoke(manager, new object[]{"Echo"});
        if (name == "Echo stabilizer console" && !echoAlreadyComplete && !Read<bool>(manager,"EchoSolved"))
            Assert.AreEqual("E  —  Align the Echo rings first", Read<string>(Read<Component>(hud,"prompt"),"text"));
        if (name.StartsWith("Counterweight shutter"))
        {
            var hit = Read<RaycastHit>(interactor,"CurrentHit");
            var origin = Read<Transform>(interactor,"rayOrigin");
            string prompt = Read<string>(Read<Component>(hud,"prompt"),"text");
            Vector3 required = Read<Vector3>(Target,"requiredUp");
            Physics.Raycast(Position + Up * .25f, -Up, out RaycastHit support, .45f, Read<LayerMask>(player,"GroundMask"), QueryTriggerInteraction.Ignore);
            Log($"SHUTTER PRE-E focus={Target.gameObject.name} prompt={prompt} grounded={Grounded} playerUp={Up:F4} gravity={-Up:F4} requiredUp={required:F4} upDot={Vector3.Dot(Up,required):F4} support={(support.collider != null ? support.collider.name : "none")} supportDistance={support.distance:F3} hit={hit.collider} ray={origin.position:F3}/{origin.forward:F4} range={Read<float>(interactor,"interactDistance")} distance={hit.distance:F3} colliderSize={hit.collider.bounds.size:F3} trigger={hit.collider.isTrigger}");
            Assert.AreEqual("E  —  Release Shutter " + name.Split(' ')[2], prompt);
            Assert.AreSame(camera.transform, origin);
            Assert.AreSame(grip.gameObject, hit.collider.gameObject);
            yield return Capture("Shutter-" + name.Split(' ')[2]);
        }
        if (stabilitySamples.Add(name)) yield return ObserveFocusStability(name, obj);
        yield return Tap(Key.E, Action(handler, "interactAction"));
        Log($"E {name} count={Read<int>(manager,"Count")}");
        if (name.StartsWith("Counterweight shutter") || name.StartsWith("Echo ring") || name.EndsWith("stabilizer console"))
            Log($"GRAVITY POST-E target={name} up={Up:F4} gravity={-Up:F4} grounded={Grounded} notification={Read<string>(Read<Component>(hud,"notification"),"text")}");
        if (name.StartsWith("Counterweight shutter"))
            Log($"SHUTTER POST-E {name} count={Read<int>(manager,"shuttersOpened")} grounded={Grounded} notification={Read<string>(Read<Component>(hud,"notification"),"text")}");
    }

    private IEnumerator ObserveFocusStability(string label, GameObject expected)
    {
        bool wallTarget = label.StartsWith("Counterweight shutter") || label.StartsWith("Echo ring");
        if (wallTarget)
        {
            Renderer surface = label.StartsWith("Counterweight shutter")
                ? expected.transform.Find("Illuminated grip")?.GetComponent<Renderer>()
                : expected.GetComponent<Renderer>();
            if (surface != null)
            {
                Bounds bounds = surface.bounds;
                Vector3 center = bounds.center;
                Vector3[] axes = { camera.transform.right, camera.transform.up };
                foreach (Vector3 axis in axes)
                {
                    float reach = Mathf.Abs(axis.x) * bounds.extents.x + Mathf.Abs(axis.y) * bounds.extents.y + Mathf.Abs(axis.z) * bounds.extents.z;
                    foreach (float sign in new[] { -1f, 1f })
                    {
                        yield return Aim(center + axis * Mathf.Max(.015f, reach * .65f * sign));
                        for (int frame = 0; frame < 4; frame++) yield return null;
                        var edgeTarget = Target;
                        Log($"STABILITY edge {label} sign={sign:+0;-0} target={(edgeTarget != null ? edgeTarget.gameObject.name : "none")} prompt={(Read<GameObject>(hud,"promptPanel").activeInHierarchy ? Read<string>(Read<Component>(hud,"prompt"),"text") : "hidden")} hit={Read<RaycastHit>(interactor,"CurrentHit").collider}");
                    }
                }
                yield return Aim(center);
                float initialDistance = Read<RaycastHit>(interactor,"CurrentHit").distance;
                Keys(Key.W);
                for (int frame = 0; frame < 8; frame++) yield return null;
                Keys();
                for (int frame = 0; frame < 4; frame++) yield return null;
                float nearDistance = Read<RaycastHit>(interactor,"CurrentHit").distance;
                Log($"STABILITY closer {label} target={(Target != null ? Target.gameObject.name : "none")} distance={nearDistance:F3} start={initialDistance:F3} range={Read<float>(interactor,"interactDistance")}");
                Keys(Key.S);
                for (int frame = 0; frame < 8; frame++) yield return null;
                Keys();
                for (int frame = 0; frame < 4; frame++) yield return null;
                Log($"STABILITY farther {label} target={(Target != null ? Target.gameObject.name : "none")} distance={Read<RaycastHit>(interactor,"CurrentHit").distance:F3} range={Read<float>(interactor,"interactDistance")}");
                yield return Aim(center);
            }
        }

        int frames = wallTarget ? 150 : 30;
        int targetChanges = 0, promptChanges = 0, eligibilityChanges = 0, rendererChanges = 0, visibilityChanges = 0, mismatchFrames = 0;
        string previousTarget = Target != null ? Target.gameObject.name : "none";
        string previousPrompt = Read<GameObject>(hud,"promptPanel").activeInHierarchy ? Read<string>(Read<Component>(hud,"prompt"),"text") : "hidden";
        bool previousEligibility = Target != null && (bool)Target.GetType().GetMethod("CanInteract").Invoke(Target, new object[] { interactor });
        Renderer[] renderers = expected.GetComponentsInChildren<Renderer>(true);
        bool[] previousRendererStates = Array.ConvertAll(renderers, r => r.enabled);
        Renderer focusRenderer = wallTarget && label.StartsWith("Counterweight shutter")
            ? expected.transform.Find("Illuminated grip")?.GetComponent<Renderer>()
            : renderers.FirstOrDefault(r => r.enabled);
        bool previousRendererVisible = focusRenderer != null && focusRenderer.isVisible;
        for (int frame = 0; frame < frames; frame++)
        {
            if (wallTarget && frame < 24)
                MouseDelta(new Vector2(frame % 2 == 0 ? 1f : -1f, frame % 4 < 2 ? .5f : -.5f));
            yield return null;
            string currentTarget = Target != null ? Target.gameObject.name : "none";
            bool currentEligibility = Target != null && (bool)Target.GetType().GetMethod("CanInteract").Invoke(Target, new object[] { interactor });
            bool panelVisible = Read<GameObject>(hud,"promptPanel").activeInHierarchy;
            string currentPrompt = panelVisible ? Read<string>(Read<Component>(hud,"prompt"),"text") : "hidden";
            if (label.StartsWith("Echo ring"))
            {
                var hit = Read<RaycastHit>(interactor,"CurrentHit");
                Log($"ECHO FRAME {label} n={frame:D3} hit={(hit.collider != null ? hit.collider.name : "none")} ringHit={(hit.collider != null && hit.collider.gameObject == expected ? "yes" : "no")} focus={currentTarget} grounded={Grounded} up={Up:F4} eligible={currentEligibility} promptVisible={panelVisible} prompt={currentPrompt}");
                Assert.AreEqual(expected.name, currentTarget, $"Ring focus changed during 150 frame hold at frame {frame}");
                Assert.IsTrue(hit.collider != null && hit.collider.gameObject == expected, $"Ring collider lost ray focus at frame {frame}");
                Assert.IsTrue(panelVisible, $"Ring prompt became hidden at frame {frame}");
                Assert.AreEqual("E  —  Rotate Ring " + label.Split(' ')[2], currentPrompt, $"Wrong ring prompt at frame {frame}");
            }
            if (currentTarget != previousTarget)
            {
                targetChanges++;
                Log($"STABILITY target {label} frame={frame} {previousTarget}->{currentTarget} hit={Read<RaycastHit>(interactor,"CurrentHit").collider}");
            }
            if (currentPrompt != previousPrompt)
            {
                promptChanges++;
                Log($"STABILITY prompt {label} frame={frame} {previousPrompt}->{currentPrompt}");
            }
            if (currentEligibility != previousEligibility)
            {
                eligibilityChanges++;
                Log($"STABILITY eligibility {label} frame={frame} {previousEligibility}->{currentEligibility}");
            }
            if (frame > 30 && Target != null && Target.gameObject == expected && !panelVisible) mismatchFrames++;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].enabled != previousRendererStates[i]) rendererChanges++;
                previousRendererStates[i] = renderers[i].enabled;
            }
            bool currentRendererVisible = focusRenderer != null && focusRenderer.isVisible;
            if (currentRendererVisible != previousRendererVisible) visibilityChanges++;
            previousRendererVisible = currentRendererVisible;
            previousTarget = currentTarget;
            previousPrompt = currentPrompt;
            previousEligibility = currentEligibility;
        }
        Log($"STABILITY summary {label} frames={frames} centerTarget={(Target != null ? Target.gameObject.name : "none")} targetChanges={targetChanges} promptChanges={promptChanges} eligibilityChanges={eligibilityChanges} rendererEnableChanges={rendererChanges} rendererVisibilityChanges={visibilityChanges} focusedHiddenFrames={mismatchFrames} distance={Read<RaycastHit>(interactor,"CurrentHit").distance:F3} range={Read<float>(interactor,"interactDistance")}");
        if (label.StartsWith("Echo ring"))
        {
            Assert.AreEqual(0, targetChanges, label + " focus changed during the prompt hold");
            Assert.AreEqual(0, promptChanges, label + " prompt changed during the prompt hold");
            Assert.AreEqual(0, mismatchFrames, label + " prompt was hidden while focused");
        }
    }

    private IEnumerator ObserveRingPromptStability(int number, GameObject expected, Vector3 point, string surface)
    {
        yield return Aim(point);
        string expectedPrompt = "E  —  Rotate Ring " + number;
        for (int frame = 0; frame < 150; frame++)
        {
            if (frame < 24) MouseDelta(new Vector2(frame % 2 == 0 ? .75f : -.75f, frame % 4 < 2 ? .35f : -.35f));
            yield return null;
            RaycastHit hit = Read<RaycastHit>(interactor, "CurrentHit");
            Assert.AreSame(expected, Target?.gameObject, $"Ring {number} lost focus while aiming at {surface}, frame {frame}");
            Assert.IsTrue(hit.collider != null && hit.collider.gameObject == expected, $"Ring {number} ray missed its focus plate at {surface}, frame {frame}");
            Assert.IsTrue(Read<GameObject>(hud, "promptPanel").activeInHierarchy, $"Ring {number} prompt hid at {surface}, frame {frame}");
            Assert.AreEqual(expectedPrompt, Read<string>(Read<Component>(hud, "prompt"), "text"), $"Ring {number} prompt changed at {surface}, frame {frame}");
        }
        Log($"ECHO SURFACE HOLD ring={number} surface={surface} frames=150 target={Target?.gameObject.name} prompt={Read<string>(Read<Component>(hud, "prompt"), "text")}");
    }

    private IEnumerator Tap(Key key, InputAction action)
    {
        Log($"Tap {key} from={Position}");
        Keys(key);
        yield return null;
        Assert.IsTrue(action.WasPressedThisFrame(), action.name);
        Assert.AreEqual(InputActionPhase.Performed, action.phase);
        Keys();
        for (int i = 0; i < 4; i++) yield return null;
    }

    private IEnumerator Aim(Vector3 point)
    {
        Vector3 direction = (point - camera.transform.position).normalized;
        Vector3 facing = Read<Vector3>(player, "Facing");
        float yaw = Vector3.SignedAngle(facing, Vector3.ProjectOnPlane(direction, Up), Up);
        float pitch = Vector3.Angle(camera.transform.forward, Up) - Vector3.Angle(direction, Up);
        MouseDelta(new Vector2(yaw, pitch) / .12f);
        for (int i = 0; i < 5; i++) yield return null;
    }

    private void Record(string step)
    {
        Physics.Raycast(Position + Up * .25f, -Up, out RaycastHit support, .45f, Read<LayerMask>(player, "GroundMask"), QueryTriggerInteraction.Ignore);
        var hits = Physics.OverlapSphere(Position + Up * .2f, .35f)
            .Where(c => !c.transform.IsChildOf(player.transform)).Select(c => c.name);
        Log($"{step} pos={Position:F3} gravity={-Up} up={Up} grounded={Grounded} support={support.collider?.name} nearby={string.Join(",",hits)}");
    }

    private static Scene LoadSceneInPlayMode(string path)
    {
        Type editorSceneManager = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("UnityEditor.SceneManagement.EditorSceneManager", false))
            .FirstOrDefault(t => t != null);
        Assert.IsNotNull(editorSceneManager, "EditorSceneManager is available in the Editor Play Mode test host.");
        MethodInfo load = editorSceneManager.GetMethod(
            "LoadSceneInPlayMode",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(string), typeof(LoadSceneParameters) },
            null);
        Assert.IsNotNull(load, "Installed Unity exposes LoadSceneInPlayMode(string, LoadSceneParameters).");
        object result = load.Invoke(null, new object[] { path, new LoadSceneParameters(LoadSceneMode.Additive) });
        return (Scene)result;
    }

    private static Component FindComponent(string typeName)
    {
        Type type = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
            .FirstOrDefault(t => t.Name == typeName);
        return type == null ? null : UnityEngine.Object.FindAnyObjectByType(type) as Component;
    }

    private static InputAction Action(Component component, string fieldName)
    {
        return component?.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(component) as InputAction;
    }

    private static T Read<T>(Component component, string memberName)
    {
        if (component == null)
            throw new InvalidOperationException(memberName);
        Type type = component.GetType();
        PropertyInfo property = type.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (property != null)
            return (T)property.GetValue(component);
        FieldInfo field = type.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(field, memberName);
        return (T)field.GetValue(component);
    }

    private void AssertBound(InputAction action, Keyboard keyboard, string suffix, string label)
    {
        Assert.IsNotNull(action, label + " action exists.");
        Assert.IsTrue(action.enabled, label + " action is enabled.");
        Assert.IsTrue(action.controls.Any(c => c.device == keyboard && c.path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)), label + " binds to the synthetic keyboard.");
        Log(label + " binding resolves to Keyboard#" + keyboard.deviceId + ".");
    }

}










