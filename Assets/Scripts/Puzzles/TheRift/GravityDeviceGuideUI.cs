using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>One pauseable modal for the device controls and the Level 1 walkthrough.</summary>
public sealed class GravityDeviceGuideUI : MonoBehaviour
{
    private const string TutorialSeenKey = "Trapped3.Level1.GravityDeviceTutorial.v1";
    private const float WalkthroughViewportHeight = 610f;
    private const float WalkthroughContentHeight = 1080f;

    private Canvas canvas;
    private RectTransform shortcut;
    private RectTransform walkthroughShortcut;
    private RectTransform panel;
    private RectTransform walkthroughPanel;
    private RectTransform closeButton;
    private RectTransform walkthroughCloseButton;
    private RectTransform walkthroughViewport;
    private RectTransform walkthroughBodyRect;
    private Text closeButtonText;
    private Text panelTitle;
    private Text panelSubtitle;
    private GravityDeviceController device;
    private PlayerInputHandler input;
    private bool open;
    private bool walkthroughOpen;
    private bool showingFirstPickupTutorial;
    private float savedScale = 1f;
    private float walkthroughScroll;
    private CursorLockMode savedCursorLock = CursorLockMode.Locked;
    private bool savedCursorVisible;
    private bool pausedByGuide;

    public void Initialize(Canvas targetCanvas, RectTransform guideShortcut, RectTransform helpShortcut, Font font)
    {
        if (canvas != null) return;
        canvas = targetCanvas;
        shortcut = guideShortcut;
        walkthroughShortcut = helpShortcut;
        device = FindAnyObjectByType<GravityDeviceController>();
        input = FindAnyObjectByType<PlayerInputHandler>();
        BuildPanels(font);
        panel.gameObject.SetActive(false);
        walkthroughPanel.gameObject.SetActive(false);
        if (shortcut != null) shortcut.gameObject.SetActive(false);
        GravityDevicePickup.DeviceAcquired += OnDeviceAcquired;
    }

    private void OnDestroy() => GravityDevicePickup.DeviceAcquired -= OnDeviceAcquired;

    private void OnDeviceAcquired(GravityDeviceController acquiredDevice)
    {
        if (acquiredDevice == null) return;
        if (device == null) device = acquiredDevice;
        if (acquiredDevice != device) return;
        GetComponent<GravityCalibrationHUD>()?.HandleDeviceAcquired();
        if (PlayerPrefs.GetInt(TutorialSeenKey, 0) == 0) Open(firstPickupTutorial: true);
    }

    private void Update()
    {
        if (device == null) device = FindAnyObjectByType<GravityDeviceController>();
        if (input == null) input = FindAnyObjectByType<PlayerInputHandler>();

        bool unlocked = device != null && device.IsUnlocked;
        if (shortcut != null) shortcut.gameObject.SetActive(unlocked && !open);
        if (walkthroughShortcut != null) walkthroughShortcut.gameObject.SetActive(!open);

        // H is an action owned by PlayerInputHandler, alongside E/F/G/Z/X.
        if (input != null && input.GuidePressed)
        {
            if (open) Close();
            else if (unlocked) Open();
            return;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Vector2 pointer = Mouse.current.position.ReadValue();
            if (!open && unlocked && Contains(shortcut, pointer))
            {
                Open();
                return;
            }
            if (!open && Contains(walkthroughShortcut, pointer))
            {
                Open(walkthrough: true);
                return;
            }
            if (open && !walkthroughOpen && Contains(closeButton, pointer))
            {
                Close();
                return;
            }
            if (open && walkthroughOpen && Contains(walkthroughCloseButton, pointer))
            {
                Close();
                return;
            }
        }

        if (!open) return;
        if (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
        {
            Close();
            return;
        }

        if (walkthroughOpen && Mouse.current != null && walkthroughViewport != null)
        {
            float wheel = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > .01f)
            {
                float steps = Mathf.Abs(wheel) > 10f ? wheel / 120f : wheel;
                float maxScroll = Mathf.Max(0f, WalkthroughContentHeight - WalkthroughViewportHeight);
                walkthroughScroll = Mathf.Clamp(walkthroughScroll - steps * 42f, 0f, maxScroll);
                walkthroughBodyRect.anchoredPosition = new Vector2(0f, -walkthroughScroll);
            }
        }
    }

