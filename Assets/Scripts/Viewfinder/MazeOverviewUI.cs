using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MazeOverviewUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera overviewCamera;
    [SerializeField] private FirstPersonController playerController;

    [Header("HUD (Always Visible in Gameplay)")]
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private Image cooldownFill;
    [SerializeField] private TextMeshProUGUI mapStatusText;

    [Header("Overview Overlay (Visible Only When Map Open)")]
    [SerializeField] private GameObject overviewBanner;
    [SerializeField] private RectTransform pinLayer;

    [Header("Side Photo Frame Styling")]
    [SerializeField] private Color pinColor = new Color(1f, 0.12f, 0.78f, 1f);
    [SerializeField] private Color frameColor = new Color(0.05f, 0.06f, 0.08f, 0.96f);
    [SerializeField] private Color playerPinColor = new Color(0.22f, 0.9f, 1f, 1f);
    [SerializeField] private Vector2 cardSize = new Vector2(180f, 130f);
    [SerializeField] private float sideMargin = 38f;
    [SerializeField] private float lineThickness = 4f;
    [SerializeField] private float stubLength = 54f;

    private class StandPin
    {
        public PhotoStand stand;
        public RectTransform dot;
        public RectTransform card;
        public Image photoImage;
        public RectTransform lineHorizontal;
        public RectTransform lineDiagonal;
    }

    private readonly List<StandPin> standPins = new List<StandPin>();
    private RectTransform playerPin;
    private bool pinsBuilt;

    private void Awake()
    {
        if (overviewCamera == null)
        {
            MazeLevelController mlc = FindAnyObjectByType<MazeLevelController>();
            if (mlc != null && mlc.overviewCamera != null)
                overviewCamera = mlc.overviewCamera.GetComponent<Camera>();
        }
    }

    private void Start()
    {
        ResolvePlayer();
        EnsurePinLayer();
        BuildPins();
        UpdateVisibility();
    }

    private void ResolvePlayer()
    {
        if (playerController != null) return;
        if (GameManager.Instance != null)
            playerController = GameManager.Instance.GetFirstPersonController();
        if (playerController == null)
            playerController = FindAnyObjectByType<FirstPersonController>();
    }

    private void EnsurePinLayer()
    {
        if (pinLayer != null) return;
        var go = new GameObject("OverviewPinLayer", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        pinLayer = go.GetComponent<RectTransform>();
        pinLayer.anchorMin = Vector2.zero;
        pinLayer.anchorMax = Vector2.one;
        pinLayer.offsetMin = Vector2.zero;
        pinLayer.offsetMax = Vector2.zero;
    }

    private void BuildPins()
    {
        if (pinsBuilt || pinLayer == null) return;
        pinsBuilt = true;

        PhotoStand[] stands = FindObjectsByType<PhotoStand>(FindObjectsSortMode.None);
        foreach (PhotoStand stand in stands)
        {
            if (stand == null) continue;

            // Leader lines behind dots & cards
            var lineH = CreateImage($"LineH_{stand.name}", pinLayer, pinColor, new Vector2(10f, lineThickness)).rectTransform;
            var lineD = CreateImage($"LineD_{stand.name}", pinLayer, pinColor, new Vector2(10f, lineThickness)).rectTransform;
            lineH.pivot = new Vector2(0f, 0.5f);
            lineD.pivot = new Vector2(0f, 0.5f);
            lineH.GetComponent<Image>().raycastTarget = false;
            lineD.GetComponent<Image>().raycastTarget = false;

            // Dot pinned on the maze at the photo's exact world position
            var dotImg = CreateImage($"Dot_{stand.name}", pinLayer, pinColor, new Vector2(20f, 20f));
            dotImg.raycastTarget = false;

            // Side photo frame (Image only — NO text label!)
            var cardImg = CreateImage($"Frame_{stand.name}", pinLayer, frameColor, cardSize);
            cardImg.raycastTarget = false;
            var photoImg = CreateImage("Photo", cardImg.transform, new Color(0.16f, 0.22f, 0.3f, 1f), cardSize - new Vector2(18f, 18f));
            photoImg.preserveAspect = false;
            photoImg.raycastTarget = false;

            if (stand.PhotoData != null && stand.PhotoData.image != null)
            {
                photoImg.sprite = stand.PhotoData.image;
                photoImg.color = Color.white;
            }

            standPins.Add(new StandPin
            {
                stand = stand,
                dot = dotImg.rectTransform,
                card = cardImg.rectTransform,
                photoImage = photoImg,
                lineHorizontal = lineH,
                lineDiagonal = lineD
            });
        }

        // Player position marker
        var pOuter = CreateImage("Pin_Player", pinLayer, Color.white, new Vector2(22f, 22f));
        playerPin = pOuter.rectTransform;
        CreateImage("Inner", pOuter.transform, playerPinColor, new Vector2(14f, 14f));
    }

    private void LateUpdate()
    {
        bool mapOpen = overviewCamera != null && overviewCamera.gameObject.activeInHierarchy;
        UpdateVisibility(mapOpen);
        UpdateMapStatusText(mapOpen);

        if (!mapOpen) return;

        UpdatePins();
    }

    private void UpdateVisibility(bool? forcedOpen = null)
    {
        bool mapOpen = forcedOpen ?? (overviewCamera != null && overviewCamera.gameObject.activeInHierarchy);
        if (pinLayer != null) pinLayer.gameObject.SetActive(mapOpen);
        if (overviewBanner != null) overviewBanner.SetActive(mapOpen);
    }

    private void UpdateMapStatusText(bool mapOpen)
    {
        if (mapStatusText == null || cooldownFill == null) return;

        if (mapOpen)
        {
            mapStatusText.text = "[F] RETURN";
            mapStatusText.color = playerPinColor;
        }
        else if (cooldownFill.fillAmount >= 0.999f)
        {
            mapStatusText.text = "[F] MAP READY";
            mapStatusText.color = new Color(0.45f, 1f, 0.65f, 1f);
        }
        else
        {
            mapStatusText.text = $"RECHARGING {Mathf.RoundToInt(cooldownFill.fillAmount * 100f)}%";
            mapStatusText.color = new Color(0.85f, 0.88f, 0.94f, 0.9f);
        }
    }

    private void UpdatePins()
    {
        if (overviewCamera == null || pinLayer == null) return;

        var leftGroup = new List<(StandPin pin, Vector2 localDot)>();
        var rightGroup = new List<(StandPin pin, Vector2 localDot)>();

        float halfW = pinLayer.rect.width * 0.5f;
        float halfH = pinLayer.rect.height * 0.5f;

        foreach (StandPin pin in standPins)
        {
            bool active = pin.stand != null && pin.stand.CanInteract(null);
            if (!active)
            {
                SetPinActive(pin, false);
                continue;
            }

            Vector3 screenPos = overviewCamera.WorldToScreenPoint(pin.stand.transform.position);
            if (screenPos.z <= 0f)
            {
                SetPinActive(pin, false);
                continue;
            }

            SetPinActive(pin, true);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(pinLayer, screenPos, null, out Vector2 localDot);
            pin.dot.anchoredPosition = localDot;

            // Keep sprite synced if assigned later
            if (pin.photoImage.sprite == null && pin.stand.PhotoData != null && pin.stand.PhotoData.image != null)
            {
                pin.photoImage.sprite = pin.stand.PhotoData.image;
                pin.photoImage.color = Color.white;
            }

            if (localDot.x <= 0f) leftGroup.Add((pin, localDot));
            else rightGroup.Add((pin, localDot));
        }

        // Sort top-to-bottom so leader lines stay clean and never cross awkwardly
        leftGroup.Sort((a, b) => b.localDot.y.CompareTo(a.localDot.y));
        rightGroup.Sort((a, b) => b.localDot.y.CompareTo(a.localDot.y));

        LayoutSideColumn(leftGroup, isLeft: true, halfW, halfH);
        LayoutSideColumn(rightGroup, isLeft: false, halfW, halfH);

        // Update player dot
        if (playerPin != null && playerController != null)
        {
            Vector3 pScreen = overviewCamera.WorldToScreenPoint(playerController.transform.position);
            bool visible = pScreen.z > 0f;
            playerPin.gameObject.SetActive(visible);
            if (visible)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(pinLayer, pScreen, null, out Vector2 pLocal);
                playerPin.anchoredPosition = pLocal;
            }
        }
    }

    private void LayoutSideColumn(List<(StandPin pin, Vector2 localDot)> group, bool isLeft, float halfW, float halfH)
    {
        if (group.Count == 0) return;

        float cardX = isLeft
            ? -halfW + sideMargin + cardSize.x * 0.5f
            :  halfW - sideMargin - cardSize.x * 0.5f;

        float usableTop = halfH - 120f;
        float usableBottom = -halfH + 120f;

        for (int i = 0; i < group.Count; i++)
        {
            var (pin, dotPos) = group[i];
            float t = group.Count == 1 ? 0.5f : i / (float)(group.Count - 1);
            float cardY = Mathf.Lerp(usableTop, usableBottom, t);

            Vector2 cardPos = new Vector2(cardX, cardY);
            pin.card.anchoredPosition = cardPos;

            // Bent elbow line: card edge -> horizontal stub -> diagonal to dot
            Vector2 start = new Vector2(
                isLeft ? cardPos.x + cardSize.x * 0.5f : cardPos.x - cardSize.x * 0.5f,
                cardPos.y);
            Vector2 elbow = new Vector2(
                isLeft ? start.x + stubLength : start.x - stubLength,
                start.y);

            SetLine(pin.lineHorizontal, start, elbow);
            SetLine(pin.lineDiagonal, elbow, dotPos);
        }
    }

    private void SetLine(RectTransform line, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float len = delta.magnitude;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

        line.anchoredPosition = from;
        line.sizeDelta = new Vector2(len, lineThickness);
        line.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private static void SetPinActive(StandPin pin, bool active)
    {
        pin.dot.gameObject.SetActive(active);
        pin.card.gameObject.SetActive(active);
        pin.lineHorizontal.gameObject.SetActive(active);
        pin.lineDiagonal.gameObject.SetActive(active);
    }

    private static Image CreateImage(string name, Transform parent, Color color, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.rectTransform.sizeDelta = size;
        return img;
    }
}
