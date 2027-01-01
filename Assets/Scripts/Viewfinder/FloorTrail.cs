using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class FloorTrail : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Auto-found if left empty.")]
    [SerializeField] private FirstPersonController playerController;

    [Header("Trail Appearance")]
    [SerializeField] private Material trailMaterial;
    [SerializeField] private Color trailColor = new Color(0.15f, 0.85f, 1f, 0.9f);
    [SerializeField, Range(0.05f, 1.5f)] private float trailWidth = 0.25f;
    [SerializeField, Range(0.01f, 0.2f)] private float floorOffset = 0.03f;

    [Header("Sampling")]
    [SerializeField, Range(0.1f, 2f)] private float minPointSpacing = 0.4f;
    [Tooltip("0 = unlimited points.")]
    [SerializeField] private int maxPoints = 0;
    [SerializeField] private bool onlyWhileGrounded = true;
    [SerializeField] private bool startActive = true;
    
    public bool IsVisible { get; private set; } = true;

    [Header("Optional Input")]
    [SerializeField] private bool enableToggleKey = false;
    [SerializeField, ShowIf(nameof(enableToggleKey))] private string toggleBinding = "<Keyboard>/t";
    [SerializeField] private bool enableClearKey = false;
    [SerializeField, ShowIf(nameof(enableClearKey))] private string clearBinding = "<Keyboard>/c";

    public bool IsDrawing { get; private set; }
    public int PointCount => points.Count;

    private LineRenderer line;
    private readonly List<Vector3> points = new List<Vector3>();
    private InputAction toggleAction;
    private InputAction clearAction;
    

    private void Awake()
    {
        SetupLineRenderer();

        if (enableToggleKey && !string.IsNullOrWhiteSpace(toggleBinding))
            toggleAction = new InputAction("ToggleTrail", InputActionType.Button, toggleBinding);

        if (enableClearKey && !string.IsNullOrWhiteSpace(clearBinding))
            clearAction = new InputAction("ClearTrail", InputActionType.Button, clearBinding);

        IsDrawing = startActive;
    }

    private void Start()
    {
        ResolvePlayer();
        TryAddPoint(force: true);
    }

    private void OnEnable()
    {
        toggleAction?.Enable();
        clearAction?.Enable();
    }

    private void OnDisable()
    {
        toggleAction?.Disable();
        clearAction?.Disable();
    }

    private void OnDestroy()
    {
        toggleAction?.Dispose();
        clearAction?.Dispose();
    }

    private void Update()
    {
        if (toggleAction != null && toggleAction.WasPressedThisFrame())
            SetDrawing(!IsDrawing);

        if (clearAction != null && clearAction.WasPressedThisFrame())
            ClearTrail();

        if (!IsDrawing) return;

        if (playerController == null)
        {
            ResolvePlayer();
            if (playerController == null) return;
        }

        if (onlyWhileGrounded && !playerController.IsGrounded) return;

        TryAddPoint(force: false);
    }

    public void SetDrawing(bool active)
    {
        IsDrawing = active;
    }

    public void ClearTrail()
    {
        points.Clear();
        line.positionCount = 0;
    }

    private void ResolvePlayer()
    {
        if (playerController != null) return;

        if (GameManager.Instance != null)
            playerController = GameManager.Instance.GetFirstPersonController();

        if (playerController == null)
            playerController = FindFirstObjectByType<FirstPersonController>();
    }
    
    public void SetVisibility(bool visible)
    {
        IsVisible = visible;
        line.enabled = visible;
    }

    private void TryAddPoint(bool force)
    {
        if (playerController == null) return;

        Vector3 samplePos = GetFloorPoint();
        if (!force && points.Count > 0)
        {
            float distSqr = (samplePos - points[points.Count - 1]).sqrMagnitude;
            if (distSqr < minPointSpacing * minPointSpacing) return;
        }

        if (maxPoints > 0 && points.Count >= maxPoints)
            points.RemoveAt(0);

        points.Add(samplePos);
        line.positionCount = points.Count;
        line.SetPositions(points.ToArray());
    }

    private Vector3 GetFloorPoint()
    {
        Vector3 up = playerController.Up;
        Vector3 origin = playerController.FeetPosition + up * 0.25f;

        if (Physics.Raycast(origin, -up, out RaycastHit hit, 1.0f, playerController.GroundMask, QueryTriggerInteraction.Ignore))
            return hit.point + hit.normal * floorOffset;

        return playerController.FeetPosition + up * floorOffset;
    }


    private void SetupLineRenderer()
    {
        GameObject trailObj = new GameObject("FloorTrailLine");
        trailObj.transform.SetParent(transform, false);
        trailObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // Lies flat on the XZ floor plane

        line = trailObj.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.alignment = LineAlignment.TransformZ;
        line.textureMode = LineTextureMode.Tile;
        line.numCornerVertices = 4;
        line.numCapVertices = 4;
        line.startWidth = trailWidth;
        line.endWidth = trailWidth;
        line.startColor = trailColor;
        line.endColor = trailColor;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = 0;
        if (trailMaterial != null)
        {
            line.material = trailMaterial;
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader) { color = trailColor };
            line.material = mat;
        }
    }
}

