using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Manages the Photo Controls tutorial popup in Maze_Test2 1, reusing PopUpNotificationManager
/// for initial trigger display, TAB open/close toggling, cursor/input management, and gameplay hint.
/// </summary>
public class PhotoControlsTutorial : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Inactive redesigned tutorial popup template instantiated via PopUpNotificationManager.")]
    [SerializeField] private GameObject tutorialTemplate;

    [Tooltip("Small gameplay HUD hint (e.g. 'TAB - Controls') shown while no popup is open.")]
    [SerializeField] private GameObject controlsHintObject;

    [SerializeField] private PlayerInputHandler inputHandler;

    private GameObject activePopUp;
    private bool hasPriorLookState;
    private bool priorLookInputEnabled = true;

    public bool IsTutorialOpen => activePopUp != null;

    private void Awake()
    {
        if (inputHandler == null)
            inputHandler = FindFirstObjectByType<PlayerInputHandler>();

        if (tutorialTemplate != null && tutorialTemplate.activeSelf)
            tutorialTemplate.SetActive(false);

        UpdateHintVisibility();
    }

    private void Update()
    {
        UpdateHintVisibility();
        if (activePopUp != null)
            FitPopUpToCanvas(activePopUp);

        if (Keyboard.current == null || !Keyboard.current.tabKey.wasPressedThisFrame)
            return;

        if (activePopUp != null)
        {
            CloseTutorial();
            return;
        }

        if (PopUpNotificationManager.Instance == null || PopUpNotificationManager.Instance.IsPopUpOpen)
            return;

        if (GameManager.Instance != null && GameManager.Instance.IsPaused)
            return;

        OpenTutorial();
    }

    private void OnDestroy()
    {
        RestoreLookInputIfSaved();
    }

    /// <summary>
    /// Called by ShowTutorialOnTrigger when the player enters the starting tutorial trigger.
    /// </summary>
    public void OpenFromTrigger()
    {
        OpenTutorial();
    }

    /// <summary>
    /// Opens the Photo Controls tutorial popup through PopUpNotificationManager.
    /// </summary>
    public void OpenTutorial()
    {
        if (activePopUp != null || tutorialTemplate == null || PopUpNotificationManager.Instance == null)
            return;

        if (PopUpNotificationManager.Instance.IsPopUpOpen)
            return;

        if (inputHandler == null)
            inputHandler = FindFirstObjectByType<PlayerInputHandler>();

        if (inputHandler != null && !hasPriorLookState)
        {
            priorLookInputEnabled = inputHandler.SetLookEnabled(false);
            hasPriorLookState = true;
        }

        activePopUp = PopUpNotificationManager.Instance.ShowPopUp(
            null,
            null,
            UIAnimationType.Fade,
            onClosed: HandleTutorialClosed,
            buttonText: "Got it",
            template: tutorialTemplate,
            onSetup: popUp =>
            {
                popUp.SetActive(true);
                FitPopUpToCanvas(popUp);
                Button closeButton = popUp.GetComponentInChildren<Button>(true);
                if (closeButton != null)
                    closeButton.interactable = true;
            });

        UpdateHintVisibility();
    }

    /// <summary>
    /// Closes the currently open Photo Controls tutorial popup via PopUpNotificationManager.
    /// </summary>
    public void CloseTutorial()
    {
        if (activePopUp == null || PopUpNotificationManager.Instance == null)
            return;

        GameObject popUpToClose = activePopUp;
        activePopUp = null;

        Button closeButton = popUpToClose.GetComponentInChildren<Button>(true);
        if (closeButton != null)
            closeButton.interactable = false;

        PopUpNotificationManager.Instance.ClosePopUp(popUpToClose);
        UpdateHintVisibility();
    }

    private void HandleTutorialClosed()
    {
        activePopUp = null;
        RestoreLookInputIfSaved();
        UpdateHintVisibility();
    }

    private void RestoreLookInputIfSaved()
    {
        if (!hasPriorLookState)
            return;

        if (inputHandler != null)
            inputHandler.SetLookEnabled(priorLookInputEnabled);

        hasPriorLookState = false;
    }

    private void UpdateHintVisibility()
    {
        if (controlsHintObject == null)
            return;

        bool popUpOpen = activePopUp != null ||
                         (PopUpNotificationManager.Instance != null && PopUpNotificationManager.Instance.IsPopUpOpen);
        bool paused = GameManager.Instance != null && GameManager.Instance.IsPaused;

        bool shouldShow = !popUpOpen && !paused;
        if (controlsHintObject.activeSelf != shouldShow)
            controlsHintObject.SetActive(shouldShow);
    }

    private static void FitPopUpToCanvas(GameObject popUp)
    {
        if (popUp == null)
            return;

        RectTransform canvasRect = popUp.transform.parent as RectTransform;
        RectTransform cardBorder = popUp.transform.Find("CardBorder") as RectTransform;
        if (canvasRect == null || cardBorder == null)
            return;

        Vector2 available = canvasRect.rect.size;
        Vector2 cardSize = cardBorder.rect.size;
        if (available.x <= 0f || available.y <= 0f || cardSize.x <= 0f || cardSize.y <= 0f)
            return;

        float scaleX = (available.x * 0.90f) / cardSize.x;
        float scaleY = (available.y * 0.86f) / cardSize.y;
        float fitScale = Mathf.Min(1f, Mathf.Min(scaleX, scaleY));
        cardBorder.localScale = new Vector3(fitScale, fitScale, 1f);
    }
}
