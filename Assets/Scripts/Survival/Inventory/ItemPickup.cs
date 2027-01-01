using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class ItemPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private ItemDefinition definition;
        public SurvivalItem Token { get; private set; }
        public bool Available { get; private set; }
        public string InteractionPrompt => $"Pick up {Token.Name}";

        private void Awake()
        {
            if (definition == null || definition.Id == ItemId.Fuse || string.IsNullOrWhiteSpace(definition.Name))
            {
                Debug.LogWarning("Assign a named non-fuse item definition.", this);
                return;
            }
            Token = definition.Id == ItemId.SecurityCard ? new SecurityCard(definition) : new SurvivalItem(definition);
            Available = true;
        }

        public bool CanInteract(Interactor interactor) => Available && isActiveAndEnabled &&
            !InventorySession.IsOpenFor(interactor);

        public void Interact(Interactor interactor)
        {
            if (CanInteract(interactor)) Fuses.FuseInventory.Resolve(interactor)?.Collect(this);
        }

        internal SurvivalItem Take()
        {
            Available = false;
            gameObject.SetActive(false);
            return Token;
        }
    }
}
