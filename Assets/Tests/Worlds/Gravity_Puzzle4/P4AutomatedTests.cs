using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class P4AutomatedTests
{
    private const string ScenePath = "Assets/Scenes/Sandboxes/Sandbox_Surya_GravityPuzzle4.unity";
    private readonly List<string> checks = new List<string>();
    private readonly List<string> failures = new List<string>();
    private readonly List<string> runtimeErrors = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureSyntheticKeyboardExists()
    {
        if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
    }

    [UnityTest]
    public IEnumerator SceneInitializationGravityAndProgression()
    {
        Directory.CreateDirectory("Artifacts/Puzzle4_AutomatedTestReport/Screenshots");
        Application.logMessageReceived += OnLog;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        yield return new EnterPlayMode();
        for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();

        Check(SceneManager.GetActiveScene().path == ScenePath, "Actual Puzzle 4 scene loaded in Play Mode");
        CheckSceneHasNoMissingScripts();
        Type playerType = FindType("FirstPersonController");
        Type deviceType = FindType("GravityDeviceController");
        Type interactorType = FindType("Interactor");
        Type managerType = FindType("SuryaP4.P4StabilizerManager");
        Type hudType = FindType("SuryaP4.P4HUDController");
        Type checkpointType = FindType("SuryaP4.P4CheckpointManager");
        Type reactorType = FindType("SuryaP4.P4ReactorController");
        Type echoType = FindType("SuryaP4.P4EchoAlignmentPuzzle");
        Type stabilizerType = FindType("SuryaP4.P4Stabilizer");
        Type hintType = FindType("SuryaP4.P4HintConsole");
        Type completionType = FindType("SuryaP4.P4CompletionTrigger");
        Check(new[] { playerType, deviceType, interactorType, managerType, hudType, checkpointType, reactorType, echoType, stabilizerType, hintType, completionType }.All(t => t != null), "All required runtime component types resolve");

        Component player = One(playerType, "Player controller");
        Component device = One(deviceType, "Gravity device");
        Component interactor = One(interactorType, "Interactor");
        Component manager = One(managerType, "Stabilizer manager");
        Component hud = One(hudType, "P4 HUD");
        Component checkpointManager = One(checkpointType, "Checkpoint manager");
        Component reactor = One(reactorType, "Reactor");
        Component echo = One(echoType, "Echo puzzle");
        CheckMechanisms();
        CheckInteractionWiring(interactor, hud);
        CheckReferences(manager, new[] { "hud", "reactor", "echo", "device" });
        CheckReferences(hud, new[] { "manager" });
        CheckReferences(checkpointManager, new[] { "player", "hud", "initialCheckpoint" });
        CheckReferences(reactor, new[] { "rings", "core", "reactorLight", "exitDoor", "conduits" });
        CheckReferences(echo, new[] { "target", "rings", "beam", "confirmations", "rightWallConduit" });
        Check(interactor != null && !Bool(interactor, "RendersPrompt"), "Single camera Interactor owns focus without rendering a duplicate prompt");
        Check(FindAll(interactorType).Length == 1, "Only one Interactor exists in the P4 scene");
        if (player != null) CaptureViews(player);
        Record("NOT TESTED", "Scene-wide physics and gameplay", "Manager gates are covered by a separate test; physical routes and player-driven traversal remain unverified.");
        WriteReport();
        Application.logMessageReceived -= OnLog;
        yield return new ExitPlayMode();
        if (failures.Count > 0) Assert.Fail("P4 scene initialization checks failed: " + string.Join("; ", failures));
        yield break;
    }

    [UnityTest]
    public IEnumerator ManagerSecurityAndAllLegitimateOrders()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        yield return new EnterPlayMode();
        yield return null;
        Time.timeScale = 1f;
        Time.captureFramerate = 60;
        Component scenePlayer = One(FindType("FirstPersonController"), "Player for gravity rejection test");
        Component sceneInteractor = One(FindType("Interactor"), "Interactor for gravity rejection test");
        Type managerType = FindType("SuryaP4.P4StabilizerManager");
        Type stabilizerType = FindType("SuryaP4.P4Stabilizer");
        Type reactorType = FindType("SuryaP4.P4ReactorController");
        Type echoType = FindType("SuryaP4.P4EchoAlignmentPuzzle");
        Type ringType = FindType("SuryaP4.P4EchoRing");
        Type deviceType = FindType("GravityDeviceController");
        Type mechanismKind = FindType("SuryaP4.P4MechanismController").GetNestedType("Kind");
        string[] ids = { "Anchor", "Counterweight", "Crown", "Echo" };
        string[][] orders = Permutations(ids).ToArray();
        int orderIndex = 0;
        GameObject retainedRoot = null;
        Component retainedReactor = null;
        Transform retainedDoor = null;
        foreach (string[] order in orders)
        {
            bool retain = orderIndex++ == orders.Length - 1;
            GameObject root = new GameObject("P4 manager gate test rig");
            root.SetActive(false);
            GameObject deviceObject = new GameObject("Test gravity device"); deviceObject.transform.SetParent(root.transform, false); deviceObject.SetActive(false);
            Component device = deviceObject.AddComponent(deviceType);
            Component echo = root.AddComponent(echoType);
            Array noRings = Array.CreateInstance(ringType, 0);
            Invoke(echo, "Configure", noRings, new[] { 1, 2, 3 }, null, Array.Empty<Renderer>());
            GameObject doorObject = new GameObject("Test exit door"); doorObject.transform.SetParent(root.transform, false);
            Component reactor = root.AddComponent(reactorType);
            Invoke(reactor, "Configure", Array.Empty<Transform>(), null, null, doorObject.transform, Array.Empty<Renderer>());
            Component hud = root.AddComponent(FindType("SuryaP4.P4HUDController"));
            Component manager = root.AddComponent(managerType); ((Behaviour)manager).enabled = false;
            Invoke(manager, "Configure", hud, reactor, echo, device, null);
            Vector3[] axes = { Vector3.up, Vector3.right, Vector3.down, Vector3.left };
            Dictionary<string, Component> stabilizers = new Dictionary<string, Component>();
            for (int i = 0; i < ids.Length; i++)
            {
                GameObject go = new GameObject(ids[i] + " test stabilizer"); go.transform.SetParent(root.transform, false);
                Component stabilizer = go.AddComponent(stabilizerType);
                Invoke(stabilizer, "Configure", ids[i], axes[i], manager, null, null, ids[i] == "Echo");
                stabilizers.Add(ids[i], stabilizer);
            }
            GameObject unknownGo = new GameObject("Unknown test stabilizer"); unknownGo.transform.SetParent(root.transform, false);
            Component unknown = unknownGo.AddComponent(stabilizerType);
            Invoke(unknown, "Configure", "Unlisted", Vector3.up, manager, null, null, false);
            root.SetActive(true);
            Invoke(device, "UnlockDevice");
            for (int i = 0; i < 3; i++) Invoke(manager, "MechanismOpened", Enum.Parse(FindType("SuryaP4.P4MechanismController").GetNestedType("Kind"), "Shutter"));
            for (int i = 0; i < 2; i++) Invoke(manager, "MechanismOpened", Enum.Parse(FindType("SuryaP4.P4MechanismController").GetNestedType("Kind"), "Iris"));
            for (int ring = 0; ring < 3; ring++) for (int i = 0; i < ring + 1; i++) Invoke(echo, "Rotate", ring);
            foreach (string id in ids)
                Check((bool)Invoke(manager, "CanActivate", id), id + " is available from local prerequisites before any stabilizer activation");
            Check(!(bool)Invoke(manager, "CanActivate", "not-a-stabilizer"), "Unknown ID rejected");
            Check(!(bool)Invoke(manager, "Complete", unknown), "Unknown registered stabilizer completion rejected");
            Check((bool)Invoke(manager, "CanActivate", "Anchor"), "Unlocked device permits Anchor");
            if (scenePlayer != null && sceneInteractor != null)
            {
                scenePlayer.GetType().GetMethod("SetGravityUp", BindingFlags.Instance | BindingFlags.Public).Invoke(scenePlayer, new object[] { Vector3.down });
                Invoke(stabilizers["Anchor"], "Interact", sceneInteractor);
                Check((int)Property(manager, "Count") == 0, "Anchor interaction rejects wrong gravity without completing");
                scenePlayer.GetType().GetMethod("SetGravityUp", BindingFlags.Instance | BindingFlags.Public).Invoke(scenePlayer, new object[] { Vector3.up });
            }
            else Record("NOT TESTED", "Wrong-gravity stabilizer interaction", "Actual scene player or Interactor did not initialize.");
            Check(!Bool(reactor, "Powered"), "Reactor stays off below 4/4");
            foreach (string id in order)
            {
                Check((bool)Invoke(manager, "CanActivate", id), id + " remains available in order " + string.Join("/", order));
                Check((bool)Invoke(manager, "Complete", stabilizers[id]), id + " completes in order " + string.Join("/", order));
                Check(!(bool)Invoke(manager, "Complete", stabilizers[id]), id + " duplicate completion rejected");
                Check((int)Property(manager, "Count") == Array.IndexOf(order, id) + 1, "Progress increments exactly once in order " + string.Join("/", order));
                if ((int)Property(manager, "Count") < 4)
                    Check(!Bool(reactor, "Powered"), "Reactor remains off before 4/4 in order " + string.Join("/", order));
            }
            Check((int)Property(manager, "Count") == 4, "Order reaches exactly 4/4");
            Check(!Bool(reactor, "Powered"), "Reactor waits for synchronization");
            if (retain) { retainedRoot = root; retainedReactor = reactor; retainedDoor = doorObject.transform; }
            else UnityEngine.Object.Destroy(root);
        }
        Check(orderIndex == 24, "All 24 completion orders executed");
        Check(Time.timeScale > 0f, "Unity gameplay time is advancing for reactor synchronization");
        for (int frame = 0; frame < 1200 && retainedReactor != null && !Bool(retainedReactor, "Powered"); frame++) yield return null;
        bool isPowered = retainedReactor != null && Bool(retainedReactor, "Powered");
        bool isSyncing = retainedReactor != null && (bool)Field(retainedReactor, "syncing");
        Check(isPowered, "Reactor becomes powered after the legitimate 4/4 synchronization (reactor=" + (retainedReactor != null) + ", active=" + (retainedReactor != null && retainedReactor.gameObject.activeInHierarchy) + ", enabled=" + (retainedReactor != null && ((Behaviour)retainedReactor).enabled) + ", syncing=" + isSyncing + ", timescale=" + Time.timeScale + ")");
        for (int frame = 0; frame < 600 && retainedDoor != null && retainedDoor.localPosition.y <= 8.9f; frame++) yield return null;
        Check(retainedDoor != null && retainedDoor.localPosition.y > 8.9f, "Reactor synchronization opens the exit door (door=" + (retainedDoor != null ? retainedDoor.localPosition.y.ToString("F2") : "null") + ")");
        if (retainedRoot != null) UnityEngine.Object.Destroy(retainedRoot);
        Time.captureFramerate = 0;

        Record("NOT TESTED", "Wrong-gravity activation and grounded surface checks", "Requires a real player capsule grounded against each room surface; no bool is faked in this manager-only test.");
        Record("NOT TESTED", "Physical shutters/bridges, checkpoints, and E-ray interaction", "This state test checks gate counters but does not prove collision traversal or live ray focus.");
        yield return new ExitPlayMode();
        WriteReport();
        if (failures.Count > 0) Assert.Fail("P4 manager security checks failed: " + string.Join("; ", failures));
    }

    private IEnumerator ExerciseInputAndGravity(Component player, Component device)
    {
        MethodInfo setUp = player.GetType().GetMethod("SetGravityUp", BindingFlags.Instance | BindingFlags.Public);
        Keyboard keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        if (setUp == null || keyboard == null) { Record("BLOCKED", "Gravity key input", "Player API or synthetic keyboard unavailable"); yield break; }
        Invoke(device, "UnlockDevice");
        Check(Bool(device, "IsUnlocked"), "Public device unlock API works");
        Vector3 up = (Vector3)Property(player, "Up");
        setUp.Invoke(player, new object[] { up });
        yield return PressKey(Key.F, keyboard);
        Check(Vector3.Dot((Vector3)Property(player, "Up"), -up) > .99f, "F input changes vertical gravity through real device/controller input actions");
        yield return new WaitForSeconds(.6f);
        yield return PressKey(Key.G, keyboard);
        Check(Vector3.Dot((Vector3)Property(player, "Up"), up) > .99f, "G input flips gravity on the current axis through player input handler");
        yield return new WaitForSeconds(.6f);
        Vector3 priorUp = (Vector3)Property(player, "Up");
        Vector3 expectedZ = Vector3.Cross(priorUp, (Vector3)Property(player, "Facing")).normalized;
        yield return PressKey(Key.Z, keyboard);
        Check(Vector3.Dot((Vector3)Property(player, "Up"), expectedZ) > .99f, "Z input selects the existing left gravity mode");
        yield return new WaitForSeconds(.6f);
        Vector3 expectedX = -Vector3.Cross((Vector3)Property(player, "Up"), (Vector3)Property(player, "Facing")).normalized;
        yield return PressKey(Key.X, keyboard);
        Check(Vector3.Dot((Vector3)Property(player, "Up"), expectedX) > .99f, "X input selects the existing right gravity mode");
        setUp.Invoke(player, new object[] { Vector3.up });
        yield return new WaitForSeconds(.6f);
    }

    private static IEnumerator PressKey(Key key, Keyboard keyboard)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
    }

    private IEnumerator ExerciseGroundContacts(Component player)
    {
        MethodInfo setUp = player.GetType().GetMethod("SetGravityUp", BindingFlags.Instance | BindingFlags.Public);
        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (setUp == null || rb == null) { Record("BLOCKED", "Gravity-surface grounding", "Missing actual player gravity API or Rigidbody"); yield break; }
        Vector3[] ups = { Vector3.up, Vector3.right, Vector3.down, Vector3.left };
        Vector3[] feet = { new Vector3(0f, .05f, -16f), new Vector3(-14.6f, 12f, -1f), new Vector3(0f, 24.1f, 8f), new Vector3(14.6f, 12f, 13f) };
        string[] names = { "floor", "left wall", "ceiling", "right wall" };
        for (int i = 0; i < ups.Length; i++)
        {
            if (Vector3.Dot((Vector3)Property(player, "Up"), ups[i]) < .99f) setUp.Invoke(player, new object[] { ups[i] });
            player.transform.position = feet[i];
            rb.position = feet[i];
            rb.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            for (int frame = 0; frame < 14; frame++) yield return new WaitForFixedUpdate();
            Check(Vector3.Dot((Vector3)Property(player, "Up"), ups[i]) > .99f, "Actual player Up vector set for " + names[i]);
            Check(Bool(player, "IsGrounded"), "Actual capsule/physics grounds on the " + names[i]);
        }
    }

    private void RunProgressionOrders(Type managerType, Type stabilizerType, Type reactorType, Component device, Component sceneHud, Component echo)
    {
        string[][] orders = {
            new[] { "Counterweight", "Crown", "Echo" }, new[] { "Counterweight", "Echo", "Crown" },
            new[] { "Crown", "Counterweight", "Echo" }, new[] { "Crown", "Echo", "Counterweight" },
            new[] { "Echo", "Counterweight", "Crown" }, new[] { "Echo", "Crown", "Counterweight" }
        };
        foreach (string[] order in orders)
        {
            GameObject root = new GameObject("TEST ONLY — Progression order " + string.Join("-", order));
            root.SetActive(false);
            Type echoType = echo.GetType();
            Component testEcho = root.AddComponent(echoType);
            Array emptyRings = Array.CreateInstance(FindType("SuryaP4.P4EchoRing"), 0);
            Invoke(testEcho, "Configure", emptyRings, new[] { 1, 2, 3 }, null, Array.Empty<Renderer>());
            Component testReactor = root.AddComponent(reactorType);
            Invoke(testReactor, "Configure", Array.Empty<Transform>(), null, null, null, Array.Empty<Renderer>());
            Component testManager = root.AddComponent(managerType);
            Invoke(testManager, "Configure", sceneHud, testReactor, testEcho, device, null);
            string[] ids = { "Anchor", "Counterweight", "Crown", "Echo" };
            Vector3[] axes = { Vector3.up, Vector3.right, Vector3.down, Vector3.left };
            Dictionary<string, Component> controls = new Dictionary<string, Component>();
            for (int i = 0; i < ids.Length; i++)
            {
                GameObject control = new GameObject("TEST ONLY — " + ids[i]);
                control.transform.SetParent(root.transform, false);
                Component stabilizer = control.AddComponent(stabilizerType);
                Invoke(stabilizer, "Configure", ids[i], axes[i], testManager, null, null, ids[i] == "Echo");
                controls.Add(ids[i], stabilizer);
            }
            root.SetActive(true);
            Check(!(bool)Invoke(testManager, "CanActivate", "Counterweight"), "Counterweight is locked until Anchor on progression order " + string.Join("/", order));
            Check(!(bool)Invoke(testManager, "CanActivate", "Crown"), "Crown is locked until Anchor on progression order " + string.Join("/", order));
            Check(!(bool)Invoke(testManager, "CanActivate", "Echo"), "Echo is locked until Anchor on progression order " + string.Join("/", order));
            Check(!(bool)Invoke(testManager, "Complete", controls["Counterweight"]), "Manager rejects direct completion of locked Counterweight");
            Check((bool)Invoke(testManager, "Complete", controls["Anchor"]), "Anchor activates first for order " + string.Join("/", order));
            Check(!(bool)Invoke(testManager, "Complete", controls["Anchor"]), "Duplicate Anchor activation is rejected");
            foreach (string id in order)
            {
                if (id == "Counterweight") for (int n = 0; n < 3; n++) Invoke(testManager, "MechanismOpened", Enum.Parse(FindType("SuryaP4.P4MechanismController").GetNestedType("Kind"), "Shutter"));
                if (id == "Crown") for (int n = 0; n < 2; n++) Invoke(testManager, "MechanismOpened", Enum.Parse(FindType("SuryaP4.P4MechanismController").GetNestedType("Kind"), "Iris"));
                if (id == "Echo") for (int ring = 0; ring < 3; ring++) for (int n = 0; n < ring + 1; n++) Invoke(testEcho, "Rotate", ring);
                Check((bool)Invoke(testManager, "CanActivate", id), id + " unlocks in progression order " + string.Join("/", order));
                Check((bool)Invoke(testManager, "Complete", controls[id]), id + " activation counts once in progression order " + string.Join("/", order));
                Check(!(bool)Invoke(testManager, "Complete", controls[id]), id + " duplicate activation rejected in progression order " + string.Join("/", order));
                Check((int)Property(testManager, "Count") <= 4, "Progress never exceeds 4/4");
            }
            Check((int)Property(testManager, "Count") == 4, "All six valid completion orders reach exactly 4/4");
            UnityEngine.Object.Destroy(root);
        }
    }

    private static IEnumerable<string[]> Permutations(string[] values)
    {
        foreach (string[] result in Permute(values, 0)) yield return result;
    }

    private static IEnumerable<string[]> Permute(string[] values, int index)
    {
        if (index == values.Length) { yield return (string[])values.Clone(); yield break; }
        for (int i = index; i < values.Length; i++)
        {
            (values[index], values[i]) = (values[i], values[index]);
            foreach (string[] result in Permute(values, index + 1)) yield return result;
            (values[index], values[i]) = (values[i], values[index]);
        }
    }

    private IEnumerator TestSceneReactor(Component manager, Component[] stabilizers, Component reactor)
    {
        Check(!Bool(reactor, "Powered"), "Scene reactor starts unpowered");
        MethodInfo complete = manager.GetType().GetMethod("Complete", BindingFlags.Instance | BindingFlags.Public);
        if (complete == null || stabilizers.Length != 4) yield break;
        Type mechanismType = FindType("SuryaP4.P4MechanismController");
        Type kindType = mechanismType.GetNestedType("Kind");
        for (int i = 0; i < 3; i++) Invoke(manager, "MechanismOpened", Enum.Parse(kindType, "Shutter"));
        for (int i = 0; i < 2; i++) Invoke(manager, "MechanismOpened", Enum.Parse(kindType, "Iris"));
        for (int i = 0; i < 4; i++) complete.Invoke(manager, new[] { stabilizers[i] });
        Check((int)Property(manager, "Count") == 4, "Scene progression reaches 4/4 using four scene stabilizers");
        Check(!Bool(reactor, "Powered"), "Reactor does not power before synchronization duration completes");
        yield return new WaitForSeconds(7.5f);
        Check(Bool(reactor, "Powered"), "Actual scene reactor powers after final synchronization");
        Transform door = (Transform)Reference(reactor, "exitDoor");
        Check(door != null && door.localPosition.y > 13f, "Actual exit door finishes open after reactor synchronization");
    }

    private void CheckMechanisms()
    {
        Type mechanismType = FindType("SuryaP4.P4MechanismController");
        if (mechanismType == null) return;
        Component[] mechanisms = FindAll(mechanismType);
        Component[] shutters = mechanisms.Where(c => EnumValue(c, "kind") == "Shutter").ToArray();
        Component[] irises = mechanisms.Where(c => EnumValue(c, "kind") == "Iris").ToArray();
        Check(shutters.Length == 3, "Three physical Counterweight shutters initialized");
        Check(irises.Length == 2, "Two physical Crown iris bridges initialized");
        foreach (Component control in irises)
        {
            Transform bridge = (Transform)Reference(control, "movingPart");
            Check(bridge != null && bridge.GetComponent<Collider>() != null, "Crown bridge has a physical collider");
            if (bridge != null)
            {
                Check(!bridge.GetComponent<Collider>().enabled, "Crown bridge starts gated until its iris is opened");
                Check(Mathf.Abs(bridge.position.x - 8.2f) < .05f, "Crown bridge starts retracted away from route");
            }
        }
        Component echo = One(FindType("SuryaP4.P4EchoAlignmentPuzzle"), "Echo puzzle");
        if (echo != null)
        {
            Component[] rings = FindAll(FindType("SuryaP4.P4EchoRing"));
            Check(rings.Length == 3, "Three physical Echo ring controls initialized");
            Check(rings.All(r => Reference(r, "rotor") != null), "Every Echo ring has an animated rotor reference");
        }
    }

    private void CheckInteractionWiring(Component interactor, Component hud)
    {
        if (interactor == null || hud == null) return;
        Check(interactor.GetType().GetEvent("TargetChanged") != null && interactor.GetType().GetEvent("Interacted") != null, "Actual Interactor focus and interaction events are available");
        Check(!Bool(interactor, "RendersPrompt"), "Single prompt ownership remains with P4 HUD");
        Check(hud.GetComponentInChildren<Canvas>(true) != null, "Objective and prompt Canvas initialized");
        Record("NOT TESTED", "Ray target focus switching and E-key prompt update", "Requires target ray positioning and synthetic E action against live focus; current harness only checks real Interactor/HUD wiring");
    }

    private void CheckSceneHasNoMissingScripts()
    {
        List<string> missing = new List<string>();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                foreach (Component component in t.GetComponents<Component>())
                    if (component == null)
                    {
                        string source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                        string entry = HierarchyPath(t) + (string.IsNullOrEmpty(source) ? "" : " [prefab: " + source + "]");
                        missing.Add(entry);
                        Debug.LogError("[P4 MISSING SCRIPT COMPONENT] " + entry);
                    }
        Check(missing.Count == 0, "No missing script components in loaded Puzzle 4 scene (" + missing.Count + ")" + (missing.Count == 0 ? "" : ": " + string.Join("; ", missing)));
    }

    private static string HierarchyPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
        return path;
    }

    private void CheckReferences(Component component, string[] names)
    {
        if (component == null) return;
        foreach (string field in names)
        {
            object value = Field(component, field);
            bool valid = value != null;
            if (value is Array array) valid = array.Length > 0 && array.Cast<object>().All(x => x != null);
            Check(valid, component.GetType().Name + " serialized reference '" + field + "' is assigned");
        }
    }

    private void CaptureViews(Component player)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Record("BLOCKED", "Game camera screenshots", "Batch run has no graphics device (-nographics)");
            return;
        }
        if (player == null) return;
        Camera camera = player.GetComponentInChildren<Camera>(true);
        if (camera == null) return;
        Transform t = camera.transform;
        Vector3 savedPos = t.position; Quaternion savedRot = t.rotation;
        Directory.CreateDirectory("Artifacts/Puzzle4_AutomatedTestReport/ImprovedScreenshots");
        Capture(camera, "01_entrance_reactor.png", new Vector3(0, 4.2f, -18.2f), new Vector3(0, 11.8f, 1f), Vector3.up);
        Capture(camera, "02_reactor_stabilizers.png", new Vector3(0, 12f, -27f), new Vector3(0, 12f, 1f), Vector3.up);
        Capture(camera, "03_counterweight_wall.png", new Vector3(-11f, 13.3f, -6f), new Vector3(-14.2f, 15f, -1f), Vector3.up);
        Capture(camera, "04_crown_ceiling.png", new Vector3(11.8f, 22f, 2f), new Vector3(8.2f, 23.65f, 12f), Vector3.down);
        Capture(camera, "05_echo_wall.png", new Vector3(4.5f, 16f, 7.5f), new Vector3(13.8f, 16f, 7.5f), Vector3.up, 80f);
        Capture(camera, "06_exit_approach.png", new Vector3(0f, 4.5f, 9f), new Vector3(0f, 8f, 21.5f), Vector3.up);
        t.position = savedPos; t.rotation = savedRot;
    }

    private static void Capture(Camera camera, string fileName, Vector3 pos, Vector3 lookAt, Vector3 cameraUp, float fieldOfView = 60f)
    {
        float previousFieldOfView = camera.fieldOfView;
        camera.fieldOfView = fieldOfView;
        camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos, cameraUp));
        RenderTexture rt = new RenderTexture(1280, 720, 24);
        camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
        Texture2D image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
        File.WriteAllBytes(Path.Combine("Artifacts/Puzzle4_AutomatedTestReport/ImprovedScreenshots", fileName), image.EncodeToPNG());
        camera.targetTexture = null; RenderTexture.active = null;
        camera.fieldOfView = previousFieldOfView;
        UnityEngine.Object.Destroy(image); rt.Release(); UnityEngine.Object.Destroy(rt);
    }

    private void OnLog(string condition, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) runtimeErrors.Add(type + ": " + condition);
    }

    private void Check(bool pass, string name)
    {
        checks.Add((pass ? "PASSED" : "FAILED") + " — " + name);
        if (!pass) failures.Add(name);
        Debug.Log((pass ? "[P4 TEST PASS] " : "[P4 TEST FAIL] ") + name);
    }

    private void Record(string status, string name, string detail) => checks.Add(status + " — " + name + " — " + detail);

    private void WriteReport()
    {
        string report = "{\n  \"unityVersion\": \"" + Application.unityVersion + "\",\n  \"editorExecutable\": \"C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Unity.exe\",\n  \"testFramework\": \"com.unity.test-framework 1.9.0\",\n  \"scene\": \"" + ScenePath + "\",\n  \"passed\": " + checks.Count(c => c.StartsWith("PASSED")) + ",\n  \"failed\": " + checks.Count(c => c.StartsWith("FAILED")) + ",\n  \"blockedOrNotTested\": " + checks.Count(c => c.StartsWith("BLOCKED") || c.StartsWith("NOT TESTED")) + ",\n  \"checks\": [\n    \"" + string.Join("\",\n    \"", checks.Select(c => c.Replace("\\", "\\\\").Replace("\"", "\\\""))) + "\"\n  ]\n}\n";
        File.WriteAllText("Artifacts/Puzzle4_AutomatedTestReport/report.json", report);
    }

    private static Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
    private static Component[] FindAll(Type type)
    {
        if (type == null) return Array.Empty<Component>();
        UnityEngine.Object[] found = UnityEngine.Object.FindObjectsByType(type, FindObjectsSortMode.None);
        List<Component> valid = new List<Component>(found.Length);
        foreach (UnityEngine.Object item in found)
        {
            if (item == null) continue;
            Component component = item as Component;
            if (component == null) continue;
            GameObject go = component.gameObject;
            if (go == null) continue;
            Scene scene = go.scene;
            if (scene.IsValid() && scene.isLoaded) valid.Add(component);
        }
        return valid.ToArray();
    }
    private Component One(Type type, string name)
    {
        Debug.Log("[P4 TEST TRACE] locating " + name + " using " + (type == null ? "<null type>" : type.FullName));
        Component[] values = FindAll(type);
        Debug.Log("[P4 TEST TRACE] found " + values.Length + " " + name + " component(s)");
        Check(values.Length == 1, name + " count is one (found " + values.Length + ")");
        Debug.Log("[P4 TEST TRACE] selecting " + name + " from result array");
        Component selected = values.Length == 0 ? null : values[0];
        Debug.Log("[P4 TEST TRACE] selected " + name + ": " + (selected == null ? "<null>" : selected.gameObject.name));
        return selected;
    }
    private static object Property(Component c, string name) => c.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(c);
    private static bool Bool(Component c, string name) => (bool)Property(c, name);
    private static object Field(Component c, string name) => c.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.GetValue(c);
    private static object Reference(Component c, string name) => Field(c, name);
    private static string EnumValue(Component c, string name) => Field(c, name)?.ToString();
    private static object Invoke(Component c, string name, params object[] args) => c.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(c, args);
}
