
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(GeneratorQTE))]
[RequireComponent(typeof(ReactionQTE))]
public class GeneratorInteractable : MonoBehaviour, IInteractable
{
    [Header("Repair Settings")]
    [SerializeField] private float repairDuration = 5f;

    [Header("UI")]
    [SerializeField] private Image progressFill;

    [Header("State")]
    [SerializeField] private bool isFixed;

    [Header("QTE Settings")]
    [SerializeField] private int minChecks = 3;
    [SerializeField] private int maxChecks = 4;

    private float repairProgress;
    private Interactor currentInteractor;
    private bool isRepairing;

    private GeneratorQTE qteManager;
    private ReactionQTE reactionQTE;

    private int totalChecks;
    private int completedChecks;
    private float checkpointProgress;
    private bool isQTEActive;

    public string InteractionPrompt =>
        isFixed ? "Generator Fixed" :
        isRepairing ? "Cancel Repair" : "Repair Generator";

    private void Start()
    {
        totalChecks = Mathf.Clamp(
            Random.Range(minChecks, maxChecks + 1), 1, 6);

        completedChecks = 0;
        checkpointProgress = 0f;
        isQTEActive = false;

        qteManager = GetComponent<GeneratorQTE>();
        qteManager.GenerateChallenges(totalChecks);

        reactionQTE = GetComponent<ReactionQTE>();
        reactionQTE.OnCompleted += HandleQTEResult;

        SetProgressVisibility(false);

        Debug.Log($"{gameObject.name}: {totalChecks} QTEs assigned");
    }

    public bool CanInteract(Interactor interactor)
    {
        return !isFixed &&
            (!isRepairing || currentInteractor == interactor);
    }

    public void Interact(Interactor interactor)
    {
        if (isFixed) return;

        if (isRepairing)
        {
            if (currentInteractor == interactor)
                CancelRepair();

            return;
        }

        currentInteractor = interactor;
        isRepairing = true;

        SetProgressVisibility(true);
    }

    private void Update()
    {
        if (!isRepairing) return;

        if (currentInteractor == null ||
            currentInteractor.CurrentTarget != this ||
            currentInteractor.PlayerController == null)
        {
            CancelRepair();
            return;
        }

        if (isQTEActive) return;

        float nextCheckpoint =
            (float)(completedChecks + 1) / totalChecks;

        repairProgress += Time.deltaTime / repairDuration;
        repairProgress = Mathf.Min(repairProgress, nextCheckpoint);

        UpdateProgressUI();

        if (repairProgress >= nextCheckpoint)
        {
            isQTEActive = true;

            GeneratorQTE.Challenge challenge =
                qteManager.GetChallenge(completedChecks);

            Debug.Log(
                $"QTE {completedChecks + 1}/{totalChecks}: " +
                $"Reaction | {challenge.difficulty}");

            reactionQTE.Begin(challenge.difficulty);
        }
    }

    private void LateUpdate()
    {
        if (!isRepairing || progressFill == null) return;

        Camera playerCamera = Camera.main;

        if (playerCamera != null)
        {
            Canvas canvas = progressFill.GetComponentInParent<Canvas>();

            if (canvas != null)
                canvas.transform.rotation = playerCamera.transform.rotation;
        }
    }

    private void UpdateProgressUI()
    {
        if (progressFill != null)
            progressFill.fillAmount = repairProgress;
    }

    private void SetProgressVisibility(bool visible)
    {
        if (progressFill != null)
            progressFill.transform.parent.gameObject.SetActive(visible);
    }

    public void OnFocusExit(Interactor interactor)
    {
        if (isRepairing && currentInteractor == interactor)
            CancelRepair();
    }

    private void HandleQTEResult(bool success)
    {
        if (!isQTEActive) return;

        if (success)
        {
            CompleteQTE();
        }
        else
        {
            Debug.Log("QTE failed! Entity alert placeholder.");
            CancelRepair();
        }
    }

    private void CompleteQTE()
    {
        if (!isQTEActive) return;

        completedChecks++;
        checkpointProgress = (float)completedChecks / totalChecks;
        repairProgress = checkpointProgress;
        isQTEActive = false;

        UpdateProgressUI();

        Debug.Log($"Checkpoint {completedChecks}/{totalChecks} secured!");

        if (completedChecks >= totalChecks)
        {
            isFixed = true;
            isRepairing = false;
            currentInteractor = null;

            SetProgressVisibility(false);

            Debug.Log("Generator repaired!");
        }
    }

    private void CancelRepair()
    {
        isRepairing = false;
        repairProgress = checkpointProgress;
        isQTEActive = false;
        currentInteractor = null;

        reactionQTE?.Cancel();

        UpdateProgressUI();
        SetProgressVisibility(false);
    }

    private void OnDisable()
    {
        CancelRepair();
    }

    private void OnDestroy()
    {
        if (reactionQTE != null)
            reactionQTE.OnCompleted -= HandleQTEResult;
    }
}
