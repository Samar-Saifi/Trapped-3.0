using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    private const string MainMenuResourcePath = "MainMenu";
    
    [Header("Player & Respawn")]
    [Tooltip("Auto-found in the active scene if left empty.")]
    [SerializeField] private FirstPersonController playerController;

    [Header("Pause & Menu")]
    [SerializeField] private bool togglePauseWithEscape = true;
    [SerializeField] private bool unlockCursorOnPause = true;
    [SerializeField] private bool pauseAudioOnPause = false;
    [SerializeField] private bool pauseOnLevelComplete = true;
    [SerializeField] private bool pauseOnGameOver = true;

    [Tooltip("Canvas used when the MainMenu prefab does not include its own Canvas.")]
    [SerializeField] private Canvas uiCanvas;

    public bool IsPaused { get; private set; }
    public bool IsPauseMenuVisible => mainMenuInstance != null && mainMenuInstance.activeSelf;
    public bool IsGameOver { get; private set; }
    public string LastGameOverReason { get; private set; }

    public int Score { get; private set; }
    public Vector3 CurrentCheckpointPosition => hasCheckpoint ? checkpointPosition : spawnPosition;

    public event Action<bool> GamePaused;
    public event Action GameResumed;
    public event Action<int> ScoreChanged;
    public event Action<Vector3> CheckpointAdded;
    public event Action<Vector3> PlayerRespawned;
    public event Action LevelCompleted;
    public event Action<string> GameOverTriggered;

    private GameObject mainMenuPrefab;
    private GameObject mainMenuInstance;
    private float timeScaleBeforePause = 1f;
    private bool wasAudioPaused;

    private Vector3 spawnPosition;
    private Vector3 spawnForward = Vector3.forward;
    private Vector3 spawnUp = Vector3.up;

    private bool hasCheckpoint;
    private Vector3 checkpointPosition;
    private Vector3 checkpointForward = Vector3.forward;
    private Vector3 checkpointUp = Vector3.up;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        
        DontDestroyOnLoad(gameObject);

        mainMenuPrefab = Resources.Load<GameObject>(MainMenuResourcePath);
        if (mainMenuPrefab == null)
            Debug.LogWarning($"[GameManager] MainMenu prefab not found at Resources/{MainMenuResourcePath}.");

        CachePlayerAndSpawn();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            if (IsPaused)
            {
                Time.timeScale = timeScaleBeforePause > 0f ? timeScaleBeforePause : 1f;
                if (pauseAudioOnPause)
                    AudioListener.pause = wasAudioPaused;
            }

            Instance = null;
        }
    }

    private void Update()
    {
        if (!togglePauseWithEscape || IsGameOver) return;

        // if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            // TogglePause(showPauseMenu: true);
    }

    private void LateUpdate()
    {
        if (IsPaused && unlockCursorOnPause)
            SetCursorUnlocked(true);
    }
    
    public void PauseGame(bool showPauseMenu = false)
    {
        bool alreadyPaused = IsPaused;

        if (!alreadyPaused)
        {
            timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            IsPaused = true;

            if (pauseAudioOnPause)
            {
                wasAudioPaused = AudioListener.pause;
                AudioListener.pause = true;
            }

            if (unlockCursorOnPause)
                SetCursorUnlocked(true);
        }

        if (showPauseMenu)
            ShowPauseMenu();

        if (!alreadyPaused)
            GamePaused?.Invoke(showPauseMenu);
    }

    public void ResumeGame()
    {
        if (!IsPaused) return;

        HidePauseMenu();

        Time.timeScale = timeScaleBeforePause > 0f ? timeScaleBeforePause : 1f;
        IsPaused = false;

        if (pauseAudioOnPause)
            AudioListener.pause = wasAudioPaused;

        if (unlockCursorOnPause)
            SetCursorUnlocked(false);

        GameResumed?.Invoke();
    }

    public void TogglePause(bool showPauseMenu = true)
    {
        if (IsPaused)
            ResumeGame();
        else
            PauseGame(showPauseMenu);
    }

    public void AddCheckpoint(Transform checkpoint)
    {
        if (checkpoint == null)
        {
            Debug.LogWarning("[GameManager] AddCheckpoint called with a null Transform.");
            return;
        }

        AddCheckpoint(checkpoint.position, checkpoint.forward, checkpoint.up);
    }

    public void AddCheckpoint(Vector3 position)
    {
        Vector3 fwd = playerController != null ? playerController.Facing : spawnForward;
        Vector3 up = playerController != null ? playerController.Up : spawnUp;
        AddCheckpoint(position, fwd, up);
    }

    public void AddCheckpoint(Vector3 position, Vector3 forward, Vector3 up)
    {
        hasCheckpoint = true;
        checkpointPosition = position;
        checkpointUp = up.sqrMagnitude > 1e-6f ? up.normalized : Vector3.up;

        Vector3 projectedForward = Vector3.ProjectOnPlane(forward, checkpointUp);
        checkpointForward = projectedForward.sqrMagnitude > 1e-6f
            ? projectedForward.normalized
            : Vector3.ProjectOnPlane(Vector3.forward, checkpointUp).normalized;
        if (checkpointForward.sqrMagnitude < 1e-6f)
            checkpointForward = Vector3.forward;

        CheckpointAdded?.Invoke(checkpointPosition);
    }

    public void Respawn()
    {
        if (playerController == null)
            playerController = FindFirstObjectByType<FirstPersonController>();

        if (playerController == null)
        {
            Debug.LogError("[GameManager] Cannot respawn: no FirstPersonController found in the scene.");
            return;
        }

        IsGameOver = false;
        LastGameOverReason = null;

        if (IsPaused) ResumeGame();

        Vector3 targetPos = hasCheckpoint ? checkpointPosition : spawnPosition;
        Vector3 targetForward = hasCheckpoint ? checkpointForward : spawnForward;
        Vector3 targetUp = hasCheckpoint ? checkpointUp : spawnUp;

        playerController.BeginScriptedMove();
        playerController.State = PlayerState.Normal;
        playerController.transform.position = targetPos;
        playerController.SetFeetPosition(targetPos);
        Physics.SyncTransforms();
        playerController.EndScriptedMove(Vector3.zero);

        if (Vector3.Dot(playerController.Up, targetUp) < 0.999f && playerController.CanFlipGravity)
            playerController.SetGravityUp(targetUp);

        Vector3 flatTargetForward = Vector3.ProjectOnPlane(targetForward, playerController.Up);
        if (flatTargetForward.sqrMagnitude > 1e-4f)
        {
            float yawDelta = Vector3.SignedAngle(playerController.Facing, flatTargetForward.normalized, playerController.Up);
            if (Mathf.Abs(yawDelta) > 0.01f)
                playerController.AddYaw(yawDelta);
        }

        PlayerRespawned?.Invoke(targetPos);
    }

    public void AddScore(int amount)
    {
        if (amount == 0) return;

        Score = Mathf.Max(0, Score + amount);
        ScoreChanged?.Invoke(Score);
    }
    
    public void CompleteLevel()
    {
        if (IsGameOver) return;
        LevelCompleted?.Invoke();
    }

    public void GameOver(string reason = null)
    {
        if (IsGameOver) return;

        IsGameOver = true;
        LastGameOverReason = reason;
        GameOverTriggered?.Invoke(reason);
    }

    private void ShowPauseMenu()
    {
        if (mainMenuInstance == null)
        {
            if (mainMenuPrefab == null)
                mainMenuPrefab = Resources.Load<GameObject>(MainMenuResourcePath);

            if (mainMenuPrefab == null)
            {
                Debug.LogError($"[GameManager] Cannot display pause menu: missing prefab at Resources/{MainMenuResourcePath}.");
                return;
            }

            if (uiCanvas == null)
                    uiCanvas = FindFirstObjectByType<Canvas>();

            if (uiCanvas == null)
            {
                Debug.LogError("[GameManager] Cannot display pause menu: MainMenu prefab has no Canvas and no Canvas was found in the scene.");
                return;
            }

            mainMenuInstance = Instantiate(mainMenuPrefab, uiCanvas.transform, false);
            mainMenuInstance.transform.SetAsLastSibling();
        }
        else if (uiCanvas != null && mainMenuInstance.transform.parent == uiCanvas.transform)
        {
            mainMenuInstance.transform.SetAsLastSibling();
        }

        mainMenuInstance.SetActive(true);
    }

    private void HidePauseMenu()
    {
        if (mainMenuInstance != null)
            mainMenuInstance.SetActive(false);
        SetCursorUnlocked(false);
    }

    private void CachePlayerAndSpawn()
    {
        if (playerController == null)
            playerController = FindFirstObjectByType<FirstPersonController>();

        if (playerController != null)
        {
            spawnPosition = playerController.FeetPosition;
            spawnForward = playerController.Facing;
            spawnUp = playerController.Up;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        uiCanvas = null;
        playerController = null;
        hasCheckpoint = false;
        IsGameOver = false;
        LastGameOverReason = null;
        
        if (IsPaused)
            ResumeGame();

        CachePlayerAndSpawn();
    }

    public Canvas GetCanvas()
    {
        return uiCanvas;
    }
    
    public FirstPersonController GetFirstPersonController(){ return playerController; }

    private static void SetCursorUnlocked(bool unlocked)
    {
        Cursor.lockState = unlocked ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = unlocked;
    }
}
