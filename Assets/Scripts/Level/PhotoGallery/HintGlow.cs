using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class HintGlow : MonoBehaviour
    {
        [SerializeField] private Renderer glowRenderer;
        [SerializeField] private Light glowLight;
        [SerializeField] private Color sunlightColor = new Color(1f, 0.9f, 0.55f, 0.45f);
        [SerializeField] private float pulseSpeed = 2.0f;
        [SerializeField] private float baseIntensity = 1.4f;

        private bool isActive;
        private MaterialPropertyBlock propBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            if (glowRenderer == null) glowRenderer = GetComponentInChildren<Renderer>(true);
            if (glowLight == null) glowLight = GetComponentInChildren<Light>(true);
            SetGlowActive(false);
        }

        public void SetGlowActive(bool active)
        {
            isActive = active;
            if (glowRenderer != null) glowRenderer.enabled = active;
            if (glowLight != null) glowLight.enabled = active;
            gameObject.SetActive(active);
        }

        private void Update()
        {
            if (!isActive) return;

            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * pulseSpeed);
            if (glowLight != null) glowLight.intensity = baseIntensity * pulse;

            if (glowRenderer != null)
            {
                propBlock ??= new MaterialPropertyBlock();
                glowRenderer.GetPropertyBlock(propBlock);
                Color c = sunlightColor;
                c.a = sunlightColor.a * pulse;
                propBlock.SetColor(BaseColorId, c);
                propBlock.SetColor(ColorId, c);
                glowRenderer.SetPropertyBlock(propBlock);
            }
        }
    }
}
