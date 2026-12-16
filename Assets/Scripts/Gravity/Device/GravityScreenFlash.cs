using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class GravityScreenFlash : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController playerController;
    [SerializeField] private Image flashImage;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Settings")]
    [SerializeField] private float flashDuration = 0.35f;
    [SerializeField, Range(0f, 1f)]
    private float maximumAlpha = 0.2f;

    private Coroutine flashRoutine;

    private void Awake()
    {
        if (canvasGroup != null)
            canvasGroup.alpha = 0f;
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

        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
    }

    private void OnGravityChanged(Vector3 newUp)
    {
        if (flashRoutine != null)
            StopCoroutine(flashRoutine);

        flashRoutine = StartCoroutine(PlayFlash(newUp));
    }

    private IEnumerator PlayFlash(Vector3 newUp)
    {
        if (flashImage == null || canvasGroup == null)
            yield break;

        float direction = Vector3.Dot(newUp, Vector3.up);

        Color flashColor = direction < -0.5f
            ? new Color(1f, 0.45f, 0.15f)
            : direction > 0.5f
                ? Color.cyan
                : Color.yellow;

        flashImage.color = flashColor;

        float timer = 0f;

        while (timer < flashDuration)
        {
            timer += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(timer / flashDuration);

            canvasGroup.alpha =
                Mathf.Lerp(maximumAlpha, 0f, progress);

            yield return null;
        }

        canvasGroup.alpha = 0f;
        flashRoutine = null;
    }
}