    private void BuildPanels(Font font)
    {
        GameObject controlsRoot = new GameObject("Gravity Device Controls", typeof(RectTransform), typeof(Image));
        controlsRoot.transform.SetParent(canvas.transform, false);
        panel = controlsRoot.GetComponent<RectTransform>();
        ConfigureModalPanel(panel, controlsRoot.GetComponent<Image>(), new Vector2(780f, 640f));
        panelTitle = AddLabel(controlsRoot.transform, font, "GRAVITY DEVICE", 29, new Vector2(0, 270), new Vector2(700, 44), new Color(.55f, .88f, .89f), TextAnchor.MiddleCenter);
        panelSubtitle = AddLabel(controlsRoot.transform, font, "Use the device to change how the world supports you.", 17, new Vector2(0, 229), new Vector2(700, 30), new Color(.78f, .84f, .85f), TextAnchor.MiddleCenter);

        AddControl(controlsRoot.transform, font, "F", "VERTICAL GRAVITY", "Toggle between floor and ceiling gravity.", new Vector2(-170, 125));
        AddControl(controlsRoot.transform, font, "G", "GRAVITY AXIS INVERSION", "Reverse the direction of your current gravity axis.", new Vector2(170, 125));
        AddControl(controlsRoot.transform, font, "Z", "TOWARD CONTROLLER-LEFT", "Pull gravity toward your left side.", new Vector2(-170, 10));
        AddControl(controlsRoot.transform, font, "X", "TOWARD CONTROLLER-RIGHT", "Pull gravity toward your right side.", new Vector2(170, 10));
        AddControl(controlsRoot.transform, font, "H", "GUIDE TOGGLE", "Open or close this controls reference.", new Vector2(0, -105));
        AddLabel(controlsRoot.transform, font, "W A S D  MOVE     SPACE  JUMP     E  INTERACT", 15, new Vector2(0, -186), new Vector2(700, 26), new Color(.69f, .77f, .78f), TextAnchor.MiddleCenter);
        closeButton = MakeButton(controlsRoot.transform, font, "CONTINUE", new Vector2(190, 46));
        closeButtonText = closeButton.GetComponentInChildren<Text>();
        PlaceAtBottom(closeButton, -270);

        BuildWalkthroughPanel(font);
    }

