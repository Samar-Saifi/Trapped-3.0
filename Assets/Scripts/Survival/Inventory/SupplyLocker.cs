using UnityEngine;
using Survival.Fuses;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class SupplyLocker : MonoBehaviour, IInteractable
    {
        public string InteractionPrompt => "Open shared storage";

        public bool CanInteract(Interactor actor) => isActiveAndEnabled && actor && !InventorySession.IsOpenFor(actor);

        public void Interact(Interactor actor)
        {
            if (!CanInteract(actor)) return;
            var inventory = FuseInventory.Resolve(actor);
            if (!inventory || !inventory.Session) return;
            inventory.Session.OpenStorage(actor, this);
        }
    }
}
