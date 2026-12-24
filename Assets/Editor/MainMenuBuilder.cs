using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MainMenuBuilder
{
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";

    [MenuItem("Trapped/Build MainMenu UI")]
    public static void BuildMainMenuUI()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // Preserve existing DatabaseManager (so your pasted webAppUrl isn't wiped)
        if (Object.FindFirstObjectByType<DatabaseManager>() == null)
        {
            var dbGo = new GameObject("DatabaseManager");
            dbGo.AddComponent<DatabaseManager>();
        }

        // Ensure EventSystem uses the new Input System module
        EventSystem es = Object.FindFirstObjectByType<EventSystem>();
        if (es == null)
        {
            var esGo = new GameObject("EventSystem");
            es = esGo.AddComponent<EventSystem>();
        }
        var oldModule = es.GetComponent<StandaloneInputModule>();
        if (oldModule != null) Object.DestroyImmediate(oldModule);
        if (es.GetComponent<InputSystemUIInputModule>() == null)
            es.gameObject.AddComponent<InputSystemUIInputModule>();

        // Recreate MainMenuCanvas cleanly
        GameObject oldCanvas = GameObject.Find("MainMenuCanvas");
        if (oldCanvas != null) Object.DestroyImmediate(oldCanvas);

        Color navyDark = Hex("#07182E");
        Color navyCard = Hex("#0B2545");
        Color inputBg = Hex("#12345E");
        Color accent = Hex("#FF4F1F");
        Color textLight = new Color(0.95f, 0.96f, 0.98f, 1f);
        Color textMuted = new Color(0.68f, 0.75f, 0.85f, 1f);

        // Canvas
        var canvasGo = new GameObject("MainMenuCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // Fullscreen Background
        var bg = CreateImage("Background", canvasGo.transform, navyDark);
        StretchFull(bg.rectTransform);

        // Center Card
        var card = CreateImage("MenuCard", bg.transform, navyCard);
        SetCentered(card.rectTransform, new Vector2(560f, 520f), Vector2.zero);

        // Accent Top Bar
        var bar = CreateImage("AccentBar", card.transform, accent);
        bar.rectTransform.anchorMin = new Vector2(0f, 1f);
        bar.rectTransform.anchorMax = new Vector2(1f, 1f);
        bar.rectTransform.pivot = new Vector2(0.5f, 1f);
        bar.rectTransform.anchoredPosition = Vector2.zero;
        bar.rectTransform.sizeDelta = new Vector2(0f, 6f);

        // Title & Subtitle
        var title = CreateTMP("Title", card.transform, "TRAPPED", 52, FontStyles.Bold, textLight);
        SetCentered(title.rectTransform, new Vector2(480f, 70f), new Vector2(0f, 180f));

        var subtitle = CreateTMP("Subtitle", card.transform, "Enter your team details to begin", 20, FontStyles.Normal, textMuted);
        SetCentered(subtitle.rectTransform, new Vector2(480f, 36f), new Vector2(0f, 130f));

        // Team Name
        var nameLabel = CreateTMP("TeamNameLabel", card.transform, "TEAM NAME", 16, FontStyles.Bold, textMuted, TextAlignmentOptions.Left);
        SetCentered(nameLabel.rectTransform, new Vector2(440f, 26f), new Vector2(0f, 74f));
        TMP_InputField teamNameInput = CreateInputField("TeamNameInput", card.transform, "e.g. Shadow Foxes", inputBg, textLight, textMuted, new Vector2(0f, 32f));

        // Team ID
        var idLabel = CreateTMP("TeamIdLabel", card.transform, "TEAM ID", 16, FontStyles.Bold, textMuted, TextAlignmentOptions.Left);
        SetCentered(idLabel.rectTransform, new Vector2(440f, 26f), new Vector2(0f, -34f));
        TMP_InputField teamIdInput = CreateInputField("TeamIdInput", card.transform, "e.g. TEAM-01", inputBg, textLight, textMuted, new Vector2(0f, -76f));

        // Status / Validation Text
        var statusText = CreateTMP("StatusText", card.transform, "", 16, FontStyles.Normal, Hex("#FFB59A"));
        SetCentered(statusText.rectTransform, new Vector2(440f, 28f), new Vector2(0f, -132f));

        // Start Button
        Button startButton = CreateButton("StartButton", card.transform, "START", accent, textLight, new Vector2(0f, -186f), new Vector2(440f, 58f));

        // Attach and wire MainMenuUI
        var menuUi = canvasGo.AddComponent<MainMenuUI>();
        var so = new SerializedObject(menuUi);
        so.FindProperty("teamNameInput").objectReferenceValue = teamNameInput;
        so.FindProperty("teamIdInput").objectReferenceValue = teamIdInput;
        so.FindProperty("startButton").objectReferenceValue = startButton;
        so.FindProperty("statusText").objectReferenceValue = statusText;
        so.FindProperty("nextSceneName").stringValue = "ViewFinderMaze";
        so.ApplyModifiedPropertiesWithoutUndo();

        // Ensure MainMenu is in Build Settings
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == ScenePath))
        {
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        Debug.Log("[MainMenuBuilder] Built MainMenu UI Canvas in Assets/Scenes/MainMenu.unity.");
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    private static TMP_Text CreateTMP(string name, Transform parent, string text, int size, FontStyles style, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        return tmp;
    }

    private static TMP_InputField CreateInputField(string name, Transform parent, string placeholderText, Color bgColor, Color textColor, Color placeholderColor, Vector2 pos)
    {
        var bg = CreateImage(name, parent, bgColor);
        SetCentered(bg.rectTransform, new Vector2(440f, 52f), pos);

        var textArea = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        textArea.transform.SetParent(bg.transform, false);
        var taRect = textArea.GetComponent<RectTransform>();
        taRect.anchorMin = Vector2.zero;
        taRect.anchorMax = Vector2.one;
        taRect.offsetMin = new Vector2(16f, 6f);
        taRect.offsetMax = new Vector2(-16f, -6f);

        var placeholder = CreateTMP("Placeholder", textArea.transform, placeholderText, 20, FontStyles.Italic, placeholderColor, TextAlignmentOptions.MidlineLeft);
        StretchFull(placeholder.rectTransform);

        var text = CreateTMP("Text", textArea.transform, "", 20, FontStyles.Normal, textColor, TextAlignmentOptions.MidlineLeft);
        StretchFull(text.rectTransform);

        var input = bg.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = taRect;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.targetGraphic = bg;
        return input;
    }

    private static Button CreateButton(string name, Transform parent, string label, Color bgColor, Color textColor, Vector2 pos, Vector2 size)
    {
        var bg = CreateImage(name, parent, bgColor);
        SetCentered(bg.rectTransform, size, pos);

        var btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;

        var tmp = CreateTMP("Label", bg.transform, label, 22, FontStyles.Bold, textColor);
        StretchFull(tmp.rectTransform);
        return btn;
    }

    private static void SetCentered(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }
}

