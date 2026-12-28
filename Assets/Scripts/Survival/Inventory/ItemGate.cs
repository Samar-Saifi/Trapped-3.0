using System;
using UnityEngine;
using Survival.Fuses;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(EnvironmentalGate))]
    public sealed class ItemGate : MonoBehaviour, IItemTarget
    {
        [SerializeField] private ItemId requiredItem = ItemId.MaintenanceKey;
        [SerializeField] private bool consume;
        [SerializeField] private GameObject lockVisual;
        private EnvironmentalGate gate;
        public string TargetName => requiredItem == ItemId.BoltCutters ? "Chained gate" : "Locked gate";
        public string InteractionPrompt => $"Use item   /   {TargetName}";
        public event Action<ItemGate, SurvivalItem> Used;

        private void Awake()
        {
            gate = GetComponent<EnvironmentalGate>();
            if (requiredItem == ItemId.Fuse) Debug.LogWarning("Use a fuse socket for power cartridges.", this);
        }

        public bool CanInteract(Interactor interactor) => CanUse(interactor);
        public bool CanUse(Interactor interactor) => isActiveAndEnabled && gate && gate.isActiveAndEnabled &&
            !gate.IsOpening && !gate.IsUnlocked && !InventorySession.IsOpenFor(interactor);

        public void Interact(Interactor interactor)
        {
            if (CanUse(interactor)) FuseInventory.Resolve(interactor)?.Session?.Open(interactor, this);
        }

        public string Use(FuseInventory inventory, Interactor interactor, SurvivalItem item)
        {
            if (item.Definition.Id != requiredItem || item is Fuse)
                return requiredItem == ItemId.MaintenanceKey ? "A different key is required." : "This item cannot cut the chain.";
            if (!CanUse(interactor) || inventory.Owner != interactor.PlayerController) return "Gate unavailable.";
            if (!inventory.UseTool(item, consume, gate.Release, requiredItem == ItemId.BoltCutters ? "Chain removed" : "Door unlocked")) return "Item unavailable.";
            if (lockVisual) lockVisual.SetActive(false);
            Used?.Invoke(this, item);
            return null;
        }
    }
}
