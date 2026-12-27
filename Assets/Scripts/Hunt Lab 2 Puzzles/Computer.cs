using TMPro;
using TMPro.EditorUtilities;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;

public class Computer : MonoBehaviour, IInteractable
{



    public ComputerPuzzle computerPuzzle; // Reference to the ComputerPuzzle script



    public void Interact(Interactor interactor)
    {
        computerPuzzle.toggleUI();
        gameObject.SetActive(false); // Disable the computer object when interacting
    }
}
