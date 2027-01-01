using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GeneratorUIController : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField, Range(.85f, 1.2f)] private float uiScale = 1f;
    private Canvas canvas;
    private CanvasScaler scaler;
    private float started;
    private static GeneratorUIController visible;
    private GeneratorGraphics graphics;
    private GameObject overlay;
    private CanvasGroup opacity;
    private float feedbackUntil;
    private bool finishing;
    public RectTransform PuzzleSurface => graphics != null ? graphics.rectTransform : null;

    public void Begin()
    {
        if (visible != null) visible.Hide();
        visible = this;
        if (overlay == null)
        {
            overlay = new GameObject("Generator HUD", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(CanvasGroup));
            overlay.transform.SetParent(transform, false);
            canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            opacity = overlay.GetComponent<CanvasGroup>();
            opacity.blocksRaycasts = false;
            graphics = new GameObject("Tracks and indicators", typeof(RectTransform), typeof(CanvasRenderer))
                .AddComponent<GeneratorGraphics>();
            graphics.transform.SetParent(overlay.transform, false);
            graphics.Initialize(font);
        }
        overlay.SetActive(true);
        RefreshScale();
        started = Time.unscaledTime;
        opacity.alpha = 0;
        finishing = false;
        feedbackUntil = 0;
        graphics.Message = null;
    }

    public void Present(float progress, int completed, int count, float recovery, GeneratorChallenge challenge)
    {
        if (visible != this) return;
        if (Time.unscaledTime >= feedbackUntil) graphics.Message = null;
        graphics.Draw(progress, completed, count, recovery, challenge);
    }

    public void Feedback(string message, bool success)
    {
        graphics.Message = message;
        graphics.Success = success;
        feedbackUntil = Time.unscaledTime + (success ? 0.65f : 0.45f);
    }

    public void Finish(string message, bool success)
    {
        if (visible != this) return;
        Feedback(message, success);
        feedbackUntil = Time.unscaledTime + (success ? 1f : 0.45f);
        finishing = true;
        graphics.Draw(0, 0, 0, 0, null);
    }

    private void RefreshScale()
    {
        // Keep the center prompt clear and cap the width on narrow viewports.
        Rect viewport = canvas.pixelRect;
        float height = viewport.height;
        if (height <= 0 || viewport.width <= 0) return;
        float reference = height / scaler.referenceResolution.y;
        float readable = Mathf.Max(reference, .5f) * uiScale;
        float limit = Mathf.Min(height / 780f, viewport.width / 660f);
        scaler.scaleFactor = Mathf.Min(readable, limit);
    }

    private void Update()
    {
        if (visible != this) return;
        RefreshScale();
        if (!finishing)
        {
            opacity.alpha = Mathf.Clamp01((Time.unscaledTime - started) * 10f);
            return;
        }
        opacity.alpha = Mathf.Clamp01((feedbackUntil - Time.unscaledTime) * 4);
        if (opacity.alpha <= 0) Hide();
    }

    public void Hide()
    {
        finishing = false;
        if (overlay != null) overlay.SetActive(false);
        if (visible == this) visible = null;
    }

    private void OnDisable() => Hide();
}
