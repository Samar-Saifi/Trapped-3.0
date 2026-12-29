using UnityEngine;

public sealed class CalibrationGate : MonoBehaviour
{
    private Vector3 closed;
    private Vector3 open;
    private Vector3 openOffset = Vector3.up * 4.8f;
    private bool opening;
    private float elapsed;
    private Renderer[] conduits;
    private const float Duration = 1.25f;

    private void Awake() { closed = transform.position; open = closed + openOffset; }
    public void SetConduits(Renderer[] targets) { conduits = targets; }
    public void SetOpenOffset(Vector3 offset) { openOffset = offset; closed = transform.position; open = closed + openOffset; }
    public void Open()
    {
        if (opening) return;
        opening = true;
        if (conduits == null) return;
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (Renderer conduit in conduits) if (conduit != null) { conduit.GetPropertyBlock(block); block.SetColor("_BaseColor", new Color(.08f,.85f,1f)); block.SetColor("_Color", new Color(.08f,.85f,1f)); block.SetColor("_EmissionColor", new Color(.1f,1f,1.2f)*2f); conduit.SetPropertyBlock(block); }
    }
    private void Update()
    {
        if (!opening) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Duration); t = t * t * (3f - 2f * t);
        transform.position = Vector3.Lerp(closed, open, t);
        if (elapsed >= Duration) { Collider collider = GetComponent<Collider>(); if (collider != null) collider.enabled = false; enabled = false; }
    }
}
