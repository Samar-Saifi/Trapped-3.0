using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival.Fuses
{
    public sealed class Fuse : SurvivalItem
    {
        private static readonly ItemDefinition definition = new(ItemId.Fuse, ItemCategory.Power,
            "Fuse", "Reusable power cartridge.");
        internal Fuse() : base(definition) { }
        public bool IsCharged { get; private set; }
        public override string Name => IsCharged ? "Charged Fuse" : "Uncharged Fuse";
        public override string Description => IsCharged ?
            "Powers a socket permanently while installed. Retrieve it to reuse elsewhere." :
            "Use at the powered charging station. Leave it installed for five seconds.";
        public event Action<Fuse> Charged;

        internal void CompleteCharge()
        {
            if (IsCharged) return;
            IsCharged = true;
            Charged?.Invoke(this);
        }
    }

    [DisallowMultipleComponent]
    public sealed class FuseInventory : MonoBehaviour
    {
        [SerializeField] private FirstPersonController owner;
        [SerializeField, Min(1)] private int capacity = 3;
        [SerializeField, Min(1)] private int slots = 8;
        [SerializeField] private bool useDebugSeed;
        [SerializeField] private int debugSeed;
        private int? seed;

        // Each puzzle has its own stream so scene load order cannot change its answer.
        internal System.Random PuzzleRandom(string id)
        {
            seed ??= useDebugSeed ? debugSeed : Guid.NewGuid().GetHashCode();
            return PuzzleRandom(seed.Value, id);
        }

        public static System.Random PuzzleRandom(int sessionSeed, string id)
        {
            int hash = sessionSeed;
            foreach (char letter in id) hash = unchecked(hash * 31 + letter);
            return new System.Random(hash);
        }
        private readonly List<SurvivalItem> carried = new();
        private bool transferring;
        private int lastTransferFrame = -1;

        public FirstPersonController Owner => owner;
        public int Capacity => Mathf.Max(1, capacity);
        private readonly List<SurvivalItem> stored = new();
        private bool expanded;
        public int SlotCapacity => expanded ? 12 : Mathf.Max(Capacity, slots);
        public int StoredCount => stored.Count;
        public int StoredQuantity(SurvivalItem item)
        {
            int count = 0;
            foreach (var entry in stored) if (entry.Matches(item)) count++;
            return count;
        }

        internal bool Expand()
        {
            if (expanded || IsOpen || SlotCapacity != 8 || !BeginTransfer()) return false;
            try
            {
                expanded = true;
                Changed?.Invoke(this);
                Session.ShowFeedback("Inventory pouch acquired   /   12 slots");
                return true;
            }
            finally { transferring = false; }
        }

        internal void GetStored(List<SurvivalItem> groups)
        {
            groups.Clear();
            foreach (var item in stored)
                if (!groups.Exists(group => group.Matches(item))) groups.Add(item);
        }

        internal bool MoveStorage(SurvivalItem item, bool withdraw)
        {
            if (!IsOpen || item == null || item is Fuse) return false;
            var source = withdraw ? stored : carried;
            var destination = withdraw ? carried : stored;
            if (!source.Contains(item) || destination.Contains(item) ||
                (withdraw ? !CanCarry(item) : stored.Count >= 12) || !BeginTransfer()) return false;
            try
            {
                destination.Add(item);
                source.Remove(item);
                Changed?.Invoke(this);
                return true;
            }
            finally { transferring = false; }
        }
        public int Count
        {
            get
            {
                int count = 0;
                foreach (var item in carried) if (item is Fuse) count++;
                return count;
            }
        }
        public int TotalCount => carried.Count;
        public bool CanCollect => Count < Capacity;
        public bool Contains(SurvivalItem item) => carried.Contains(item);
        public Fuse FirstCharged => carried.Find(item => item is Fuse f && f.IsCharged) as Fuse;
        public Fuse FirstUncharged => carried.Find(item => item is Fuse f && !f.IsCharged) as Fuse;
        public InventorySession Session { get; private set; }
        public bool IsOpen => Session && Session.IsOpen;
        public event Action<Fuse> Discovered;
        public event Action<FuseInventory> Changed;
        public event Action<ItemChange> ItemChanged;

        private void Awake() => Session = GetComponent<InventorySession>();

        public static FuseInventory Resolve(Interactor interactor)
        {
            if (!interactor || !interactor.PlayerController) return null;
            FuseInventory match = null;
            foreach (var inventory in FindObjectsByType<FuseInventory>(FindObjectsSortMode.None))
            {
                if (!inventory.isActiveAndEnabled || inventory.owner != interactor.PlayerController) continue;
                if (match) return null;
                match = inventory;
            }
            return match;
        }

        public int Quantity(SurvivalItem item)
        {
            int count = 0;
            foreach (var entry in carried) if (entry.Matches(item)) count++;
            return count;
        }

        internal void GetGroups(List<SurvivalItem> groups)
        {
            groups.Clear();
            foreach (var item in carried)
            {
                bool found = false;
                foreach (var group in groups)
                    if (group.Matches(item)) { found = true; break; }
                if (!found) groups.Add(item);
            }
        }

        // Reserve the fuse capacity even when all general slots are occupied.
        public bool CanCarry(SurvivalItem item) => item != null && !Contains(item) &&
            (item is Fuse ? CanCollect : TotalCount - Count < SlotCapacity - Capacity);

        public bool TryCollect(FusePickup pickup)
        {
            if (!pickup || !pickup.isActiveAndEnabled || !pickup.Available || !CanCarry(pickup.Token) ||
                IsOpen || !BeginTransfer()) return false;
            try
            {
                var fuse = pickup.Take();
                carried.Add(fuse);
                Discovered?.Invoke(fuse);
                Publish(fuse, ItemAction.Collected, 1);
                return true;
            }
            finally { transferring = false; }
        }

        internal bool Collect(ItemPickup pickup)
        {
            if (!pickup || !pickup.Available || !CanCarry(pickup.Token) || IsOpen || !BeginTransfer()) return false;
            try
            {
                var item = pickup.Take();
                carried.Add(item);
                Publish(item, ItemAction.Collected, 1);
                return true;
            }
            finally { transferring = false; }
        }

        internal bool Transfer(Fuse installed, Fuse selected, Action<Fuse> exchange, Action publish, ItemAction action)
        {
            if ((installed != null ? !CanCarry(installed) : selected == null || !Contains(selected)) ||
                IsOpen || !BeginTransfer()) return false;
            try
            {
                if (installed != null)
                {
                    exchange(null);
                    carried.Add(installed);
                }
                else
                {
                    carried.Remove(selected);
                    exchange(selected);
                }
                publish();
                Publish(installed ?? selected, installed != null ? ItemAction.Retrieved : action, installed != null ? 1 : -1);
                return true;
            }
            finally { transferring = false; }
        }

        private static readonly ItemDefinition driveAssembly = new(ItemId.DriveAssembly, ItemCategory.Part,
            "Drive Assembly", "A drive gear fitted to its control coupling. Install in the workshop drive.", true);

        internal bool Combine(SurvivalItem first, SurvivalItem second)
        {
            if (!IsOpen || Session.IsContextual || first == second || !Contains(first) || !Contains(second) ||
                first is Fuse || second is Fuse || !first.Definition.Consumable || !second.Definition.Consumable)
                return false;

            var a = first.Definition.Id;
            var b = second.Definition.Id;
            if (!((a == ItemId.DriveGear && b == ItemId.ControlCoupling) ||
                (b == ItemId.DriveGear && a == ItemId.ControlCoupling))) return false;

            // Two non-fuses become one, so this transaction always frees a general slot.
            if (!BeginTransfer()) return false;
            try
            {
                var result = new SurvivalItem(driveAssembly);
                carried.Remove(first);
                carried.Remove(second);
                carried.Add(result);
                Publish(result, ItemAction.Combined, 1);
                return true;
            }
            finally { transferring = false; }
        }

        internal bool UseTool(SurvivalItem item, bool consume, Action release, string status = "Used")
        {
            if (item is Fuse || !Contains(item) || (consume && !item.Definition.Consumable) ||
                IsOpen || !BeginTransfer()) return false;
            try
            {
                if (consume) carried.Remove(item);
                release();
                Publish(item, ItemAction.Used, consume ? -1 : 0, status);
                return true;
            }
            finally { transferring = false; }
        }

        private void Publish(SurvivalItem item, ItemAction action, int delta, string status = null)
        {
            int after = Quantity(item);
            Changed?.Invoke(this);
            ItemChanged?.Invoke(new ItemChange(item, action, after - delta, after, status));
        }

        private bool BeginTransfer()
        {
            if (!isActiveAndEnabled || transferring || lastTransferFrame == Time.frameCount) return false;
            transferring = true;
            lastTransferFrame = Time.frameCount;
            return true;
        }
    }
}
