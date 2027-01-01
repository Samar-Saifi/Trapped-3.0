using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using SuryaYS;

[InitializeOnLoad]
public static class GravityCoreExitBridgePlayModeTest
{
    private const string ScenePath = "Assets/Scenes/Surya_YS/TheRift_Puzzle1_YS.unity";
    private const string SessionKey = "YS.Puzzle1.ExitBridgeTest";
    private static int phase;
    private static float deadline;
    private static YSGravityCore core;
    private static FirstPersonController player;
    private static Transform exitBridge;
    private static Vector3 restPosition;
    private static Transform exitDoor;
    private static YSBoundaryGuard boundary;

    static GravityCoreExitBridgePlayModeTest()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        if (SessionState.GetBool(SessionKey, false) && EditorApplication.isPlaying)
            EditorApplication.update += Tick;
    }

    [MenuItem("Tools/Puzzle 1/Run Gravity Core Exit Bridge Play Mode Test")]
    public static void Run()
    {
        if (EditorSceneManagerCompat.ActiveScenePath() != ScenePath)
            throw new InvalidOperationException("Open the Puzzle 1 scene before running this test.");
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode before running this test.");
        SessionState.SetBool(SessionKey, true);
        phase = 0;
        EditorApplication.isPlaying = true;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKey, false))
        {
            phase = 0;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(SessionKey, false);
        }
    }

    private static void Tick()
    {
        try
        {
            if (!EditorApplication.isPlaying) return;
            if (phase == 0)
            {
                core = UnityEngine.Object.FindAnyObjectByType<YSGravityCore>();
                player = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
                var device = UnityEngine.Object.FindAnyObjectByType<GravityDeviceController>();
                boundary = UnityEngine.Object.FindAnyObjectByType<YSBoundaryGuard>();
                if (core == null || player == null || device == null || boundary == null)
                    throw new InvalidOperationException("Missing runtime Gravity Core, Player, Gravity Device, or Boundary Guard.");

                exitBridge = GetField<Transform>(core, "exitBridge");
                exitDoor = GetField<Transform>(core, "exitDoor");
                var transferBridge = GetField<Transform>(core, "bridge");
                if (exitBridge == null || exitDoor == null || transferBridge == null)
                    throw new InvalidOperationException("A serialized bridge or exit door reference is missing.");
                if (exitBridge.name != "Powered exit bridge")
                    throw new InvalidOperationException($"exitBridge resolves to '{exitBridge.name}', expected 'Powered exit bridge'.");
                if (exitBridge == transferBridge)
                    throw new InvalidOperationException("exitBridge incorrectly references the transfer bridge.");

                var bridgeCollider = exitBridge.GetComponent<Collider>();
                if (bridgeCollider == null || !bridgeCollider.enabled || bridgeCollider.isTrigger)
                    throw new InvalidOperationException("Powered exit bridge has no enabled solid collider.");
                restPosition = exitBridge.position;
                var gatesAtStart = GetField<YSGate[]>(core, "gates");
                for (int i = 0; i <= 2 && i < gatesAtStart.Length; i++)
                    typeof(YSGate).GetField("open", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(gatesAtStart[i], true);
                device.UnlockDevice();
                core.Operate(YSCoreStation.Control.Brake);
                player.SetGravityUp(Vector3.down);
                if (player.Up != Vector3.down)
                    throw new InvalidOperationException("Runtime Player did not enter inverted gravity.");
                phase = 1;
                deadline = Time.realtimeSinceStartup + 10f;
                Debug.Log($"YS_EXIT_BRIDGE_TEST start object='{exitBridge.name}' rest={restPosition:F3} expected={restPosition + Vector3.up * 2f:F3} doorRest={exitDoor.position:F3}.");
            }
            else if (phase == 1 && GetField<object>(core, "stage").ToString() == "Caught")
            {
                typeof(FirstPersonController).GetField("<IsGrounded>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(player, true);
                core.Operate(YSCoreStation.Control.Latch);
                player.SetGravityUp(Vector3.up);
                phase = 2;
                deadline = Time.realtimeSinceStartup + 12f;
                Debug.Log("YS_EXIT_BRIDGE_TEST latch released; normal gravity restored.");
            }
            else if (phase == 1 && Time.realtimeSinceStartup > deadline)
                throw new InvalidOperationException("Ballast never reached Caught; exit bridge activation chain did not start.");
            else if (phase == 2 && core.Completed)
            {
                phase = 3;
                deadline = Time.realtimeSinceStartup + 5f;
                Debug.Log($"YS_EXIT_BRIDGE_TEST reactor online left={core.LeftContact} right={core.RightContact} bridgeAtActivation={exitBridge.position:F3}.");
            }
            else if (phase == 2 && Time.realtimeSinceStartup > deadline)
                throw new InvalidOperationException($"Reactor did not activate; contacts left={core.LeftContact}, right={core.RightContact}.");
            else if (phase == 3 && Vector3.Distance(exitBridge.position, restPosition + Vector3.up * 2f) < 0.02f &&
                exitDoor.position.y - GetField<Vector3>(core, "doorStart").y >= 14.19f)
            {
                var boundaryCheck = typeof(YSBoundaryGuard).GetMethod("BehindLockedGate", BindingFlags.Instance | BindingFlags.NonPublic);
                bool blockedAtDoorApproach = (bool)boundaryCheck.Invoke(boundary, new object[] { core.ExitPlane - 0.1f });
                bool blockedBeyondDoor = (bool)boundaryCheck.Invoke(boundary, new object[] { core.ExitPlane + 0.1f });
                var bridgeCollider = exitBridge.GetComponent<Collider>();
                var doorDelta = exitDoor.position.y - GetField<Vector3>(core, "doorStart").y;
                if (!core.Completed || !core.LeftContact || !core.RightContact)
                    throw new InvalidOperationException("Core completion/contact state was lost during exit lift.");
                if (blockedAtDoorApproach)
                {
                    var gatesForBoundary = GetField<YSGate[]>(core, "gates");
                    var blockedGates = Array.FindAll(gatesForBoundary,
                        g => g != null && core.ExitPlane - 0.1f > g.Plane && !g.Open);
                    string detail = string.Join("; ", Array.ConvertAll(blockedGates,
                        g => $"{g.name}@{g.Plane:F2}"));
                    throw new InvalidOperationException($"Boundary Guard blocks the player on the core side of the exit threshold; blocking gates=[{detail}].");
                }
                if (doorDelta < 14.19f)
                    throw new InvalidOperationException($"Exit door did not reach its intended 14.2-unit opening; lift={doorDelta:F3}.");
                if (!bridgeCollider.enabled || bridgeCollider.isTrigger)
                    throw new InvalidOperationException("Powered exit bridge is not physically walkable.");

                var capsule = player.GetComponent<CapsuleCollider>();
                Bounds bridgeBounds = bridgeCollider.bounds;
                Vector3 standPosition = new Vector3(bridgeBounds.center.x,
                    bridgeBounds.max.y + capsule.height * 0.5f + 0.05f, bridgeBounds.center.z);
                Quaternion standRotation = player.transform.rotation;
                Vector3 capsuleCenter = standPosition + standRotation * capsule.center;
                Vector3 capsuleAxis = standRotation * Vector3.up;
                float half = capsule.height * 0.5f - capsule.radius;
                var overlaps = Physics.OverlapCapsule(capsuleCenter - capsuleAxis * half,
                    capsuleCenter + capsuleAxis * half, capsule.radius, player.GroundMask,
                    QueryTriggerInteraction.Ignore);
                string[] blockers = Array.ConvertAll(overlaps,
                    c => c != null && (c.transform == player.transform || c.transform.IsChildOf(player.transform)) ? null : c?.name);
                blockers = Array.FindAll(blockers, n => !string.IsNullOrEmpty(n));
                if (blockers.Length != 0)
                    throw new InvalidOperationException($"Player-sized capsule cannot stand on the raised exit bridge; blockers={string.Join(", ", blockers)}.");

                var gates = GetField<YSGate[]>(core, "gates");
                var blockingGates = Array.FindAll(gates,
                    g => g != null && core.ExitPlane + 0.1f > g.Plane && !g.Open);
                string downstreamBlocks = string.Join("; ", Array.ConvertAll(blockingGates,
                    g => $"{g.name}@{g.Plane:F2}"));
                Debug.Log($"YS_EXIT_BRIDGE_TEST PASS object='{exitBridge.name}' expected={(restPosition + Vector3.up * 2f):F3} actual={exitBridge.position:F3} doorLift={doorDelta:F3} approachBlocked={blockedAtDoorApproach} downstreamBlocked={blockedBeyondDoor} downstreamGates=[{downstreamBlocks}] standClear=true bridgeCollider={bridgeCollider.GetType().Name}/solid coreCompleted={core.Completed}.");
                Stop();
            }
            else if (phase == 3 && Time.realtimeSinceStartup > deadline)
                throw new InvalidOperationException($"Powered exit bridge did not reach target. object='{exitBridge.name}' expected={(restPosition + Vector3.up * 2f):F3} actual={exitBridge.position:F3}.");
        }
        catch (Exception exception)
        {
            Debug.LogError("YS_EXIT_BRIDGE_TEST FAIL: " + exception);
            Stop();
        }
    }

    private static T GetField<T>(object target, string name)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new MissingFieldException(target.GetType().FullName, name);
        return (T)field.GetValue(target);
    }

    private static void Stop()
    {
        SessionState.SetBool(SessionKey, false);
        EditorApplication.update -= Tick;
        EditorApplication.isPlaying = false;
    }

    private static class EditorSceneManagerCompat
    {
        public static string ActiveScenePath() => UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path;
    }
}
