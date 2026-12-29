using UnityEngine;

public sealed class GravityReactorInteraction : MonoBehaviour, IInteractable
{
    public enum ActionType { ReleaseBrake, ReleaseBridge, Reset }

    private GravityReactorPuzzle reactor;
    private ActionType action;

    public void Initialize(GravityReactorPuzzle owner, ActionType interaction)
    {
        reactor = owner;
        action = interaction;
    }

    public string InteractionPrompt => reactor != null ? reactor.GetPrompt(action) : "Unavailable";
    public bool CanInteract(Interactor interactor) => reactor != null && reactor.CanInteract(action);
    public void Interact(Interactor interactor) => reactor?.Interact(action);
}