    private void BuildWalkthroughPanel(Font font)
    {
        GameObject root = new GameObject("Level 1 Walkthrough", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(canvas.transform, false);
        walkthroughPanel = root.GetComponent<RectTransform>();
        ConfigureModalPanel(walkthroughPanel, root.GetComponent<Image>(), new Vector2(860f, 820f));
        AddLabel(root.transform, font, "LEVEL 1 WALKTHROUGH", 28, new Vector2(0, 365), new Vector2(790, 42), new Color(.55f, .88f, .89f), TextAnchor.MiddleCenter);
        AddLabel(root.transform, font, "Restore the reactor, activate the ceiling pressure switch, then reach the exit.", 16, new Vector2(0, 329), new Vector2(790, 28), new Color(.78f, .84f, .85f), TextAnchor.MiddleCenter);

        GameObject viewportObject = new GameObject("Walkthrough text viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewportObject.transform.SetParent(root.transform, false);
        walkthroughViewport = viewportObject.GetComponent<RectTransform>();
        walkthroughViewport.anchorMin = walkthroughViewport.anchorMax = new Vector2(.5f, .5f);
        walkthroughViewport.pivot = new Vector2(.5f, .5f);
        walkthroughViewport.anchoredPosition = new Vector2(0, -5);
        walkthroughViewport.sizeDelta = new Vector2(800, WalkthroughViewportHeight);
        viewportObject.GetComponent<Image>().color = new Color(.01f, .018f, .022f, .38f);

        Text body = AddLabel(viewportObject.transform, font, WalkthroughCopy(), 16, Vector2.zero,
            new Vector2(760, WalkthroughContentHeight), new Color(.88f, .92f, .92f), TextAnchor.UpperLeft);
        body.lineSpacing = 1.05f;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;
        walkthroughBodyRect = body.rectTransform;
        walkthroughBodyRect.anchorMin = new Vector2(0, 1);
        walkthroughBodyRect.anchorMax = new Vector2(1, 1);
        walkthroughBodyRect.pivot = new Vector2(.5f, 1);
        walkthroughBodyRect.anchoredPosition = Vector2.zero;
        walkthroughBodyRect.sizeDelta = new Vector2(-24, WalkthroughContentHeight);

        AddLabel(root.transform, font, "SCROLL THE GUIDE  •  MOUSE WHEEL", 13, new Vector2(0, -331), new Vector2(700, 22), new Color(.63f, .75f, .77f), TextAnchor.MiddleCenter);
        walkthroughCloseButton = MakeButton(root.transform, font, "CLOSE WALKTHROUGH", new Vector2(230, 46));
        PlaceAtBottom(walkthroughCloseButton, -374);
    }

    private static string WalkthroughCopy()
    {
        return "OVERVIEW\n" +
            "The reactor uses a moving ballast to swing a conductive bridge into two power contacts. Gravity changes move the ballast; the bridge and reactor respond to its motion.\n\n" +
            "STAGE 1  •  ACQUIRE THE GRAVITY DEVICE\n" +
            "Follow the entry route to the cyan-lit pedestal near the middle of the lab. Walk into the floating device to pick it up. The pickup unlocks the gravity controls and opens the first-use briefing.\n\n" +
            "STAGE 2  •  UNDERSTAND GRAVITY\n" +
            "F toggles vertical gravity between the floor and ceiling. G reverses the current gravity direction. Z pulls gravity toward controller-left; X pulls it toward controller-right. Your movement frame follows the selected gravity, so use the ceiling route while inverted.\n\n" +
            "STAGE 3  •  RESTART THE REACTOR\n" +
            "1. Find the ballast brake on the left side of the reactor machinery. Look at it until the E prompt appears, then press E to release the brake.\n" +
            "2. Press F to pull the ballast upward. Watch it travel along the guide rail.\n" +
            "3. Wait for the cable to tension and for the ballast to seat in the upper catch.\n" +
            "4. While gravity is inverted, reach the transfer bridge latch on the right side of the machinery. Look at it and press E.\n" +
            "5. Press F to restore floor gravity. The ballast drops and the bridge swings down. Wait until both ends touch their bus shoes and the reactor reports online.\n" +
            "After releasing the brake, if the mechanism is out of position, use the RESET pedestal beside it and press E. This returns the ballast and bridge to their starting positions; release the brake again to retry.\n\n" +
            "STAGE 4  •  REACH THE CEILING SWITCH\n" +
            "The reactor must be online first. Continue through the reactor gate after it lowers and follow the cyan route markers toward the ceiling walkway.\n\n" +
            "STAGE 5  •  ACTIVATE THE CEILING PRESSURE SWITCH\n" +
            "Use F to invert vertical gravity, then follow the overhead platforms to the marked pressure switch in the final room. Stand on its trigger while inverted. It activates automatically; no E press is required. The exit door opens after the switch completes its short opening animation.\n\n" +
            "STAGE 6  •  FINISH THE LEVEL\n" +
            "Press F to return to floor gravity, then follow the open doorway and walk through the exit route to the level completion trigger.\n\n" +
            "COMMON HINTS\n" +
            "• The E prompt appears only while you are looking at an available control from close range.\n" +
            "• If the ballast does not rise, check that the brake is released and gravity is inverted.\n" +
            "• The bridge latch is only available after the ballast reaches the upper catch.\n" +
            "• The ceiling switch only activates while your gravity is inverted. If it does not trigger, step fully onto its marked pad.\n" +
            "• Press H to close or reopen the Gravity Device controls guide. Press Esc to release the mouse before clicking the visible HUD buttons.";
    }

    private static void ConfigureModalPanel(RectTransform rect, Image image, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        image.color = new Color(.018f, .03f, .038f, .98f);
    }

    private void Open(bool firstPickupTutorial = false, bool walkthrough = false)
    {
        if (open || panel == null) return;
        open = true;
        walkthroughOpen = walkthrough;
        showingFirstPickupTutorial = firstPickupTutorial;
        GetComponent<GravityCalibrationHUD>()?.SetGuideOpen(true);

        panel.gameObject.SetActive(!walkthrough);
        walkthroughPanel.gameObject.SetActive(walkthrough);
        if (!walkthrough)
        {
            if (panelTitle != null) panelTitle.text = firstPickupTutorial ? "GRAVITY DEVICE ONLINE" : "GRAVITY DEVICE CONTROLS";
            if (panelSubtitle != null) panelSubtitle.text = firstPickupTutorial
                ? "First-use briefing. Press H later to reopen this control guide."
                : "Choose a gravity direction to change how the room supports you.";
            if (closeButtonText != null) closeButtonText.text = firstPickupTutorial ? "CONTINUE" : "CLOSE  [H]";
        }
        else
        {
            walkthroughScroll = 0f;
            walkthroughBodyRect.anchoredPosition = Vector2.zero;
        }

        GameManager manager = GameManager.Instance;
        if (manager != null)
        {
            pausedByGuide = !manager.IsPaused;
            manager.PauseGame(false);
        }
        else
        {
            savedScale = Time.timeScale;
            savedCursorLock = Cursor.lockState;
            savedCursorVisible = Cursor.visible;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            pausedByGuide = true;
        }
    }

    private void Close()
    {
        if (!open) return;
        open = false;
        walkthroughOpen = false;
        panel.gameObject.SetActive(false);
        walkthroughPanel.gameObject.SetActive(false);
        if (showingFirstPickupTutorial)
        {
            PlayerPrefs.SetInt(TutorialSeenKey, 1);
            PlayerPrefs.Save();
        }
        showingFirstPickupTutorial = false;
        GetComponent<GravityCalibrationHUD>()?.SetGuideOpen(false);
        if (pausedByGuide)
        {
            GameManager manager = GameManager.Instance;
            if (manager != null) manager.ResumeGame();
            else
            {
                Time.timeScale = savedScale;
                Cursor.lockState = savedCursorLock;
                Cursor.visible = savedCursorVisible;
            }
        }
        pausedByGuide = false;
    }

    private static void AddControl(Transform parent, Font font, string key, string title, string body, Vector2 position)
    {
        GameObject row = new GameObject("Control " + key, typeof(RectTransform), typeof(Image));
        row.transform.SetParent(parent, false);
        RectTransform r = row.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
        r.pivot = new Vector2(.5f, .5f);
        r.anchoredPosition = position;
        r.sizeDelta = new Vector2(315, 96);
        row.GetComponent<Image>().color = new Color(.055f, .075f, .08f, .96f);
        Text keyLabel = AddLabel(row.transform, font, key, 28, new Vector2(-112, 0), new Vector2(62, 68), new Color(.57f, .84f, .85f), TextAnchor.MiddleCenter);
        keyLabel.fontStyle = FontStyle.Bold;
        AddLabel(row.transform, font, title, 15, new Vector2(38, 20), new Vector2(210, 30), new Color(.84f, .9f, .91f), TextAnchor.MiddleLeft);
        AddLabel(row.transform, font, body, 14, new Vector2(38, -15), new Vector2(210, 46), new Color(.74f, .81f, .82f), TextAnchor.UpperLeft);
    }

    private static RectTransform MakeButton(Transform parent, Font font, string label, Vector2 size)
    {
        GameObject go = new GameObject(label, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(.065f, .11f, .12f, .98f);
        Text text = AddLabel(go.transform, font, label, 15, Vector2.zero, new Vector2(size.x - 8, size.y - 4), new Color(.8f, .93f, .93f), TextAnchor.MiddleCenter);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(4, 2);
        text.rectTransform.offsetMax = new Vector2(-4, -2);
        return rect;
    }

    private static void PlaceAtBottom(RectTransform rect, float y)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(0, y);
    }

    private static bool Contains(RectTransform rect, Vector2 screen) =>
        rect != null && rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rect, screen, null);

    private static Text AddLabel(Transform parent, Font font, string value, int size, Vector2 position, Vector2 dimensions, Color color, TextAnchor alignment)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
        Text text = go.GetComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false;
        return text;
    }
}
