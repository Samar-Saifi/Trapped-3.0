
using UnityEngine;

public class GeneratorInteractable : MonoBehaviour, IInteractable
{
    [Header("Repair Settings")]
    [SerializeField] private float repairDuration = 30f;

    [Header("State")]
    [SerializeField] private bool isFixed;

    private float repairProgress;
    private Interactor currentInteractor;
    private bool isRepairing;

    public string InteractionPrompt =>
        isFixed ? "Generator Fixed" : "Hold E to Repair Generator";

    public bool CanInteract(Interactor interactor)
    {
        return !isFixed;
    }

    public void Interact(Interactor interactor)
    {
        if (isFixed) return;

        currentInteractor = interactor;
        isRepairing = true;
    }

    private void Update()
    {
        if (!isRepairing) return;

        if (currentInteractor == null ||
            currentInteractor.CurrentTarget != this ||
            !currentInteractor.PlayerController)
        {
            CancelRepair();
            return;
        }

        // Stop if E is released.
        // Hold input is checked in the next implementation step.
    }

    public void OnFocusExit(Interactor interactor)
    {
        if (isRepairing)
            CancelRepair();
    }

    private void CancelRepair()
    {
        isRepairing = false;
        repairProgress = 0f;
        currentInteractor = null;
    }
}
