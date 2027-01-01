using System;
using UnityEngine;

/// <summary>Recovery-scene progression for the gravity-driven reactor and the existing ceiling switch.</summary>
public sealed class GravityCalibrationSequence : MonoBehaviour
{
    public enum Stage { Reactor, FinalSwitch, ExitOpen, Complete }
    public event Action LevelCompleted;

    [SerializeField] private bool buildCourse = true;
    [SerializeField] private Material labMetal;
    [SerializeField] private Material labScreen;
    [SerializeField] private Material energyCyan;
    [SerializeField] private AudioClip activationClip;

    private FirstPersonController player;
    private GravityDeviceController device;
    private Interactor interactor;
    private GravityReactorPuzzle reactor;
    private Stage stage;
    private float nextSwitchCheck;

    public Stage CurrentStage => stage;
    public FirstPersonController Player => player;
    public bool DeviceUnlocked => device != null && device.IsUnlocked;
    public bool IsComplete => stage == Stage.Complete;
    public bool CanCompleteLevel => stage == Stage.ExitOpen;
    public string CurrentInteractionPrompt
    {
        get
        {
            if(interactor==null || interactor.CurrentTarget==null || !interactor.CurrentTarget.CanInteract(interactor)) return "";
            return "[E]  " + interactor.CurrentTarget.InteractionPrompt;
        }
    }

    public string Objective => !DeviceUnlocked
        ? "RECOVER THE DEVICE  •  Find the gravity unit"
        : stage switch
        {
            Stage.Reactor => "RESTART THE REACTOR  •  Move the ballast, seat the bridge",
            Stage.FinalSwitch => "EXIT  •  Reach the ceiling pressure switch",
            Stage.ExitOpen => "EXIT  •  Cross the open doorway",
            _ => "LEVEL COMPLETE  •  Exit route unlocked"
        };

    public string Hint => !DeviceUnlocked
        ? "Locate the marked Gravity Device pickup to power its controls."
        : stage switch
        {
            Stage.Reactor => reactor != null ? reactor.CurrentHint : "Inspect the stalled reactor machinery.",
            Stage.FinalSwitch => "Use F to reach the ceiling pressure switch beyond the reactor gate.",
            Stage.ExitOpen => player != null && player.IsGravityInverted
                ? "The switch opened the door. Press F to return to the floor, then cross the doorway."
                : "The door is open. Walk forward through the exit.",
            _ => ""
        };

    private void Start()
    {
        player = FindAnyObjectByType<FirstPersonController>();
        if (player == null) { Debug.LogError("Gravity Reactor needs a FirstPersonController.", this); return; }
        device = player.GetComponent<GravityDeviceController>();
        InstallInteractor();
        player.GravityChanged += OnGravityChanged;
        GravityDevicePickup.DeviceAcquired += OnDeviceAcquired;
        stage = Stage.Reactor;
        if (buildCourse) BuildCourse();
        if (reactor != null) reactor.SyncGravity(player.Up);
        GetComponent<GravityCalibrationHUD>()?.SetGravityState(player.Up);
        UpdateHud();
    }

    private void OnDestroy()
    {
        if (player != null) player.GravityChanged -= OnGravityChanged;
        GravityDevicePickup.DeviceAcquired -= OnDeviceAcquired;
    }

    private void Update()
    {
        if (player == null || stage != Stage.FinalSwitch || Time.unscaledTime < nextSwitchCheck) return;
        nextSwitchCheck = Time.unscaledTime + .2f;
        CeilingSwitchPuzzle puzzle = FindAnyObjectByType<CeilingSwitchPuzzle>();
        if (puzzle != null && puzzle.State == CeilingSwitchPuzzle.PuzzleState.PuzzleCompleted)
        {
            stage = Stage.ExitOpen;
            UpdateHud();
            GetComponent<GravityCalibrationHUD>()?.ShowNotification("EXIT ROUTE OPEN  •  KEEP MOVING FORWARD", 3f);
        }
    }

