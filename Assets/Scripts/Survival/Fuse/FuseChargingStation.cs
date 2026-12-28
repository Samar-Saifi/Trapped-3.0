using System;
using UnityEngine;

namespace Survival.Fuses
{
    public enum ChargingState { Offline, Ready, Charging, Paused, Complete }

    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class FuseChargingStation : MonoBehaviour, IItemTarget
    {
        [SerializeField] private GeneratorObjectiveTracker objective;
        [SerializeField, Min(0.1f)] private float duration = 5f;
        private FuseInventory focusedInventory;
        private float elapsed;
        private int lastTransferFrame = -1;
        private bool publishing;
        private ChargingState lastState;

        public bool HasPower => objective && objective.isActiveAndEnabled && objective.IsComplete;
        public Fuse InstalledFuse { get; private set; }
        public bool HasFuse => InstalledFuse != null;
        public float Progress => Mathf.Clamp01(elapsed / Mathf.Max(0.1f, duration));
        public bool IsCharging => State == ChargingState.Charging;
        public bool IsPaused => State == ChargingState.Paused;
        public bool CanRetrieve => HasFuse && (InstalledFuse.IsCharged || !HasPower);
        public event Action<FuseChargingStation, ChargingState> StateChanged;
        public event Action<Fuse> ChargingCompleted;

        public ChargingState State
        {
            get
            {
                if (!HasFuse) return HasPower ? ChargingState.Ready : ChargingState.Offline;
                if (InstalledFuse.IsCharged) return ChargingState.Complete;
                if (!HasPower || !isActiveAndEnabled || Time.timeScale <= 0 ||
                    (GameManager.Instance != null && GameManager.Instance.IsPaused))
                    return ChargingState.Paused;
                return ChargingState.Charging;
            }
        }

        internal bool CanTransfer => isActiveAndEnabled && !publishing && lastTransferFrame != Time.frameCount &&
            (HasFuse ? CanRetrieve : HasPower);

        public string InteractionPrompt
        {
            get
            {
                if (!HasFuse && !HasPower)
                    return objective ? $"Restore Generators ({objective.CompletedCount}/{objective.RequiredCount})" :
                        "Generator Power Required";
                if (IsCharging) return $"Charging - {duration - elapsed:0.0}s Remaining";
                if (IsPaused && !CanRetrieve) return "Charging Paused";
                if (!focusedInventory) return "Inventory unavailable";
                if (!HasFuse) return "Use item   /   Charger";
                if (!focusedInventory.CanCollect) return "Inventory Full";
                return InstalledFuse.IsCharged ? "Retrieve Charged Fuse" : "Paused - Retrieve Uncharged Fuse";
            }
        }

        private void OnEnable()
        {
            if (objective) objective.AllGeneratorsCompleted += OnPowered;
            RefreshState();
        }

        private void OnDisable()
        {
            if (objective) objective.AllGeneratorsCompleted -= OnPowered;
            focusedInventory = null;
            RefreshState();
        }

        private void OnPowered(GeneratorObjectiveTracker tracker) => RefreshState();

        private void Update() => Advance(Time.deltaTime);

#if UNITY_EDITOR
        internal void FinishMotionForPreset() => Advance(60f);
#endif

        private void Advance(float delta)
        {
            RefreshState();
            if (!IsCharging || lastTransferFrame == Time.frameCount) return;

            elapsed += delta;
            if (Progress < 1f) return;

            var fuse = InstalledFuse;
            elapsed = Mathf.Max(0.1f, duration);
            lastTransferFrame = Time.frameCount;
            publishing = true;
            try
            {
                fuse.CompleteCharge();
                RefreshState();
                ChargingCompleted?.Invoke(fuse);
            }
            finally
            {
                publishing = false;
            }
        }

        internal void RefreshState()
        {
            var state = State;
            if (state == lastState) return;
            lastState = state;
            bool wasPublishing = publishing;
            publishing = true;
            try
            {
                StateChanged?.Invoke(this, state);
            }
            finally
            {
                publishing = wasPublishing;
            }
        }

        internal void Exchange(Fuse incoming)
        {
            lastTransferFrame = Time.frameCount;
            InstalledFuse = incoming;
            elapsed = 0f;
        }

        public void OnFocusEnter(Interactor interactor) => focusedInventory = FuseInventory.Resolve(interactor);
        public void OnFocusExit(Interactor interactor) => focusedInventory = null;
        public bool CanInteract(Interactor interactor) => isActiveAndEnabled && !InventorySession.IsOpenFor(interactor);

        public void Interact(Interactor interactor)
        {
            if (!CanTransfer || !CanInteract(interactor)) return;
            var inventory = FuseInventory.Resolve(interactor);
            if (!inventory) return;
            if (HasFuse) inventory.Transfer(InstalledFuse, null, Exchange, RefreshState, ItemAction.Retrieved);
            else inventory.Session?.Open(interactor, this);
        }

        public string TargetName => "Charging station";
        public bool CanUse(Interactor interactor) => !HasFuse && CanTransfer && CanInteract(interactor);

        public string Use(FuseInventory inventory, Interactor interactor, SurvivalItem item)
        {
            if (item is not Fuse fuse) return "Only fuses can be charged.";
            if (fuse.IsCharged) return "This fuse is already charged.";
            return CanUse(interactor) && inventory.Owner == interactor.PlayerController &&
                inventory.Transfer(null, fuse, Exchange, RefreshState, ItemAction.Charging)
                ? null : "Charging station unavailable.";
        }
    }
}
