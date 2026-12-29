using UnityEngine;

/// <summary>Room 05 ceiling switch progression and exit door animation.</summary>
public sealed class CeilingSwitchPuzzle : MonoBehaviour
{
    public enum PuzzleState
    {
        InactiveLocked = 0,
        SwitchActivated = 1,
        ExitDoorOpening = 2,
        PuzzleCompleted = 3
    }

    [SerializeField] private Transform doorPanel;
    [SerializeField] private Renderer switchVisual;
    [SerializeField, Min(0.1f)] private float openDistance = 5.6f;
    [SerializeField, Min(0.1f)] private float openDuration = 1.8f;
    [SerializeField] private Color inactiveColor = new Color(1f, 0.4f, 0.18f);
    [SerializeField] private Color activeColor = new Color(0.14f, 0.9f, 1f);

    private Vector3 closedDoorPosition;
    private Vector3 openDoorPosition;
    private float openingElapsed;
    private MaterialPropertyBlock propertyBlock;

    public PuzzleState State { get; private set; } = PuzzleState.InactiveLocked;

    private void Awake()
    {
        if (doorPanel != null)
        {
            closedDoorPosition = doorPanel.localPosition;
            openDoorPosition = closedDoorPosition + Vector3.up * openDistance;
        }
        else
        {
            Debug.LogError("Ceiling Switch Puzzle needs a door panel reference.", this);
        }

        SetSwitchColor(inactiveColor);
    }

    private void OnTriggerEnter(Collider other) => TryActivate(other);

    // Stay is intentional: the player may invert gravity while already inside this trigger.
    private void OnTriggerStay(Collider other) => TryActivate(other);

    private void TryActivate(Collider other)
    {
        if (State != PuzzleState.InactiveLocked)
            return;

        FirstPersonController player = other.GetComponentInParent<FirstPersonController>();
        if (player == null || !player.IsGravityInverted)
            return;

        State = PuzzleState.SwitchActivated;
        SetSwitchColor(activeColor);
        openingElapsed = 0f;
    }

    private void Update()
    {
        if (State == PuzzleState.SwitchActivated)
        {
            State = PuzzleState.ExitDoorOpening;
            return;
        }

        if (State != PuzzleState.ExitDoorOpening || doorPanel == null)
            return;

        openingElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(openingElapsed / openDuration);
        float eased = t * t * (3f - 2f * t);
        doorPanel.localPosition = Vector3.Lerp(closedDoorPosition, openDoorPosition, eased);

        if (t >= 1f)
            State = PuzzleState.PuzzleCompleted;
    }

    private void SetSwitchColor(Color color)
    {
        if (switchVisual == null)
            return;

        propertyBlock ??= new MaterialPropertyBlock();
        switchVisual.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor("_BaseColor", color);
        propertyBlock.SetColor("_Color", color);
        propertyBlock.SetColor("_EmissionColor", color * 2f);
        switchVisual.SetPropertyBlock(propertyBlock);
    }
}

