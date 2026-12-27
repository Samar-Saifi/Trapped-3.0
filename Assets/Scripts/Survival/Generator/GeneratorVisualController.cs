using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(GeneratorInteractable))]
public sealed class GeneratorVisualController : MonoBehaviour
{
    [SerializeField] private MeshRenderer body;
    [SerializeField] private MeshRenderer indicator;
    [SerializeField] private Color broken = new(.86f, .24f, .12f);
    [SerializeField] private Color repairing = new(1f, .68f, .13f);
    [SerializeField] private Color recovery = new(1f, .06f, .04f);
    [SerializeField] private Color operational = new(.18f, .94f, .48f);

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private GeneratorInteractable generator;
    private MaterialPropertyBlock properties;
    private GeneratorState last;
    private bool initialized;

    private void OnEnable()
    {
        generator = GetComponent<GeneratorInteractable>();
        properties ??= new MaterialPropertyBlock();
        if (body != null)
        {
            // The imported body and glass have no texture maps. Tint only this instance.
            Tint(body, new Color(.29f, .37f, .42f), 0);
            Tint(body, new Color(.12f, .18f, .21f), 1);
        }
        initialized = false;
        Refresh();
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        var state = generator.State;
        if (initialized && state == last) return;
        initialized = true;
        last = state;
        if (indicator == null) return;
        Color color = state switch
        {
            GeneratorState.Repairing => repairing,
            GeneratorState.Recovery => recovery,
            GeneratorState.Operational => operational,
            _ => broken
        };
        Tint(indicator, color, 0);
    }

    private void Tint(MeshRenderer target, Color color, int slot)
    {
        target.GetPropertyBlock(properties, slot);
        properties.SetColor(BaseColor, color);
        target.SetPropertyBlock(properties, slot);
    }
}
