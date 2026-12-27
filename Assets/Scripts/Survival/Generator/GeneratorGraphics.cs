using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class GeneratorGraphics : MaskableGraphic
{
    private static readonly Color32 Dark = new(20, 24, 23, 244);
    private static readonly Color32 Steel = new(59, 70, 64, 255);
    private static readonly Color32 White = new(223, 228, 223, 255);
    private static readonly Color32 Gray = new(167, 181, 172, 255);
    private static readonly Color32 Amber = new(215, 186, 118, 255);
    private static readonly Color32 Green = new(138, 183, 156, 255);
    private static readonly Color32 Red = new(196, 119, 112, 255);
    private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[20];
    private TMP_FontAsset runtimeFont;
    private readonly System.Collections.Generic.Dictionary<UnityEngine.InputSystem.Key, string> glyphs = new();
    private int used;
    private float progress;
    private int count, completed;
    private GeneratorChallenge challenge;
    private float hudY, panelY;
    private bool showStatus;
    private float panelAlpha;
    public string Message { get; set; }
    public bool Success { get; set; }

    public void Initialize(TMP_FontAsset font)
    {
        // TMP writes missing glyphs into a dynamic atlas. Only the HUD owns this atlas.
        runtimeFont = TMP_FontAsset.CreateFontAsset(font.sourceFontFile, Mathf.RoundToInt(font.faceInfo.pointSize),
            font.atlasPadding, font.atlasRenderMode, font.atlasWidth, font.atlasHeight);
        runtimeFont.name = "Survival Generator HUD " + GetEntityId();
        runtimeFont.hideFlags = HideFlags.DontSave;
        raycastTarget = false;
        foreach (UnityEngine.InputSystem.Key key in System.Enum.GetValues(typeof(UnityEngine.InputSystem.Key)))
            glyphs[key] = key.ToString();
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.sizeDelta = Vector2.zero;
        for (int i = 0; i < labels.Length; i++)
        {
            var readout = new GameObject("Readout", typeof(RectTransform));
            readout.SetActive(false);
            readout.transform.SetParent(transform, false);
            var label = readout.AddComponent<TextMeshProUGUI>();
            label.font = runtimeFont;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.richText = false;
            label.rectTransform.sizeDelta = new Vector2(520, 100);
            labels[i] = label;
            readout.SetActive(true);
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (runtimeFont == null) return;
        foreach (var atlas in runtimeFont.atlasTextures)
            if (atlas != null) Destroy(atlas);
        Destroy(runtimeFont.material);
        Destroy(runtimeFont);
    }

    private TextMeshProUGUI Label(float x, float y, float size, Color32 tint, string value)
    {
        var label = labels[used++];
        label.enabled = true;
        label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.fontSize = size;
        label.color = tint;
        if (value != null) label.text = value;
        return label;
    }

    public void Draw(float value, int secured, int total, float recovery, GeneratorChallenge active)
    {
        progress = value;
        completed = secured;
        count = total;
        if (challenge != active) panelAlpha = 0;
        challenge = active;
        panelAlpha = Mathf.MoveTowards(panelAlpha, 1f, Time.unscaledDeltaTime * 12f);
        used = 0;
        float height = rectTransform.rect.height;
        hudY = -height / 2 + 114;
        panelY = PuzzleLayout.PanelY(height);
        showStatus = active == null && (Message != null || recovery > 0);
        if (count > 0)
        {
            Label(-154, hudY + 39, 32, White, "GENERATOR");
            Label(209, hudY + 35, 44, Amber, null).SetText("{0:0}%", progress * 100);
            Label(-190, hudY - 43, 24, Gray, null).SetText("{0:0} / {1:0}  CHECKS", (float)completed, count);
            Label(180, hudY - 43, 23, recovery > 0 ? Red : Amber,
                recovery > 0 ? "RECOVERY" : active != null ? "SKILL CHECK" : "REPAIRING");
        }
        if (active != null)
        {
            int first = used;
            ChallengeLabels(active);
            for (int i = first; i < used; i++) labels[i].alpha = panelAlpha;
        }
        else if (showStatus)
        {
            string status = Message ?? "RESUMING REPAIR";
            Label(0, count == 0 ? hudY : hudY + 112, 25, Message == null ? Amber : Success ? Green : Red, status);
        }
        for (int i = used; i < labels.Length; i++) labels[i].enabled = false;
        SetVerticesDirty();
    }

    private void ChallengeLabels(GeneratorChallenge active)
    {
        if (active is VoltageQTE or WiringQTE or MemoryQTE or RoutingQTE or FrequencyQTE)
        {
            ElectricalLabels(active);
            return;
        }
        string title = active is TimingQTE ? "PRECISION TIMING" : active is SequenceQTE ? "KEY SEQUENCE" :
            active is HoldQTE ? "PRESSURE HOLD" : "REACTION";
        string instruction = active is TimingQTE ? "PRESS IN THE GREEN ARC" : active is SequenceQTE ?
            "PRESS IN ORDER" : active is HoldQTE ? "HOLD WITHOUT RELEASING" : "Press the indicated key";
        Label(0, panelY + 158, 26, White, title);
        Label(0, panelY - 109, 23, White, instruction);
        Label(0, panelY - 152, 27, Amber, null).SetText("{0:1} s", active.Remaining);
        if (active is SequenceQTE sequence)
        {
            for (int i = 0; i < sequence.Keys.Length; i++)
                Label(Slot(i, sequence.Keys.Length), panelY + 24, 46,
                    i < sequence.Index ? Green : i == sequence.Index ? Amber : Gray, glyphs[sequence.Keys[i]]);
        }
        else
        {
            Label(0, panelY + (active is HoldQTE ? 46 : 24), 64, Amber, glyphs[active.Target]);
            if (active is HoldQTE hold)
                Label(0, panelY - 71, 29, White, null).SetText("{0:0}%", hold.Charge * 100);
        }
    }

    private static float Slot(int index, int length) => (index - (length - 1) / 2f) * 86;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (count > 0)
        {
            Box(mesh, 0, hudY, 600, 150, Dark);
            Box(mesh, 0, hudY + 74, 600, 2, Steel);
            float length = 536;
            float left = -length / 2;
            Box(mesh, 0, hudY, length, 10, Steel);
            float earned = length * completed / count;
            float pending = length * progress - earned;
            Box(mesh, left + earned / 2, hudY, earned, 10, Green);
            Box(mesh, left + earned + pending / 2, hudY, pending, 10, Amber);
            for (int i = 1; i <= count; i++)
                Box(mesh, left + length * i / count, hudY, 7, 24, i <= completed ? Green : Gray);
        }
        if (challenge == null)
        {
            if (showStatus)
                Box(mesh, 0, count == 0 ? hudY : hudY + 112, 402, 54, Dark);
            return;
        }

        Box(mesh, 0, panelY, 500, 390, new Color32(20, 24, 23, (byte)(244 * panelAlpha)));
        Box(mesh, 0, panelY + 193, 500, 4, Amber);
        Box(mesh, 0, panelY - 184, 448, 7, Steel);
        float time = 448 * challenge.TimeFraction;
        Box(mesh, -224 + time / 2, panelY - 184, time, 7, Amber);
        if (challenge is VoltageQTE or WiringQTE or MemoryQTE or RoutingQTE or FrequencyQTE)
            ElectricalMesh(mesh);
        else if (challenge is TimingQTE timing)
        {
            Arc(mesh, 0, 360, Steel);
            Arc(mesh, timing.Center - timing.Width / 2, timing.Width, Green);
            Quad(mesh, Point(timing.Angle - 2, 68), Point(timing.Angle - 2, 109),
                Point(timing.Angle + 2, 109), Point(timing.Angle + 2, 68), White);
        }
        else if (challenge is SequenceQTE sequence)
        {
            for (int i = 0; i < sequence.Keys.Length; i++)
                Outline(mesh, Slot(i, sequence.Keys.Length), 72,
                    i < sequence.Index ? Green : i == sequence.Index ? Amber : Steel);
        }
        else
        {
            Outline(mesh, 0, 104, Amber, challenge is HoldQTE ? 46 : 24);
            if (challenge is HoldQTE hold)
            {
                Box(mesh, 0, panelY - 29, 302, 10, Steel);
                Box(mesh, -151 + hold.Charge * 151, panelY - 29, hold.Charge * 302, 10, Green);
            }
        }
    }

    private void Outline(VertexHelper mesh, float x, float size, Color32 tint, float offset = 24)
    {
        float radius = size / 2;
        Box(mesh, x, panelY + offset, size, size, Steel);
        for (int side = -1; side <= 1; side += 2)
        {
            Box(mesh, x + side * radius, panelY + offset, 3, size, tint);
            Box(mesh, x, panelY + offset + side * radius, size, 3, tint);
        }
    }

    private Vector2 Point(float degrees, float radius)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radians) * radius, panelY + 24 + Mathf.Cos(radians) * radius);
    }

    private void Arc(VertexHelper mesh, float start, float sweep, Color32 tint)
    {
        int segments = Mathf.CeilToInt(sweep / 5);
        for (int i = 0; i < segments; i++)
        {
            float a = start + sweep * i / segments;
            float b = start + sweep * (i + 1) / segments;
            Quad(mesh, Point(a, 82), Point(a, 96), Point(b, 96), Point(b, 82), tint);
        }
    }

    private static void Box(VertexHelper mesh, float x, float y, float w, float h, Color32 tint)
    {
        if (w <= 0) return;
        float left = x - w / 2, right = x + w / 2, bottom = y - h / 2, top = y + h / 2;
        Quad(mesh, new Vector2(left, bottom), new Vector2(left, top),
            new Vector2(right, top), new Vector2(right, bottom), tint);
    }

    private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
    {
        int index = mesh.currentVertCount;
        mesh.AddVert(a, tint, Vector2.zero);
        mesh.AddVert(b, tint, Vector2.zero);
        mesh.AddVert(c, tint, Vector2.zero);
        mesh.AddVert(d, tint, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }
}
