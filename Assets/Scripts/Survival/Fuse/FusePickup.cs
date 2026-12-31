using UnityEngine;

namespace Survival.Fuses
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class FusePickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameObject cartridge;
        public Fuse Token { get; private set; }
        private FuseInventory focusedInventory;

        public bool Available { get; private set; }
        public string InteractionPrompt => !focusedInventory ? "Inventory unavailable" :
            focusedInventory.CanCollect ? "Pick up uncharged fuse" : "Inventory full";

        private void Awake()
        {
            Token = new Fuse();
            Available = true;
        }

        public void OnFocusEnter(Interactor interactor) => focusedInventory = FuseInventory.Resolve(interactor);
        public void OnFocusExit(Interactor interactor) => focusedInventory = null;
        public bool CanInteract(Interactor interactor) => Available && isActiveAndEnabled && !InventorySession.IsOpenFor(interactor);

        public void Interact(Interactor interactor)
        {
            FuseInventory.Resolve(interactor)?.TryCollect(this);
        }

        internal Fuse Take()
        {
            Available = false;
            GetComponent<BoxCollider>().enabled = false;
            cartridge.SetActive(false);
            return Token;
        }
    }
}
