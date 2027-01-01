using System;
using UnityEngine;
using Survival.Fuses;

namespace Survival
{
    public enum ItemId { Fuse, MaintenanceKey, BoltCutters, JackHandle, DriveGear, ControlCoupling, SecurityCard, DriveAssembly }
    public enum ItemCategory { Power, Key, Tool, Keycard, Part, Quest }
    public enum ItemAction { Collected, Installed, Charging, Retrieved, Used, Combined }

    [Serializable]
    public sealed class ItemDefinition
    {
        [SerializeField] private ItemId id;
        [SerializeField] private ItemCategory category;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private Texture2D icon;
        [SerializeField] private bool consumable;
        public ItemId Id => id;
        public ItemCategory Category => category;
        public string Name => displayName;
        public string Description => description;
        public Texture2D Icon => icon;
        public bool Consumable => consumable;

        internal ItemDefinition(ItemId id, ItemCategory category, string name, string description, bool consumable = false)
        {
            this.id = id;
            this.category = category;
            displayName = name;
            this.description = description;
            this.consumable = consumable;
        }
    }

    public class SurvivalItem
    {
        public ItemDefinition Definition { get; }
        public virtual string Name => Definition.Name;
        public virtual string Description => Definition.Description;
        internal SurvivalItem(ItemDefinition definition) => Definition = definition;
        public bool Matches(SurvivalItem other) => other != null && Definition.Id == other.Definition.Id &&
            (this is Fuse a ? other is Fuse b && a.IsCharged == b.IsCharged : other is not Fuse);
    }

    public sealed class SecurityCard : SurvivalItem
    {
        public int Clearance { get; private set; } = 1;
        public override string Description => $"Clearance {Clearance}. " + Definition.Description;
        internal SecurityCard(ItemDefinition definition) : base(definition) { }
        internal void Upgrade(int level) => Clearance = level;
    }

    public readonly struct ItemChange
    {
        public readonly SurvivalItem Item;
        public readonly ItemAction Action;
        public readonly string Name;
        public readonly string Status;
        public readonly bool Charged;
        public readonly int Before;
        public readonly int After;
        internal ItemChange(SurvivalItem item, ItemAction action, int before, int after, string status)
        {
            Item = item;
            Name = item.Name;
            Charged = item is Fuse fuse && fuse.IsCharged;
            Status = status;
            Action = action;
            Before = before;
            After = after;
        }
    }

    public interface IItemTarget : IInteractable
    {
        string TargetName { get; }
        bool CanUse(Interactor interactor);
        string Use(FuseInventory inventory, Interactor interactor, SurvivalItem item);
    }
}
