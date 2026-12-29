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
    
    [Header("Prompt")]
    [SerializeField] private bool showPrompt = true;
    [SerializeField, ShowIf(nameof(showPrompt))] private string promptPrefix = "[E] ";
    [SerializeField, ShowIfRange(12, 48, nameof(showPrompt))] private int promptFontSize = 20;
    [SerializeField, ShowIfRange(-200f, 200f, nameof(showPrompt))] private float promptVerticalOffset = 40f;
    [SerializeField, ShowIf(nameof(showPrompt))] private Color promptColor = Color.white;

    [Header("Debug")]
    [SerializeField] private bool drawGizmos = true;

    public IInteractable CurrentTarget { get; private set; }
    public RaycastHit CurrentHit { get; private set; }
    public FirstPersonController PlayerController => playerController;
    public bool RendersPrompt => showPrompt;

    public event Action<IInteractable> TargetChanged;
    public event Action<IInteractable> Interacted;

    /// <summary>Lets a scene HUD own prompt rendering while this component keeps focus and interaction input.</summary>
    public void SetPromptRenderingEnabled(bool enabled) => showPrompt = enabled;

    /// <summary>Configures the focus ray for a camera while preserving this component as the interaction owner.</summary>
    public void ConfigureDetection(Transform origin, float distance)
    {
        if (origin != null) rayOrigin = origin;
        interactDistance = Mathf.Max(.5f, distance);
    }

    private bool hasHit;
    private GUIStyle promptStyle;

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

    private void OnGUI()
    {
        if (!showPrompt || IsInteractionBlocked()) return;
        if (CurrentTarget == null || !CurrentTarget.CanInteract(this)) return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
        }

        promptStyle.fontSize = promptFontSize;
        promptStyle.normal.textColor = promptColor;

        string text = $"{promptPrefix}{CurrentTarget.InteractionPrompt}";
        var rect = new Rect(
            Screen.width * 0.5f - 250f,
            Screen.height * 0.5f + promptVerticalOffset - 20f,
            500f,
            40f);

        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        promptStyle.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, promptStyle);

        GUI.color = Color.white;
        promptStyle.normal.textColor = promptColor;
        GUI.Label(rect, text, promptStyle);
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
