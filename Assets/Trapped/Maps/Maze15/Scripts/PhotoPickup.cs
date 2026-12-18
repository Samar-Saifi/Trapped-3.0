using UnityEngine;

namespace Trapped.Gameplay
{
    public class PhotoPickup : MonoBehaviour
    {
        public PhotoPrintData printData;
        public Transform cardVisual;
        public Renderer accentRenderer;

        bool collected;
        float bobPhase;
        Vector3 cardBaseLocalPos;

        public bool IsCollected => collected;

        void Awake()
        {
            if (cardVisual != null)
                cardBaseLocalPos = cardVisual.localPosition;
        }

        void Update()
        {
            if (collected || cardVisual == null) return;
            bobPhase += Time.deltaTime * 2.0f;
            cardVisual.localPosition = cardBaseLocalPos + Vector3.up * (Mathf.Sin(bobPhase) * 0.035f);
        }

        MaterialPropertyBlock accentMpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public void SetCollected(bool state)
        {
            collected = state;
            enabled = !state;
            if (cardVisual != null)
                cardVisual.gameObject.SetActive(!state);
            if (accentRenderer != null)
            {
                accentMpb ??= new MaterialPropertyBlock();
                Color c = state ? new Color(0.28f, 0.30f, 0.34f, 1f) : new Color(0.85f, 0.72f, 0.44f, 1f);
                accentMpb.SetColor(BaseColorId, c);
                accentMpb.SetColor(ColorId, c);
                accentRenderer.SetPropertyBlock(accentMpb);
            }
        }
    }
}
