using UnityEngine;
using Survival.Fuses;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class SupplyLocker : MonoBehaviour, IInteractable
    {
        [SerializeField] private bool pouch;
        public string InteractionPrompt => pouch ? "Take inventory pouch  /  +4 slots" : "Open shared storage";

        public void ConfigurePouch() => pouch = true;

        public bool CanInteract(Interactor actor) => isActiveAndEnabled && actor && !InventorySession.IsOpenFor(actor);

        public void Interact(Interactor actor)
        {
            if (!CanInteract(actor)) return;
            var inventory = FuseInventory.Resolve(actor);
            if (!inventory || !inventory.Session) return;
            if (pouch)
            {
                if (inventory.Expand()) gameObject.SetActive(false);
            }
            else inventory.Session.OpenStorage(actor, this);
        }
    }
}