    private void InstallInteractor()
    {
        interactor = player.GetComponent<Interactor>();
        if (interactor == null) interactor = player.gameObject.AddComponent<Interactor>();
        Camera playerCamera = player.GetComponentInChildren<Camera>(true);
        interactor.ConfigureDetection(playerCamera != null ? playerCamera.transform : null, 3.5f);
        // The recovery HUD is the single prompt renderer; Interactor remains the focus/input owner.
        interactor.SetPromptRenderingEnabled(false);
    }

    private void OnGravityChanged(Vector3 gravityUp)
    {
        if (reactor != null) reactor.OnGravityChanged(gravityUp);
        GetComponent<GravityCalibrationHUD>()?.SetGravityState(gravityUp);
        if (activationClip != null && player != null) AudioSource.PlayClipAtPoint(activationClip, player.transform.position, .18f);
        UpdateHud();
    }

    private void OnDeviceAcquired(GravityDeviceController acquiredDevice)
    {
        if(acquiredDevice!=device) return;
        UpdateHud();
    }

    public void ReactorPowered()
    {
        if (stage != Stage.Reactor) return;
        stage = Stage.FinalSwitch;
        UpdateHud();
        GetComponent<GravityCalibrationHUD>()?.ShowNotification("REACTOR ONLINE  •  TRANSFER BRIDGE SEATED", 3f);
    }

    public void ObservatoryFeedbackChanged() => UpdateHud();

    private void UpdateHud()
    {
        GetComponent<GravityCalibrationHUD>()?.SetObjective(Objective, Hint);
    }

    private void BuildCourse()
    {
        CalibrationGate gate = MakeGate("Reactor Exit Gate", new Vector3(0f, 3f, 54.1f), new Vector3(13.5f, 6f, .25f));
        GameObject root = new GameObject("Gravity-Driven Reactor Mechanism");
        root.transform.SetParent(transform, false);
        reactor = root.AddComponent<GravityReactorPuzzle>();
        reactor.Initialize(this, device, gate, labMetal, labScreen, energyCyan, activationClip);

        GameObject exitTrigger = new GameObject("Level completion trigger");
        exitTrigger.transform.position = new Vector3(0f,1.25f,64f);
        BoxCollider exitCollider = exitTrigger.AddComponent<BoxCollider>();
        exitCollider.isTrigger = true;
        exitCollider.size = new Vector3(3.8f,2.5f,7.5f);
        exitTrigger.AddComponent<LevelExitCompletionTrigger>().Initialize(this);
    }

    public void CompleteLevelAtExit()
    {
        if(stage!=Stage.ExitOpen) return;
        stage=Stage.Complete;
        GameManager manager=GameManager.Instance;
        if(manager!=null) manager.CompleteLevel();
        else Debug.LogWarning("No GameManager is present in the recovery scene; reporting completion through the scene-local event.",this);
        LevelCompleted?.Invoke();
        GetComponent<GravityCalibrationHUD>()?.ShowNotification("LEVEL COMPLETE", 4f);
    }

    private CalibrationGate MakeGate(string title, Vector3 position, Vector3 size)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = title;
        go.transform.SetParent(transform, false);
        go.transform.position = position;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = labMetal;
        CalibrationGate gate = go.AddComponent<CalibrationGate>();
        gate.SetOpenOffset(Vector3.down * 6.2f);
        Renderer[] conduits = new Renderer[2];
        for (int side = 0; side < 2; side++)
        {
            GameObject conduit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            conduit.name = "Gate energy conduit";
            conduit.transform.SetParent(go.transform, false);
            conduit.transform.localScale = new Vector3(.07f, size.y * .72f, .08f);
            conduit.transform.localPosition = new Vector3(side == 0 ? -size.x * .43f : size.x * .43f, 0f, -size.z * .55f);
            Destroy(conduit.GetComponent<Collider>());
            conduit.GetComponent<Renderer>().sharedMaterial = energyCyan;
            conduits[side] = conduit.GetComponent<Renderer>();
        }
        gate.SetConduits(conduits);
        return gate;
    }
}
