using System;
using UnityEngine;

public enum GeneratorState { Broken, Repairing, Recovery, Operational }

[DisallowMultipleComponent]
[RequireComponent(typeof(GeneratorQTE), typeof(GeneratorUIController))]
public class GeneratorInteractable : MonoBehaviour, IInteractable
{
    [SerializeField, Min(0.1f)] private float repairDuration = 30f;
    [SerializeField, Min(0.1f)] private float recoveryDelay = 1f;
    [SerializeField, Range(3, 4)] private int minChecks = 3;
    [SerializeField, Range(3, 4)] private int maxChecks = 3;
    [SerializeField, Min(0)] private float failureNoiseRadius = 8f;
    [SerializeField, Min(0)] private float activationNoiseRadius = 14f;
    private bool isFixed;

#if UNITY_EDITOR
    [SerializeField] private bool startRepaired;
    private void Start()
    {
        if (startRepaired) CompleteImmediately();
    }

    [ContextMenu("Complete repair immediately (Play Mode)")]
    public void CompleteImmediately()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || isFixed) return;
        Prepare();
        repair.CompleteImmediately();
        CompleteRepair();
    }
#endif

    private Interactor currentInteractor;
    private GeneratorQTE qte;
    private GeneratorUIController ui;
    private GeneratorRepair repair;
    private bool isRepairing;
    private static GeneratorInteractable owner;
    private PlayerInputHandler lookInput;
    private bool previousLook;
    private int startedFrame;
    private int endedFrame = -1;

    public bool IsOperational => isFixed;
    public int CompletedChecks => repair?.Completed ?? 0;
    public int CheckCount => repair?.Count ?? 0;
    public GeneratorState State => isFixed ? GeneratorState.Operational :
        !isRepairing ? GeneratorState.Broken :
        repair.Recovery > 0 ? GeneratorState.Recovery : GeneratorState.Repairing;
    public event Action<GeneratorInteractable> RepairCompleted;

    internal void Prepare()
    {
        if (repair != null || isFixed || !isActiveAndEnabled) return;
        int minimum = Mathf.Clamp(minChecks, 3, 4);
        int maximum = Mathf.Clamp(maxChecks, minimum, 4);
        int count = UnityEngine.Random.Range(minimum, maximum + 1);
        repair = new GeneratorRepair(LevelChallenges.Assign(gameObject.scene, count), repairDuration, recoveryDelay);
    }

#if UNITY_EDITOR
    [ContextMenu("Log generator diagnostics")]
    internal void LogDiagnostics()
    {
        Debug.Log($"{name}: {GetComponent<GeneratorQTE>().Difficulty}, {CompletedChecks}/{CheckCount} secured, " +
            $"{State}, assignments: {repair?.AssignmentSummary ?? "unassigned"}", this);
    }
#endif

    public string InteractionPrompt =>
        isFixed ? "Generator Fixed" : isRepairing ? "Cancel Repair" : "Repair Generator";

    public bool CanInteract(Interactor interactor) =>
        isActiveAndEnabled && !isFixed && endedFrame != Time.frameCount && (owner == null || owner == this) &&
        (!isRepairing || currentInteractor == interactor);

    public void Interact(Interactor interactor)
    {
        if (!CanInteract(interactor)) return;
        if (isRepairing)
        {
            CancelRepair();
            return;
        }

        qte = GetComponent<GeneratorQTE>();
        ui = GetComponent<GeneratorUIController>();
        if (!qte.isActiveAndEnabled || !qte.InputAvailable || !ui.isActiveAndEnabled) return;
        var controller = interactor.PlayerController;
        if (controller == null || controller.InputHandler == null) return;
        lookInput = controller.InputHandler;
        if (!lookInput.isActiveAndEnabled || !lookInput.LookEnabled) return;
        Prepare();
        currentInteractor = interactor;
        owner = this;
        previousLook = lookInput.SetLookEnabled(false);
        startedFrame = Time.frameCount;
        isRepairing = true;
        qte.OnCompleted += HandleResult;
        ui.Begin();
        Present();
    }

    private void LateUpdate()
    {
        if (!isRepairing) return;
        if (ShouldCancelRepair())
        {
            CancelRepair();
            return;
        }

        float delta = Time.deltaTime;
        if (qte.Active != null) qte.Tick(delta, ui.PuzzleSurface);
        else if (repair.Advance(delta)) qte.Begin(repair.Current);

        if (isRepairing) Present();
    }

    private void Present() =>
        ui.Present(repair.Progress, repair.Completed, repair.Count, repair.Recovery, qte.Active);

    private bool ShouldCancelRepair()
    {
        if (currentInteractor == null || !currentInteractor.isActiveAndEnabled ||
            !ReferenceEquals(currentInteractor.CurrentTarget, this) ||
            !qte.isActiveAndEnabled || !qte.InputAvailable || !ui.isActiveAndEnabled)
            return true;

        FirstPersonController controller = currentInteractor.PlayerController;
        if (controller == null) return true;
        PlayerInputHandler input = controller.InputHandler;
        return input == null || input != lookInput || !input.isActiveAndEnabled ||
            !input.LookEnabled || input.Move.sqrMagnitude > 0f || input.JumpPressed ||
            (Time.frameCount != startedFrame && input.InteractPressed);
    }

    public void OnFocusExit(Interactor interactor)
    {
        if (isRepairing && currentInteractor == interactor) CancelRepair();
    }

    private void HandleResult(ChallengeResult result)
    {
        if (!isRepairing || !repair.Resolve(result)) return;
        if (result == ChallengeResult.Failure)
        {
            ui.Feedback("CHECK FAILED", false);
            SurvivalNoise.Emit(gameObject, NoiseCategory.ElectricalFailure, failureNoiseRadius);
            return;
        }

        if (repair.IsComplete)
        {
            CompleteRepair();
        }
        else
        {
            ui.Feedback("CHECKPOINT SECURED", true);
        }
    }

    private void CompleteRepair()
    {
        if (isFixed || !repair.IsComplete) return;
        isFixed = true;
        EndRepair("GENERATOR REPAIRED");
        SurvivalNoise.Emit(gameObject, NoiseCategory.GeneratorActivation, activationNoiseRadius);
        RepairCompleted?.Invoke(this);
    }

    private void CancelRepair()
    {
        if (!isRepairing) return;
        repair.Cancel();
        EndRepair("REPAIR CANCELLED");
    }

    private void EndRepair(string message)
    {
        endedFrame = Time.frameCount;
        isRepairing = false;
        if (lookInput != null) lookInput.SetLookEnabled(previousLook);
        lookInput = null;
        if (owner == this) owner = null;
        currentInteractor = null;
        if (qte != null)
        {
            qte.OnCompleted -= HandleResult;
            qte.Cancel();
        }
        if (ui != null) ui.Finish(message, isFixed);
    }

    private void OnDisable()
    {
        CancelRepair();
        if (ui != null) ui.Hide();
    }
}
