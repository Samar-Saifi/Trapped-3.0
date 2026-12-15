using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Trapped.PhotoGallery
{
    public class PhotoGalleryHUD : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private PhotoInventory inventory;
        [SerializeField] private AlignmentChecker alignmentChecker;

        [Header("HUD Elements")]
        [SerializeField] private TMP_Text carriedPhotoLabel;
        [SerializeField] private TMP_Text clueLabel;
        [SerializeField] private TMP_Text interactionPromptLabel;
        [SerializeField] private TMP_Text statusToastLabel;
        [SerializeField] private TMP_Text progressLabel;
        [SerializeField] private GameObject alignmentMeterRoot;
        [SerializeField] private Image alignmentFillImage;
        [SerializeField] private TMP_Text alignmentPercentLabel;
        [SerializeField] private Image crosshairImage;

        [Header("Colors")]
        [SerializeField] private Color meterMisalignedColor = new Color(0.9f, 0.65f, 0.2f, 1f);
        [SerializeField] private Color meterWrongAnchorColor = new Color(0.85f, 0.25f, 0.25f, 1f);
        [SerializeField] private Color meterAlignedGreenColor = new Color(0.2f, 0.92f, 0.35f, 1f);

        private float toastTimer;

        private void OnEnable()
        {
            if (inventory != null)
            {
                inventory.ActivePhotoChanged += OnActivePhotoChanged;
                inventory.StatusMessageRaised += OnInventoryStatus;
            }
        }

        private void OnDisable()
        {
            if (inventory != null)
            {
                inventory.ActivePhotoChanged -= OnActivePhotoChanged;
                inventory.StatusMessageRaised -= OnInventoryStatus;
            }
        }

        private void Start()
        {
            OnActivePhotoChanged(inventory != null ? inventory.ActivePhoto : null);
            SetPrompt(string.Empty);
            if (statusToastLabel != null) statusToastLabel.text = string.Empty;
        }

        private void Update()
        {
            UpdateAlignmentMeter();

            if (toastTimer > 0f)
            {
                toastTimer -= Time.deltaTime;
                if (toastTimer <= 0f && statusToastLabel != null)
                {
                    statusToastLabel.text = string.Empty;
                }
            }
        }

        public void SetPrompt(string prompt)
        {
            if (interactionPromptLabel != null) interactionPromptLabel.text = prompt;
        }

        public void ShowStatus(string message, float duration = 2.8f)
        {
            if (statusToastLabel == null) return;
            statusToastLabel.text = message;
            toastTimer = duration;
        }

        private void OnInventoryStatus(string message) => ShowStatus(message);

        public void SetProgressText(int solvedMain, int totalMain, bool secretCollected)
        {
            if (progressLabel == null) return;
            string secretSuffix = secretCollected ? " | Secret P5: Found" : string.Empty;
            progressLabel.text = $"Photos: {solvedMain}/{totalMain}{secretSuffix}";
        }

        private void OnActivePhotoChanged(PhotoPickup pickup)
        {
            if (carriedPhotoLabel != null)
            {
                carriedPhotoLabel.text = pickup != null && pickup.PuzzleData != null
                    ? $"Photo: [{pickup.PuzzleData.PuzzleId}] {pickup.PuzzleData.PuzzleName}  (Q: Return)"
                    : "Photo: None";
            }

            if (clueLabel != null)
            {
                clueLabel.text = pickup != null && pickup.PuzzleData != null
                    ? $"Clue: {pickup.PuzzleData.AlignmentClue}"
                    : string.Empty;
            }
        }

        private void UpdateAlignmentMeter()
        {
            bool showMeter = inventory != null && inventory.HasPhoto && alignmentChecker != null && alignmentChecker.HasCandidate;
            if (alignmentMeterRoot != null && alignmentMeterRoot.activeSelf != showMeter)
            {
                alignmentMeterRoot.SetActive(showMeter);
            }

            if (!showMeter)
            {
                if (crosshairImage != null) crosshairImage.color = Color.white;
                return;
            }

            float score = alignmentChecker.AlignmentScore;
            Color barColor = alignmentChecker.IsWrongAnchor
                ? meterWrongAnchorColor
                : (alignmentChecker.Aligned ? meterAlignedGreenColor : meterMisalignedColor);

            if (alignmentFillImage != null)
            {
                RectTransform fillRt = alignmentFillImage.rectTransform;
                fillRt.anchorMax = new Vector2(Mathf.Clamp01(score), 1f);
                alignmentFillImage.color = barColor;
            }

            if (alignmentPercentLabel != null)
            {
                alignmentPercentLabel.text = alignmentChecker.Aligned
                    ? "ALIGNED - Press E / Click to Place"
                    : (alignmentChecker.IsWrongAnchor
                        ? "Wrong Anchor"
                        : $"Aligning {Mathf.RoundToInt(score * 100f)}%");
            }

            if (crosshairImage != null)
            {
                crosshairImage.color = barColor;
            }
        }
    }
}
