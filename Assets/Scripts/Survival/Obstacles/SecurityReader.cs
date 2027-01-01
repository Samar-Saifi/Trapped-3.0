using System;
using UnityEngine;
using Survival.Fuses;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class SecurityReader : MonoBehaviour, IItemTarget
    {
        [SerializeField, Min(1)] private int clearance = 1;
        [SerializeField] private bool upgrade;
        [SerializeField] private EnvironmentalGate gate;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Material approved;
        private bool valid;
        public bool IsComplete { get; private set; }
        public string TargetName => upgrade ? $"Upgrade to level {clearance}" : $"Level {clearance} reader";
        public string InteractionPrompt => upgrade ? "Upgrade card" : $"Unlock  /  Level {clearance}";
        public event Action<SecurityReader> Completed;

        private void Awake()
        {
            valid = upgrade ? clearance > 1 : clearance > 0 && gate;
            if (!valid) Debug.LogWarning("Set a valid clearance and assign a gate for access readers.", this);
        }

        private void OnEnable()
        {
            if (gate && !upgrade) gate.Unlocked += OnUnlocked;
        }

        private void OnDisable()
        {
            if (gate && !upgrade) gate.Unlocked -= OnUnlocked;
        }

        public bool CanInteract(Interactor actor) => CanUse(actor);
        public bool CanUse(Interactor actor) => valid && isActiveAndEnabled && actor && !IsComplete &&
            !InventorySession.IsOpenFor(actor) && (upgrade || gate && gate.isActiveAndEnabled && !gate.IsOpening && !gate.IsUnlocked);

        public void Interact(Interactor actor)
        {
            if (CanUse(actor)) FuseInventory.Resolve(actor)?.Session?.Open(actor, this);
        }

        public string Use(FuseInventory inventory, Interactor actor, SurvivalItem item)
        {
            if (!CanUse(actor) || !inventory || inventory.Owner != actor.PlayerController || !inventory.Contains(item))
                return "Reader unavailable.";
            if (item is not SecurityCard card) return "Security card required.";
            if (upgrade && card.Clearance >= clearance) return "Card already upgraded.";
            if (card.Clearance < clearance - (upgrade ? 1 : 0)) return "Higher security clearance required.";
            return inventory.UseTool(card, false, () =>
            {
                if (upgrade)
                {
                    card.Upgrade(clearance);
                    Finish();
                }
                else gate.Release();
            }, upgrade ? $"Clearance {clearance}" : "Access granted") ? null : "Card unavailable.";
        }

#if UNITY_EDITOR
        internal void FinishOpeningForPreset()
        {
            if (gate && gate.IsOpening) gate.FinishMotionForPreset();
        }
#endif

        private void OnUnlocked(EnvironmentalGate source)
        {
            GetComponent<BoxCollider>().enabled = false;
            foreach (var visual in GetComponentsInChildren<Renderer>()) visual.enabled = false;
            Finish();
        }

        private void Finish()
        {
            if (IsComplete) return;
            IsComplete = true;
            if (indicator && approved) indicator.sharedMaterial = approved;
            Completed?.Invoke(this);
        }
    }
}
