
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using System.Collections.Generic;

public class FrequencyMatchingPuzzle : MonoBehaviour
{
    [Header("Target Signal")]
    [SerializeField] private float targetFrequency = 3f;
    [SerializeField] private float targetAmplitude = 1f;
    [SerializeField] private float targetPhase = 0f;

    [Header("Puzzle Settings")]
    [SerializeField] private float tolerance = 0.12f;

    private float playerFrequency = 1f;
    private float playerAmplitude = 0.5f;
    private float playerPhase = 0f;

    private bool solved = false;

    private WaveGraphic targetWave;
    private WaveGraphic playerWave;

    private Text statusText;
    private GameObject completedPanel;
    private Button matchButton;

    private Font defaultFont;

    private readonly Color backgroundColor =
        new Color(0.035f, 0.055f, 0.075f);

    private readonly Color panelColor =
        new Color(0.08f, 0.12f, 0.16f);

    private readonly Color cyanColor =
        new Color(0.1f, 0.85f, 1f);

    private readonly Color greenColor =
        new Color(0.2f, 1f, 0.45f);

    private void Start()
    {
        CreateEventSystem();
        CreateInterface();
        UpdatePlayerWave();
    }

    // --------------------------------------------------
    // EVENT SYSTEM - NEW INPUT SYSTEM
    // --------------------------------------------------

    private void CreateEventSystem()
    {
        EventSystem existing = FindFirstObjectByType<EventSystem>();

        if (existing != null)
        {
            if (existing.GetComponent<InputSystemUIInputModule>() == null)
            {
                Destroy(existing.GetComponent<StandaloneInputModule>());
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            return;
        }

        GameObject eventSystem = new GameObject("EventSystem");

        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<InputSystemUIInputModule>();
    }

    // --------------------------------------------------
    // CREATE UI
    // --------------------------------------------------

    private void CreateInterface()
    {
        defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject canvasObject = new GameObject(
            "Frequency Puzzle Canvas",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;

        CreateImage(
            canvasObject.transform,
            "Background",
            backgroundColor,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero
        );

        CreateText(
            canvasObject.transform,
            "Title",
            "COMMUNICATION FREQUENCY TERMINAL",
            34,
            cyanColor,
            new Vector2(0.5f, 0.92f),
            new Vector2(900, 65)
        );

        CreateText(
            canvasObject.transform,
            "Subtitle",
            "ALIGN YOUR SIGNAL WITH THE TARGET FREQUENCY",
            17,
            Color.gray,
            new Vector2(0.5f, 0.86f),
            new Vector2(800, 35)
        );

        // Target panel
        CreateImage(
            canvasObject.transform,
            "Target Panel",
            panelColor,
            new Vector2(0.5f, 0.68f),
            new Vector2(0.5f, 0.68f),
            new Vector2(0, 0),
            new Vector2(850, 150)
        );

        CreateText(
            canvasObject.transform,
            "Target Label",
            "TARGET SIGNAL",
            20,
            greenColor,
            new Vector2(0.5f, 0.75f),
            new Vector2(300, 35)
        );

        targetWave = CreateWave(
            canvasObject.transform,
            "Target Waveform",
            greenColor,
            new Vector2(0.5f, 0.65f),
            new Vector2(760, 75)
        );

        // Player panel
        CreateImage(
            canvasObject.transform,
            "Player Panel",
            panelColor,
            new Vector2(0.5f, 0.43f),
            new Vector2(0.5f, 0.43f),
            Vector2.zero,
            new Vector2(850, 150)
        );

        CreateText(
            canvasObject.transform,
            "Player Label",
            "YOUR SIGNAL",
            20,
            cyanColor,
            new Vector2(0.5f, 0.5f),
            new Vector2(300, 35)
        );

        playerWave = CreateWave(
            canvasObject.transform,
            "Player Waveform",
            cyanColor,
            new Vector2(0.5f, 0.4f),
            new Vector2(760, 75)
        );

        // Controls
        CreateText(
            canvasObject.transform,
            "Controls Title",
            "SIGNAL CONTROLS",
            21,
            Color.white,
            new Vector2(0.5f, 0.27f),
            new Vector2(400, 35)
        );

        CreateSlider(
            canvasObject.transform,
            "Frequency",
            "FREQUENCY",
            0.5f,
            6f,
            playerFrequency,
            new Vector2(0.5f, 0.205f),
            value =>
            {
                playerFrequency = value;
                UpdatePlayerWave();
            }
        );

        CreateSlider(
            canvasObject.transform,
            "Amplitude",
            "AMPLITUDE",
            0f,
            2f,
            playerAmplitude,
            new Vector2(0.5f, 0.145f),
            value =>
            {
                playerAmplitude = value;
                UpdatePlayerWave();
            }
        );

        CreateSlider(
            canvasObject.transform,
            "Phase",
            "PHASE",
            0f,
            360f,
            playerPhase,
            new Vector2(0.5f, 0.085f),
            value =>
            {
                playerPhase = value;
                UpdatePlayerWave();
            }
        );

        // Match button
        GameObject buttonObject = CreateImage(
            canvasObject.transform,
            "Match Button",
            cyanColor,
            new Vector2(0.5f, 0.025f),
            new Vector2(0.5f, 0.025f),
            Vector2.zero,
            new Vector2(250, 55)
        );

        matchButton = buttonObject.AddComponent<Button>();
        matchButton.targetGraphic = buttonObject.GetComponent<Image>();

        ColorBlock colors = matchButton.colors;
        colors.normalColor = cyanColor;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.05f, 0.55f, 0.7f);
        matchButton.colors = colors;

        Text buttonText = CreateText(
            buttonObject.transform,
            "Button Text",
            "MATCH SIGNAL",
            20,
            backgroundColor,
            new Vector2(0.5f, 0.5f),
            new Vector2(240, 50)
        );

        buttonText.raycastTarget = false;

        matchButton.onClick.AddListener(CheckMatch);

        // Completion panel
        completedPanel = CreateImage(
            canvasObject.transform,
            "Completed Panel",
            new Color(0.02f, 0.12f, 0.07f, 0.97f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(500, 220)
        );

        CreateText(
            completedPanel.transform,
            "Completed Text",
            "SIGNAL CONNECTED!\nCOMMUNICATION RESTORED",
            27,
            greenColor,
            new Vector2(0.5f, 0.5f),
            new Vector2(460, 150)
        );

        completedPanel.SetActive(false);
    }

    // --------------------------------------------------
    // CREATE UI ELEMENTS
    // --------------------------------------------------

    private GameObject CreateImage(
        Transform parent,
        string objectName,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 position,
        Vector2 size)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Image)
        );

        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        obj.GetComponent<Image>().color = color;

