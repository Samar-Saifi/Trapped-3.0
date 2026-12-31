using UnityEngine;

namespace SuryaP4
{
    public sealed class P4HintConsole : MonoBehaviour, IInteractable
    {
        [SerializeField] private P4StabilizerManager manager;
        [SerializeField] private bool echoHints;
        private int level;
        public string InteractionPrompt => "Request a Meridian hint";
        public void Configure(P4StabilizerManager owner, bool forEcho) { manager = owner; echoHints = forEcho; }
        public bool CanInteract(Interactor interactor) => interactor != null && interactor.PlayerController != null;
        public void Interact(Interactor interactor)
        {
            if (!CanInteract(interactor)) return;
            level = (level + 1) % 4;
            string message;
            if (echoHints)
            {
                message = level switch
                {
                    1 => "HINT 1: Match each ring notch to the engraved three-symbol reference.",
                    2 => "HINT 2: Each ring turns one quarter-step per E press; compare its lamp to the diagram.",
                    3 => "HINT 3: Set the three rings to states 2, 3, and 4 from their amber start marks.",
                    _ => "Echo hints reset. The diagram stays beside the console."
                };
            }
            else message = level == 0 ? "Hint console ready." : manager != null && !manager.DeviceUnlocked ? "Find the gravity device to unlock stabilizer interactions." : "Choose any lit route. Floor, left wall, ceiling and right wall need different gravity directions.";
            P4HUDController.Find()?.Notify(message, 5f);
        }
    }
}
