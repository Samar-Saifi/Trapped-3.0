public interface IInteractable
{
    string InteractionPrompt => "Interact";

    bool CanInteract(Interactor interactor) => true;

    void Interact(Interactor interactor);

    void OnFocusEnter(Interactor interactor) { }
    void OnFocusExit(Interactor interactor) { }
}

