using TMPro;
using UnityEngine;

public class ComputerPuzzle : MonoBehaviour
{
    private const string correctPassword = "MICKY";
    public GameObject commDoor; // Reference to the communication room door GameObject
    public GameObject passwordUI;
    public TMP_InputField passwordInput;
    public Computer computer; // Reference to the Computer script
    private bool isUI = false; //true if the password UI is currently active, false otherwise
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
        //bc.enabled = true; // Re-enable the BoxCollider to allow further interactions
        computer.gameObject.SetActive(true); // Re-enable the computer object for further interactions
    }

    void openCommRoomDoor() => commDoor.SetActive(false); // Deactivate the communication room door to "open" 

    private void LateUpdate()
    {
        if (isUI)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void toggleUI()
    {
        isUI = !isUI;

        if (isUI)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Time.timeScale = 1f;
        }

        Time.timeScale = isUI ? 0f : 1f;
        passwordUI.SetActive(isUI);
    }
}
