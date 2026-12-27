using UnityEngine;

namespace SuryaYS
{
    public sealed class YSRelay : MonoBehaviour, IInteractable
    {
        [SerializeField] private YSObservatory observatory;
        [SerializeField] private bool first;
        public string InteractionPrompt => first ? "Rotate relay A" : "Rotate relay C";
        public void Interact(Interactor interactor) => observatory.Turn(first, interactor.PlayerController);
    }
}
