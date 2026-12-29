using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival
{
    public sealed partial class InventorySession
    {
        private SupplyLocker locker;
        private bool withdrawing;
        private static Rect StorageTab => new Rect(245, 9, 180, 38);
        private bool InStorage => !ReferenceEquals(locker, null);

        internal void OpenStorage(Interactor actor, SupplyLocker source)
        {
            if (!source || !ReferenceEquals(actor.CurrentTarget, source) || !Open(actor)) return;
            locker = source;
            withdrawing = false;
        }

        private void SwitchStorage()
        {
            withdrawing = !withdrawing;
            selected = 0;
            RefreshStorage();
        }

        private void RefreshStorage()
        {
            Feedback = null;
            if (withdrawing) inventory.GetStored(groups);
            else inventory.GetGroups(groups);
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, groups.Count - 1));
        }

        private void TransferStorage()
        {
            if (!InStorage || !locker || user.CurrentTarget != locker || Selected == null) return;
            if (Selected is Fuses.Fuse)
            {
                Reject("Fuses must stay with you.");
                return;
            }
            if (inventory.MoveStorage(Selected, withdrawing)) RefreshStorage();
            else Reject(withdrawing ? "No free general slots." : "Locker full.");
        }

        private void UpdateStorage(Keyboard keys)
        {
            if (!locker || !locker.isActiveAndEnabled || !ReferenceEquals(user.CurrentTarget, locker) ||
                keys?.backspaceKey.wasPressedThisFrame == true || keys?[inventoryKey].wasPressedThisFrame == true)
            {
                Close();
                return;
            }
            MovePointer();
            if (keys?.leftArrowKey.wasPressedThisFrame == true) Select(selected - 1);
            if (keys?.rightArrowKey.wasPressedThisFrame == true) Select(selected + 1);
            if (keys?.upArrowKey.wasPressedThisFrame == true) Select(selected - Columns);
            if (keys?.downArrowKey.wasPressedThisFrame == true) Select(selected + Columns);
            if (keys?.sKey.wasPressedThisFrame == true || Clicked && StorageTab.Contains(LocalPointer)) SwitchStorage();
            else if (keys?.enterKey.wasPressedThisFrame == true || Clicked && ActionButton(true).Contains(LocalPointer))
                TransferStorage();
            else if (Clicked)
            {
                if (ActionButton(false).Contains(LocalPointer)) Close();
                else for (int i = 0; i < groups.Count; i++)
                    if (Slot(i).Contains(LocalPointer)) Select(i);
            }
        }

        private void DrawStorage()
        {
            Write(new Rect(20, 9, 220, 40), withdrawing ? "Stored items" : "Carried items", Color.white, title);
            Button(StorageTab, "S", withdrawing ? "Carried" : "Stored");
            Write(new Rect(450, 12, 330, 34), $"Carried  {inventory.TotalCount}/{inventory.SlotCapacity}    /    Stored  {inventory.StoredCount}/{Fuses.FuseInventory.StorageCapacity}", Accent, label);
            if (Selected != null)
            {
                Write(new Rect(450, 268, 328, 30), $"Carried  {inventory.Quantity(Selected)}    /    Stored  {inventory.StoredQuantity(Selected)}", Muted, label);
                Write(new Rect(450, 310, 328, 40), Selected is Fuses.Fuse ? "Fuses must stay with you." : Feedback, Accent, label);
            }
            Button(ActionButton(true), "Enter", withdrawing ? "Withdraw" : "Deposit", Selected != null && Selected is not Fuses.Fuse);
            Button(ActionButton(false), inventoryKey.ToString(), "Close");
        }
    }
}
