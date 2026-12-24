using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    [Header("Inputs")]
    [SerializeField] private TMP_InputField teamNameInput;
    [SerializeField] private TMP_InputField teamIdInput;
    [SerializeField] private Button startButton;
    [SerializeField] private TMP_Text statusText;

    [Header("Navigation")]
    [SerializeField] private string nextSceneName = "Maze";
    [SerializeField] private bool loadSceneOnSubmit = true;

    [Header("Database Logging")]
    [SerializeField] private bool logSessionStartedTimestamp = true;
    [SerializeField] private string sessionStartedColumn = "SessionStarted";

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (startButton != null)
            startButton.onClick.AddListener(OnStartClicked);

        if (statusText != null)
            statusText.text = string.Empty;
    }

    private void OnDestroy()
    {
        if (startButton != null)
            startButton.onClick.RemoveListener(OnStartClicked);
    }

    public void OnStartClicked()
    {
        string teamName = teamNameInput != null ? teamNameInput.text.Trim() : string.Empty;
        string teamId = teamIdInput != null ? teamIdInput.text.Trim() : string.Empty;

        if (string.IsNullOrEmpty(teamName))
        {
            SetStatus("Please enter a Team Name.");
            teamNameInput?.Select();
            return;
        }

        if (string.IsNullOrEmpty(teamId))
        {
            SetStatus("Please enter a Team ID.");
            teamIdInput?.Select();
            return;
        }

        if (DatabaseManager.Instance != null)
        {
            DatabaseManager.Instance.StartSession(teamId, teamName);

            if (logSessionStartedTimestamp && !string.IsNullOrWhiteSpace(sessionStartedColumn))
                DatabaseManager.Instance.LogEntry(sessionStartedColumn, true);

            SetStatus("Team registered. Starting...");
        }
        else
        {
            Debug.LogWarning("[MainMenuUI] No DatabaseManager found in scene. Skipping Google Sheets log.");
            SetStatus("DatabaseManager missing — starting anyway...");
        }

        if (loadSceneOnSubmit && !string.IsNullOrWhiteSpace(nextSceneName))
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(nextSceneName);
        }
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }
}

