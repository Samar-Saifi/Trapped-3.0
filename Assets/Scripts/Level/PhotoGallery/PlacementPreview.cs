using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class PlacementPreview : MonoBehaviour
    {
        [SerializeField] private AlignmentChecker alignmentChecker;
        [SerializeField] private GameObject previewVisual;
        [SerializeField] private Renderer previewRenderer;
        [SerializeField] private Color wrongAnchorColor = new Color(0.85f, 0.3f, 0.25f, 0.22f);
        [SerializeField] private Color aligningColor = new Color(1f, 0.85f, 0.35f, 0.48f);
        [SerializeField] private Color alignedGreenColor = new Color(0.2f, 0.95f, 0.35f, 0.72f);

        private MaterialPropertyBlock propBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            if (previewVisual == null) previewVisual = gameObject;
            if (previewRenderer == null) previewRenderer = GetComponentInChildren<Renderer>(true);
            SetPreviewVisible(false);
        }

        private void LateUpdate()
        {
            if (alignmentChecker == null || !alignmentChecker.HasCandidate)
            {
                SetPreviewVisible(false);
                return;
            }

            SetPreviewVisible(true);
            transform.SetPositionAndRotation(alignmentChecker.PreviewPosition, alignmentChecker.PreviewRotation);
            transform.localScale = alignmentChecker.PreviewScale;

            Color targetColor = alignmentChecker.IsWrongAnchor
                ? wrongAnchorColor
                : (alignmentChecker.Aligned
                    ? alignedGreenColor
                    : Color.Lerp(wrongAnchorColor, aligningColor, alignmentChecker.AlignmentScore));

            ApplyTint(targetColor);
        }

        private void SetPreviewVisible(bool visible)
        {
            if (previewVisual != null && previewVisual.activeSelf != visible)
            {
                previewVisual.SetActive(visible);
            }
        }

        private void ApplyTint(Color color)
        {
            if (previewRenderer == null) return;
            propBlock ??= new MaterialPropertyBlock();
            previewRenderer.GetPropertyBlock(propBlock);
            propBlock.SetColor(BaseColorId, color);
            propBlock.SetColor(ColorId, color);
            previewRenderer.SetPropertyBlock(propBlock);
        }
    }
}
