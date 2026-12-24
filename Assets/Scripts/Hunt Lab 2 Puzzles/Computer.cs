using TMPro;
using TMPro.EditorUtilities;
using UnityEngine;
using UnityEngine.InputSystem;

public class Computer : MonoBehaviour,IInteractable
{

    private const string correctPassword = "MICKY";
    public GameObject commDoor; // Reference to the communication room door GameObject
    public GameObject passwordUI;
    public TMP_InputField passwordInput;
    private bool isUI = false; //true if the password UI is currently active, false otherwise

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        //passwordUI.SetActive(false); // Ensure the password UI is hidden at the start
    }

    public void submitPassword()
    {
        Debug.Log("Password submitted: " + passwordInput.text);
        if (passwordInput.text == correctPassword)
        {
            Debug.Log("Correct password!");
            openCommRoomDoor();
        }
        toggleUI();
        passwordUI.SetActive(false); // Hide the password UI after submission
    }
    // Update is called once per frame
    void Update()
    {
        
    }

    void openCommRoomDoor() => commDoor.SetActive(false); // Deactivate the communication room door to "open" 


    private void toggleUI()
    {
        isUI = !isUI;

        Cursor.lockState = isUI ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = isUI ? true : false;
        Time.timeScale = isUI ? 0f : 1f;
    }
    public void Interact(Interactor interactor)
    {
        toggleUI();
        //Time.timeScale = 0f; // Pause the game when the computer is interacted with
        passwordUI.SetActive(true); // Show the password UI when the computer is interacted with
    }
}
