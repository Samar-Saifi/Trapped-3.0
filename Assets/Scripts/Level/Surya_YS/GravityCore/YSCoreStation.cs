using UnityEngine;

namespace SuryaYS
{
    public sealed class YSCoreStation : MonoBehaviour, IInteractable
    {
        public enum Control { Brake, Latch, Reset }

        [SerializeField] private YSGravityCore core;
        [SerializeField] private Control control;

        public string InteractionPrompt => core.Prompt(control);

        public bool CanInteract(Interactor interactor) => interactor.PlayerController == core.Player;

        public void Interact(Interactor interactor)
        {
            if (CanInteract(interactor))
                core.Operate(control);
        }
    }
}