        return obj;
    }

    private Text CreateText(
        Transform parent,
        string objectName,
        string content,
        int fontSize,
        Color color,
        Vector2 anchor,
        Vector2 size)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Text)
        );

        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;

        Text text = obj.GetComponent<Text>();
        text.text = content;
        text.font = defaultFont;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        return text;
    }

    // --------------------------------------------------
    // SLIDERS
    // --------------------------------------------------

    private void CreateSlider(
        Transform parent,
        string objectName,
        string label,
        float min,
        float max,
        float startingValue,
        Vector2 anchor,
        UnityEngine.Events.UnityAction<float> callback)
    {
        CreateText(
            parent,
            objectName + " Label",
            label,
            15,
            Color.white,
            anchor + new Vector2(-0.28f, 0),
            new Vector2(160, 35)
        );

        GameObject sliderObject = new GameObject(
            objectName + " Slider",
            typeof(RectTransform),
            typeof(Slider)
        );

        sliderObject.transform.SetParent(parent, false);

        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = anchor;
        sliderRect.anchorMax = anchor;
        sliderRect.anchoredPosition = new Vector2(70, 0);
        sliderRect.sizeDelta = new Vector2(350, 25);

        Image background = CreateImage(
            sliderObject.transform,
            "Track",
            new Color(0.2f, 0.25f, 0.3f),
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero
        ).GetComponent<Image>();

        RectTransform fillArea = CreateRect(
            sliderObject.transform,
            "Fill Area",
            new Vector2(0, 0.25f),
            new Vector2(1, 0.75f),
            Vector2.zero,
            new Vector2(-20, 0)
        );

        Image fill = CreateImage(
            fillArea,
            "Fill",
            cyanColor,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero
        ).GetComponent<Image>();

        GameObject handle = CreateImage(
            sliderObject.transform,
            "Handle",
            Color.white,
            new Vector2(0, 0.5f),
            new Vector2(0, 0.5f),
            Vector2.zero,
            new Vector2(22, 30)
        );

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = startingValue;
        slider.wholeNumbers = false;
        slider.direction = Slider.Direction.LeftToRight;

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handle.GetComponent<Image>();

        slider.onValueChanged.AddListener(callback);

        Text valueText = CreateText(
            parent,
            objectName + " Value",
            startingValue.ToString("F2"),
            16,
            cyanColor,
            anchor + new Vector2(0.34f, 0),
            new Vector2(100, 35)
        );

        slider.onValueChanged.AddListener(value =>
        {
            valueText.text = value.ToString("F2");
        });
    }

    private RectTransform CreateRect(
        Transform parent,
        string objectName,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 position,
        Vector2 size)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform)
        );

        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        return rect;
    }

    // --------------------------------------------------
    // WAVEFORM
    // --------------------------------------------------

    private WaveGraphic CreateWave(
        Transform parent,
        string objectName,
        Color color,
        Vector2 anchor,
        Vector2 size)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(WaveGraphic)
        );

        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;

        WaveGraphic wave = obj.GetComponent<WaveGraphic>();
        wave.color = color;

        return wave;
    }

    private void UpdatePlayerWave()
    {
        if (playerWave != null)
        {
            playerWave.SetWave(
                playerFrequency,
                playerAmplitude,
                playerPhase
            );
        }

        if (targetWave != null)
        {
            targetWave.SetWave(
                targetFrequency,
                targetAmplitude,
                targetPhase
            );
        }
    }

    // --------------------------------------------------
    // MATCHING LOGIC
    // --------------------------------------------------

    private void CheckMatch()
    {
        if (solved)
            return;

        bool frequencyCorrect =
            Mathf.Abs(playerFrequency - targetFrequency) <= tolerance;

        bool amplitudeCorrect =
            Mathf.Abs(playerAmplitude - targetAmplitude) <= tolerance;

        bool phaseCorrect =
            Mathf.Abs(Mathf.DeltaAngle(playerPhase, targetPhase)) <=
            tolerance * 180f;

        if (frequencyCorrect && amplitudeCorrect && phaseCorrect)
        {
            SolvePuzzle();
        }
        else
        {
            Debug.Log("Signal mismatch. Try again.");
        }
    }

    private void SolvePuzzle()
    {
        if (solved)
            return;

        solved = true;

        completedPanel.SetActive(true);

        Debug.Log("Frequency puzzle completed!");

        Completed();
    }

    // --------------------------------------------------
    // ADD YOUR DOOR UNLOCK CODE HERE LATER
    // --------------------------------------------------

    private void Completed()
    {

    }
}


