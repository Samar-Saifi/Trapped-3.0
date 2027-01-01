using System;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class EnvironmentalGate : MonoBehaviour
    {
        [SerializeField] private Transform representation;
        [SerializeField] private Vector3 openOffset;
        [SerializeField, Min(0f)] private float travelSeconds;
        private Vector3 closedPosition;
        private float elapsed;
        public bool IsUnlocked { get; private set; }
        public bool IsOpening { get; private set; }
        public event Action<EnvironmentalGate> Unlocked;

        private void Awake()
        {
            if (representation) closedPosition = representation.localPosition;
            else Debug.LogWarning("Gate needs a separate visual child.", this);
        }

        public void Release()
        {
            if (IsUnlocked || IsOpening || !isActiveAndEnabled) return;
            IsOpening = true;
            if (travelSeconds <= 0 || !representation) Finish();
        }

        private void Update() => Advance(Time.deltaTime);

#if UNITY_EDITOR
        internal void FinishMotionForPreset() => Advance(60f);
#endif

        private void Advance(float delta)
        {
            if (!IsOpening) return;
            elapsed += delta;
            float t = Mathf.Clamp01(elapsed / travelSeconds);
            representation.localPosition = closedPosition + openOffset * Mathf.SmoothStep(0, 1, t);
            if (t >= 1f) Finish();
        }

        private void Finish()
        {
            IsOpening = false;
            IsUnlocked = true;
            GetComponent<BoxCollider>().enabled = false;
            if (representation) representation.gameObject.SetActive(false);
            Unlocked?.Invoke(this);
        }
    }
}
