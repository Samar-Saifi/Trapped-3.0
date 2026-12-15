using System;
using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class PlacementEvent : MonoBehaviour
    {
        [SerializeField] private GameObject[] blockersToHide;
        [SerializeField] private GameObject[] geometryToEnable;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip successClip;
        [SerializeField] private AudioClip failClip;

        public bool IsPlaced { get; private set; }

        public event Action<PlacementEvent> Placed;
        public event Action<PlacementEvent> Reverted;

        private static AudioClip sharedChime;
        private static AudioClip sharedThud;

        private void Awake()
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0.5f;
                audioSource.volume = 0.45f;
            }

            if (successClip == null) successClip = sharedChime ??= CreateToneClip("PhotoPlaceChime", 523.25f, 659.25f, 0.35f, 8f);
            if (failClip == null) failClip = sharedThud ??= CreateToneClip("PhotoMismatchThud", 165f, 165f, 0.18f, 18f);

            // Keep placed geometry disabled until solved so hidden meshes don't render.
            if (!IsPlaced)
            {
                SetArrayActive(geometryToEnable, false);
                SetArrayActive(blockersToHide, true);
            }
        }

        public void ExecuteSuccess(bool playSound = true)
        {
            IsPlaced = true;
            SetArrayActive(blockersToHide, false);
            SetArrayActive(geometryToEnable, true);

            if (playSound && audioSource != null && successClip != null)
            {
                audioSource.PlayOneShot(successClip);
            }

            Placed?.Invoke(this);
        }

        public void Revert()
        {
            IsPlaced = false;
            SetArrayActive(geometryToEnable, false);
            SetArrayActive(blockersToHide, true);
            Reverted?.Invoke(this);
        }

        public void PlayFailFeedback()
        {
            if (audioSource != null && failClip != null)
            {
                audioSource.PlayOneShot(failClip);
            }
        }

        private static void SetArrayActive(GameObject[] items, bool active)
        {
            if (items == null) return;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null && items[i].activeSelf != active)
                {
                    items[i].SetActive(active);
                }
            }
        }

        private static AudioClip CreateToneClip(string clipName, float freqStart, float freqEnd, float duration, float decay)
        {
            const int sampleRate = 22050;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[samples];
            float splitTime = duration * 0.4f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float freq = t < splitTime ? freqStart : freqEnd;
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * decay) * 0.25f;
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
