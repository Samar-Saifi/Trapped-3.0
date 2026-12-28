using System;
using UnityEngine;

namespace Survival.Fuses
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class FuseSocket : MonoBehaviour, IItemTarget
    {
        [SerializeField] private GameObject installedVisual;
        [SerializeField] private GameObject redLight;
        [SerializeField] private GameObject greenLight;
        [SerializeField] private FusePoweredDoor exteriorDoor;
        [SerializeField] private LabObjectives distributor;
        [SerializeField, Min(0.1f)] private float approachWidth = 1.1f;
        [SerializeField, Min(0.1f)] private float approachDistance = 2.5f;
        private FuseInventory focusedInventory;
        private int lastTransferFrame = -1;
        private bool publishing;

        public Fuse InstalledFuse { get; private set; }
        public bool HasFuse => InstalledFuse != null;
        public bool IsPowered => InstalledFuse?.IsCharged == true;
        public event Action<FuseSocket, bool> PowerChanged;
        internal bool CanTransfer => !publishing && lastTransferFrame != Time.frameCount &&
            (HasFuse || !distributor || distributor.DistributionReady);

        public string InteractionPrompt
        {
            get
            {
                if (!focusedInventory) return "Inventory unavailable";
                if (HasFuse) return focusedInventory.CanCollect ? "Retrieve charged fuse" : "Inventory full";
                if (distributor && !distributor.DistributionReady) return "Recover all three charged fuses first";
                return "Use item   /   Power socket";
            }
        }

        public void OnFocusEnter(Interactor interactor) => focusedInventory = FuseInventory.Resolve(interactor);
        public void OnFocusExit(Interactor interactor) => focusedInventory = null;
        public bool CanInteract(Interactor interactor)
        {
            if (!isActiveAndEnabled || InventorySession.IsOpenFor(interactor)) return false;
            if (exteriorDoor == null) return true;
            if (!interactor || !interactor.PlayerController || !exteriorDoor.IsExteriorApproach(interactor.PlayerController))
                return false;

            Vector3 local = transform.InverseTransformPoint(interactor.PlayerController.CapsuleCenter);
            if (Mathf.Abs(local.x) > approachWidth * 0.5f || local.z <= 0f || local.z > approachDistance)
                return false;

            // The shared Interactor supplies the actual targeted collider. Recheck
            // the line of sight at transfer time in case the player or a wall moved.
            var target = GetComponent<BoxCollider>();
            if (interactor.CurrentHit.collider != target || !ReferenceEquals(interactor.CurrentTarget, this))
                return false;
            Vector3 origin = interactor.transform.position;
            Vector3 direction = interactor.CurrentHit.point - origin;
            int mask = ~(1 << interactor.PlayerController.gameObject.layer);
            return Physics.Raycast(origin, direction, out var hit, direction.magnitude + 0.01f, mask,
                QueryTriggerInteraction.Collide) && hit.collider == target;
        }

        public void Interact(Interactor interactor)
        {
            if (!CanInteract(interactor) || !CanTransfer) return;
            var inventory = FuseInventory.Resolve(interactor);
            if (!inventory) return;
            if (HasFuse) Retrieve(inventory);
            else inventory.Session?.Open(interactor, this);
        }

        public string TargetName => distributor ? "Distributor" : "Power socket";
        public bool CanUse(Interactor interactor) => !HasFuse && CanTransfer && CanInteract(interactor);

        public string Use(FuseInventory inventory, Interactor interactor, SurvivalItem item)
        {
            if (item is not Fuse fuse) return "This item cannot power a socket.";
            if (!fuse.IsCharged) return "This fuse requires charging.";
            return CanUse(interactor) && inventory.Owner == interactor.PlayerController && Install(inventory, fuse)
                ? null : "Socket unavailable.";
        }

        private bool Install(FuseInventory inventory, Fuse fuse) =>
            !HasFuse && CanTransfer && fuse != null && fuse.IsCharged &&
            inventory.Transfer(null, fuse, Exchange, PublishPower, ItemAction.Installed);

        private bool Retrieve(FuseInventory inventory) =>
            HasFuse && CanTransfer && inventory.Transfer(InstalledFuse, null, Exchange, PublishPower, ItemAction.Retrieved);

#if UNITY_EDITOR
        // Presets have no physical aim target. Keep the same identity and transfer checks.
        internal bool PresetTransfer(FuseInventory inventory, Fuse fuse) =>
            Application.isPlaying && isActiveAndEnabled && (fuse == null ? Retrieve(inventory) : Install(inventory, fuse));
#endif

        internal void Exchange(Fuse incoming)
        {
            lastTransferFrame = Time.frameCount;
            InstalledFuse = incoming;
        }

        internal void PublishPower()
        {
            publishing = true;
            try
            {
                installedVisual.SetActive(HasFuse);
                redLight.SetActive(!IsPowered);
                greenLight.SetActive(IsPowered);
                PowerChanged?.Invoke(this, IsPowered);
            }
            finally
            {
                publishing = false;
            }
        }
    }
}
