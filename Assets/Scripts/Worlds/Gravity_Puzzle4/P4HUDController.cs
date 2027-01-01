using UnityEngine;
using UnityEngine.UI;

namespace SuryaP4
{
    [DefaultExecutionOrder(100)]
    public sealed class P4HUDController : MonoBehaviour
    {
        private static P4HUDController instance;
        [SerializeField] private P4StabilizerManager manager;
        private Text objective, progress, hint, prompt, notification;
        private GameObject promptPanel;
        private Interactor interactor;
        private float noticeUntil;

        public static P4HUDController Find() => instance != null ? instance : FindAnyObjectByType<P4HUDController>();
        public void Configure(P4StabilizerManager owner) => manager = owner;

        private void Awake()
        {
            if (instance != null && instance != this) { enabled = false; return; }
            instance = this;
            Canvas canvas = GetComponentInChildren<Canvas>(true);
            if (canvas == null)
            {
                GameObject root = new GameObject("P4 HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                root.transform.SetParent(transform, false); canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
                CanvasScaler scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
                objective = MakeText(root.transform, "Objective", 25, TextAnchor.UpperLeft, new Color(.35f, .95f, 1f), new Vector2(40, -28), new Vector2(780, 44));
                progress = MakeText(root.transform, "Progress", 20, TextAnchor.UpperLeft, Color.white, new Vector2(40, -73), new Vector2(520, 34));
                hint = MakeText(root.transform, "Hint", 16, TextAnchor.UpperLeft, new Color(.78f, .86f, .88f), new Vector2(40, -111), new Vector2(1000, 34));
                notification = MakeText(root.transform, "Notification", 22, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(900, 48));
                notification.rectTransform.anchorMin = notification.rectTransform.anchorMax = new Vector2(.5f, .78f); notification.rectTransform.pivot = new Vector2(.5f, .5f);
                promptPanel = new GameObject("Single interaction prompt", typeof(RectTransform), typeof(Image)); promptPanel.transform.SetParent(root.transform, false);
                RectTransform pr = promptPanel.GetComponent<RectTransform>(); pr.anchorMin = pr.anchorMax = new Vector2(.5f, .5f); pr.pivot = new Vector2(.5f, .5f); pr.anchoredPosition = new Vector2(0, -380); pr.sizeDelta = new Vector2(620, 46);
                promptPanel.GetComponent<Image>().color = new Color(.015f, .025f, .035f, .86f);
                prompt = MakeText(promptPanel.transform, "Prompt", 19, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(600, 44)); prompt.rectTransform.anchorMin = Vector2.zero; prompt.rectTransform.anchorMax = Vector2.one; prompt.rectTransform.offsetMin = new Vector2(8, 2); prompt.rectTransform.offsetMax = new Vector2(-8, -2);
                promptPanel.SetActive(false);
            }
            else
            {
                objective = FindText(canvas.transform, "Objective"); progress = FindText(canvas.transform, "Progress"); hint = FindText(canvas.transform, "Hint"); notification = FindText(canvas.transform, "Notification");
            }
            SetObjective("RESTORE THE MERIDIAN ENGINE", "Collect the Gravity Device, then stabilize the floor anchor.");
            ShowProgress(0);
        }

        private void Start()
        {
            interactor = FindAnyObjectByType<Interactor>();
            if (interactor != null) interactor.SetPromptRenderingEnabled(false);
            if (manager == null) manager = FindAnyObjectByType<P4StabilizerManager>();
        }

        private void Update()
        {
            if (notification != null && notification.gameObject.activeSelf && Time.unscaledTime > noticeUntil) notification.gameObject.SetActive(false);
            if (manager != null && objective != null)
            {
                if (manager.Count == 0) SetObjective("RESTORE THE MERIDIAN ENGINE", !manager.DeviceUnlocked ? "Collect the Gravity Device on the entrance plinth." : "Activate the floor Anchor under normal gravity.");
                else if (manager.Count < 4) SetObjective("RESTORE THE MERIDIAN ENGINE", manager.Count == 1 ? "Counterweight, Crown and Echo are available in any order." : "Restore the remaining stabilizers. Your progress is safe.");
                else SetObjective("MERIDIAN ENGINE RESTORED", "PROCEED TO THE NEXT SECTOR");
            }
        }

        private void LateUpdate()
        {
            if (interactor == null || promptPanel == null || prompt == null) return;
            IInteractable target = interactor.CurrentTarget;
            bool visible = target != null && target.CanInteract(interactor);
            if (promptPanel.activeSelf != visible) promptPanel.SetActive(visible);
            if (visible)
            {
                string text = "E  —  " + target.InteractionPrompt;
                if (prompt.text != text) prompt.text = text;
            }
        }

        public void SetObjective(string title, string support) { if (objective != null) objective.text = title; if (hint != null) hint.text = support; }
        public void ShowProgress(int count) { if (progress != null) progress.text = "GRAVITY STABILIZERS: " + Mathf.Clamp(count, 0, 4) + "/4"; }
        public void Notify(string message, float seconds = 2.7f)
        {
            if (notification == null) return;
            notification.text = message; noticeUntil = Time.unscaledTime + seconds; notification.gameObject.SetActive(true);
        }
        public void ShowEchoHint(int index, int state, int targetState)
        {
            if (hint == null) return;
            if (state == targetState) hint.text = "Ring " + (index + 1) + " matches the engraved reference. Follow the three symbols.";
            else hint.text = "Compare each ring's notch with the three-state reference plaque. Each E turn advances one quarter-turn.";
        }

        private static Text FindText(Transform root, string name)
        {
            foreach (Text t in root.GetComponentsInChildren<Text>(true)) if (t.name == name) return t;
            return null;
        }

        private static Text MakeText(Transform root, string name, int size, TextAnchor align, Color color, Vector2 offset, Vector2 dimensions)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(root, false);
            RectTransform rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.anchoredPosition = offset; rect.sizeDelta = dimensions;
            Text text = go.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize = size; text.alignment = align; text.color = color; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate; text.raycastTarget = false;
            return text;
        }
        private void OnDestroy() { if (instance == this) instance = null; }
    }
}

