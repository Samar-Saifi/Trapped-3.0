using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class Interactor : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Auto-found in parents if left empty.")]
    [SerializeField] private PlayerInputHandler inputHandler;
    [Tooltip("Auto-found in parents if left empty.")]
    [SerializeField] private FirstPersonController playerController;
    [Tooltip("Origin and forward direction for raycasting. Defaults to this camera transform.")]
    [SerializeField] private Transform rayOrigin;

    [Header("Detection")]
    [SerializeField, Range(0.5f, 15f)] private float interactDistance = 3f;
    [SerializeField, Range(0f, 0.5f)] private float castRadius = 0f;
    [SerializeField] private LayerMask interactableMask = ~0;
    [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Collide;
    
    [Header("Debug")]
    [SerializeField] private bool drawGizmos = true;

    public IInteractable CurrentTarget { get; private set; }
    public RaycastHit CurrentHit { get; private set; }
    public FirstPersonController PlayerController => playerController;

    public event Action<IInteractable> TargetChanged;
    public event Action<IInteractable> Interacted;

    private bool hasHit;

    private void Awake()
    {
        if (!rayOrigin) rayOrigin = transform;
        if (!inputHandler) inputHandler = GetComponentInParent<PlayerInputHandler>();
        if (!playerController) playerController = GetComponentInParent<FirstPersonController>();

        if (playerController != null)
            interactableMask &= ~(1 << playerController.gameObject.layer);
    }

    private void LateUpdate()
    {
        if (IsInteractionBlocked())
        {
            ClearCurrentTarget();
            return;
        }

        UpdateFocusTarget();

        if (WasInteractPressedThisFrame())
            TryInteract();
    }

    public bool TryInteract()
    {
        if (CurrentTarget == null || !CurrentTarget.CanInteract(this))
            return false;

        IInteractable target = CurrentTarget;
        target.Interact(this);
        Interacted?.Invoke(target);
        return true;
    }

    private void UpdateFocusTarget()
    {
        Vector3 origin = rayOrigin.position;
        Vector3 direction = rayOrigin.forward;

        hasHit = castRadius > 0f
            ? Physics.SphereCast(origin, castRadius, direction, out RaycastHit hit, interactDistance, interactableMask, triggerInteraction)
            : Physics.Raycast(origin, direction, out hit, interactDistance, interactableMask, triggerInteraction);

        IInteractable nextTarget = null;
        if (hasHit)
        {
            CurrentHit = hit;
            nextTarget = hit.collider.GetComponentInParent<IInteractable>();
        }
        else
        {
            CurrentHit = default;
        }

        if (!ReferenceEquals(nextTarget, CurrentTarget))
        {
            CurrentTarget?.OnFocusExit(this);
            CurrentTarget = nextTarget;
            CurrentTarget?.OnFocusEnter(this);
            TargetChanged?.Invoke(CurrentTarget);
        }
    }

    private void ClearCurrentTarget()
    {
        hasHit = false;
        CurrentHit = default;

        if (CurrentTarget != null)
        {
            CurrentTarget.OnFocusExit(this);
            CurrentTarget = null;
            TargetChanged?.Invoke(null);
        }
    }

    private bool WasInteractPressedThisFrame()
    { 
        return inputHandler.InteractPressed;
    }

    private bool IsInteractionBlocked()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsPaused)
            return true;

        if (inputHandler != null && !inputHandler.LookEnabled)
            return true;

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;

        Transform originTransform = rayOrigin != null ? rayOrigin : transform;
        Vector3 origin = originTransform.position;
        Vector3 direction = originTransform.forward;

        bool hitValid = Application.isPlaying && hasHit;
        Gizmos.color = hitValid
            ? (CurrentTarget != null ? Color.green : Color.yellow)
            : Color.cyan;

        float length = hitValid ? CurrentHit.distance : interactDistance;
        Gizmos.DrawLine(origin, origin + direction * length);

        if (castRadius > 0f)
            Gizmos.DrawWireSphere(origin + direction * length, castRadius);
    }
}
