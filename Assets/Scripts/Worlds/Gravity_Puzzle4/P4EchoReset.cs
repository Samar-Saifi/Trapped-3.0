using UnityEngine;

namespace SuryaP4
{
    public sealed class P4EchoReset : MonoBehaviour, IInteractable
    {
        [SerializeField] private P4EchoAlignmentPuzzle puzzle;
        public string InteractionPrompt => "Realign Echo rings";
        public void Configure(P4EchoAlignmentPuzzle owner) => puzzle = owner;
        public bool CanInteract(Interactor interactor) => puzzle != null && interactor != null && interactor.PlayerController != null;
        public void Interact(Interactor interactor) { if (CanInteract(interactor)) puzzle.ResetPuzzle(); }
    }
}
