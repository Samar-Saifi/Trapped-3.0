using System;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class DrainagePump : MonoBehaviour, IInteractable
    {
        [SerializeField] private EnvironmentalGate prerequisite;
        [SerializeField] private EnvironmentalGate passage;
        [SerializeField] private EnvironmentalGate returnPassage;
        [SerializeField] private Transform water;
        [SerializeField] private Transform rotor;
        [SerializeField, Min(.1f)] private float duration = 3;
        [SerializeField, Min(.1f)] private float waterDrop = 1.4f;
        private Vector3 initialWater;
        private Quaternion initialRotor;
        private bool valid;
        public float Progress { get; private set; }
        public bool IsDraining { get; private set; }
        public bool IsComplete => passage && passage.IsUnlocked;
        public event Action<DrainagePump> Completed;
        public string InteractionPrompt => IsDraining ? $"Draining {Progress:P0}" : "Operate pump";

        private void Awake()
        {
            valid = passage && water && rotor && duration > 0 && waterDrop > 0 && passage != returnPassage;
            if (!valid)
            {
                Debug.LogWarning("Pump requires a passage, water, rotor and positive drainage settings.", this);
                return;
            }
            initialWater = water.localPosition;
            initialRotor = rotor.localRotation;
        }

        private void OnEnable()
        {
            if (passage) passage.Unlocked += OnUnlocked;
        }

        private void OnDisable()
        {
            if (passage) passage.Unlocked -= OnUnlocked;
        }

        public bool CanInteract(Interactor actor) => valid && actor && isActiveAndEnabled && passage &&
            passage.isActiveAndEnabled && (!prerequisite || prerequisite.IsUnlocked) &&
            !IsComplete && !IsDraining && !passage.IsOpening && !InventorySession.IsOpenFor(actor);

        public void Interact(Interactor actor)
        {
            if (CanInteract(actor)) IsDraining = true;
        }

        private void Update() => Advance(Time.deltaTime);

#if UNITY_EDITOR
        internal void FinishMotionForPreset()
        {
            Advance(60f);
            passage.FinishMotionForPreset();
            if (returnPassage) returnPassage.FinishMotionForPreset();
        }
#endif

        private void Advance(float delta)
        {
            if (!IsDraining || !passage || !water || !rotor) return;
            Progress = Mathf.MoveTowards(Progress, 1, delta / duration);
            rotor.localRotation = initialRotor * Quaternion.Euler(0, 0, Progress * 1080);
            water.localPosition = initialWater - Vector3.up * (waterDrop * Progress);
            if (Progress >= 1) passage.Release();
        }

        private void OnUnlocked(EnvironmentalGate source)
        {
            if (!IsDraining) return;
            IsDraining = false;
            GetComponent<BoxCollider>().enabled = false;
            foreach (var visual in GetComponentsInChildren<Renderer>()) visual.enabled = false;
            if (returnPassage) returnPassage.Release();
            Completed?.Invoke(this);
        }
    }
}
