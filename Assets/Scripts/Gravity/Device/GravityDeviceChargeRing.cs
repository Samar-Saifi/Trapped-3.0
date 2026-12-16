using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class GravityDeviceChargeRing : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController playerController;
    [SerializeField] private Image chargeFill;

    [Header("Cooldown")]
    [SerializeField, Min(0.01f)]
    private float cooldownDuration = 0.2f;

    [Header("Gravity Colors")]
    [SerializeField] private Color normalColor = Color.cyan;

    [SerializeField] private Color invertedColor =
        new Color(1f, 0.4f, 0.12f);

    [SerializeField] private Color sidewaysColor = Color.yellow;

    [Header("Animation")]
    [SerializeField] private float colorTransitionDuration = 0.18f;

    private Coroutine rechargeRoutine;

    private void Awake()
    {
        if (chargeFill == null)
            chargeFill = GetComponent<Image>();

        if (chargeFill != null)
            chargeFill.fillAmount = 1f;
    }

    private void Start()
    {
        if (playerController != null && chargeFill != null)
            chargeFill.color = GetGravityColor(playerController.Up);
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

        if (rechargeRoutine != null)
        {
            StopCoroutine(rechargeRoutine);
            rechargeRoutine = null;
        }
    }

    private Color GetGravityColor(Vector3 up)
    {
        float direction = Vector3.Dot(up, Vector3.up);

        if (direction > 0.5f)
            return normalColor;

        if (direction < -0.5f)
            return invertedColor;

        return sidewaysColor;
    }

    private void OnGravityChanged(Vector3 newUp)
    {
        if (chargeFill == null)
            return;

        if (rechargeRoutine != null)
            StopCoroutine(rechargeRoutine);

        rechargeRoutine = StartCoroutine(
            RechargeAndChangeColor(GetGravityColor(newUp))
        );
    }

    private IEnumerator RechargeAndChangeColor(Color targetColor)
    {
        float duration = Mathf.Max(0.01f, cooldownDuration);
        float colorDuration = Mathf.Max(0.01f, colorTransitionDuration);

        Color startingColor = chargeFill.color;

        chargeFill.fillAmount = 0f;

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(elapsed / duration);
            float colorProgress = Mathf.Clamp01(elapsed / colorDuration);

            chargeFill.fillAmount = progress;

            chargeFill.color = Color.Lerp(
                startingColor,
                targetColor,
                colorProgress
            );

            yield return null;
        }

        chargeFill.fillAmount = 1f;
        chargeFill.color = targetColor;

        rechargeRoutine = null;
    }
}