// ======================================================
// CUSTOM WAVEFORM GRAPHIC
// ======================================================

public class WaveGraphic : Graphic
{
    private float frequency = 1f;
    private float amplitude = 1f;
    private float phase = 0f;

    public void SetWave(float newFrequency, float newAmplitude, float newPhase)
    {
        frequency = newFrequency;
        amplitude = newAmplitude;
        phase = newPhase;

        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = GetPixelAdjustedRect();

        float width = rect.width;
        float height = rect.height;

        int points = 150;

        float centerY = height / 2f;
        float maxAmplitude = height * 0.42f;

        float previousX = 0;
        float previousY = centerY;

        for (int i = 0; i <= points; i++)
        {
            float t = (float)i / points;

            float x = t * width;

            float angle =
                (t * frequency * Mathf.PI * 2f) +
                (phase * Mathf.Deg2Rad);

            float y =
                centerY +
                Mathf.Sin(angle) * amplitude * maxAmplitude;

            if (i > 0)
            {
                AddLine(
                    vh,
                    new Vector2(previousX, previousY),
                    new Vector2(x, y),
                    3f
                );
            }

            previousX = x;
            previousY = y;
        }
    }

    private void AddLine(
        VertexHelper vh,
        Vector2 start,
        Vector2 end,
        float thickness)
    {
        Vector2 direction = (end - start).normalized;

        Vector2 perpendicular =
            new Vector2(-direction.y, direction.x) * thickness / 2f;

        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;

        vertex.position = start - perpendicular;
        vh.AddVert(vertex);

        vertex.position = start + perpendicular;
        vh.AddVert(vertex);

        vertex.position = end + perpendicular;
        vh.AddVert(vertex);

        vertex.position = end - perpendicular;
        vh.AddVert(vertex);

        int index = vh.currentVertCount - 4;

        vh.AddTriangle(index, index + 1, index + 2);
        vh.AddTriangle(index, index + 2, index + 3);
    }
}
