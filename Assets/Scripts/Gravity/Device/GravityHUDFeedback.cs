using System.Collections;
using TMPro;
using UnityEngine;

public class GravityHUDFeedback : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController playerController;
    [SerializeField] private RectTransform coreIcon;
    [SerializeField] private TMP_Text coreIconText;

    [Header("Animation")]
    [SerializeField] private float pulseDuration = 0.35f;
    [SerializeField] private float pulseScale = 1.07f;
    [SerializeField, Range(0f, 1f)]
    private float restingAlpha = 0.9f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip gravityChangeSound;


    private RectTransform panelRect;
    private CanvasGroup canvasGroup;

    private Vector3 originalScale;
    private Vector3 originalIconScale;

    private Coroutine pulseRoutine;

    private void Awake()
    {
        panelRect = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (panelRect != null)
            originalScale = panelRect.localScale;

        if (coreIcon != null)
            originalIconScale = coreIcon.localScale;

        if (canvasGroup != null)
            canvasGroup.alpha = restingAlpha;

        RefreshCoreColor();
    }

    private void OnEnable()
    {
        if (playerController != null)
            playerController.GravityChanged += OnGravityChanged;
    }

    private void OnDisable()
    {
        if (playerController != null)
            playerController.GravityChanged -= OnGravityChanged;

        if (pulseRoutine != null)
            StopCoroutine(pulseRoutine);
    }

    private void RefreshCoreColor()
    {
        if (playerController == null || coreIconText == null)
            return;

        coreIconText.color = GetGravityColor(playerController.Up);
    }

    private void OnGravityChanged(Vector3 newUp)
    {
        if (coreIconText != null)
            coreIconText.color = GetGravityColor(newUp);

        if (audioSource != null && gravityChangeSound != null)
            audioSource.PlayOneShot(gravityChangeSound);

        if (pulseRoutine != null)
            StopCoroutine(pulseRoutine);

        pulseRoutine = StartCoroutine(PlayPulse());
    }

    private Color GetGravityColor(Vector3 up)
    {
        float direction = Vector3.Dot(up, Vector3.up);

        if (direction > 0.5f)
            return Color.cyan;

        if (direction < -0.5f)
            return new Color(1f, 0.55f, 0.2f);

        return Color.yellow;
    }

    private IEnumerator PlayPulse()
    {
        float halfDuration = Mathf.Max(0.01f, pulseDuration * 0.5f);
        float timer = 0f;

        // Phase 1: Expand and brighten.
        while (timer < halfDuration)
        {
            timer += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(timer / halfDuration);
            float eased = Mathf.Sin(t * Mathf.PI * 0.5f);

            if (panelRect != null)
                panelRect.localScale =
                    Vector3.Lerp(originalScale,
                    originalScale * pulseScale, eased);

            if (canvasGroup != null)
                canvasGroup.alpha =
                    Mathf.Lerp(restingAlpha, 1f, eased);

            if (coreIcon != null)
                coreIcon.localScale =
                    Vector3.Lerp(originalIconScale,
                    originalIconScale * 1.35f, eased);

            yield return null;
        }

        // Phase 2: Return to normal.
        timer = 0f;

        while (timer < halfDuration)
        {
            timer += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(timer / halfDuration);
            float eased = Mathf.Sin(t * Mathf.PI * 0.5f);

            if (panelRect != null)
                panelRect.localScale =
                    Vector3.Lerp(originalScale * pulseScale,
                    originalScale, eased);

            if (canvasGroup != null)
                canvasGroup.alpha =
                    Mathf.Lerp(1f, restingAlpha, eased);

            if (coreIcon != null)
                coreIcon.localScale =
                    Vector3.Lerp(originalIconScale * 1.35f,
                    originalIconScale, eased);

            yield return null;
        }

        if (panelRect != null)
            panelRect.localScale = originalScale;

        if (coreIcon != null)
            coreIcon.localScale = originalIconScale;

        if (canvasGroup != null)
            canvasGroup.alpha = restingAlpha;

        pulseRoutine = null;
    }
}