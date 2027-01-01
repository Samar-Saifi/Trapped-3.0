using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Survival.Fuses;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class DialConsole : MonoBehaviour, IInteractable
    {
        [SerializeField] private EnvironmentalGate gate;
        [SerializeField] private Transform[] dials;
        [SerializeField] private TextMesh clue;
        private int[] solution;
        [SerializeField] private bool pressureMode;
        [SerializeField] private int[] contributions = { 2, 3, 5 };
        private int targetPressure;
        public int TargetPressure => targetPressure;
        private static readonly string[] Symbols = { "Ring", "Cross", "Diamond", "Bars" };
        private int[] settings;
        private Quaternion[] initial;
        private InventorySession session;
        private Interactor user;
        private GUIStyle text;
        private int selected;
        private bool valid;
        private bool incorrect;
        public bool IsComplete => gate && gate.IsUnlocked;
        public int Pressure { get; private set; }
        public string InteractionPrompt => pressureMode ? "Regulate pressure" : "Set lock dials";
        public event Action<DialConsole> Completed;

        private void Awake()
        {
            int count = dials?.Length ?? 0;
            var inventory = FindAnyObjectByType<FuseInventory>();
            valid = inventory && gate && clue && count > 0 && count <= 5 &&
                (!pressureMode || contributions?.Length == count);
            if (valid)
            {
                settings = new int[count];
                initial = new Quaternion[count];
                for (int i = 0; i < count; i++)
                {
                    if (!dials[i] || (pressureMode && contributions[i] <= 0))
                    {
                        valid = false;
                        break;
                    }
                    initial[i] = dials[i].localRotation;
                }
            }
            if (valid)
            {
                var random = inventory.PuzzleRandom(pressureMode ? "b1.pump.pressure" : "b1.archive.symbols");
                solution = new int[count];
                for (int i = 0; i < count; i++) solution[i] = random.Next(4);
                if (pressureMode)
                {
                    if (Array.TrueForAll(solution, value => value == 0)) solution[random.Next(count)] = 1;
                    for (int i = 0; i < count; i++) targetPressure += solution[i] * contributions[i];
                    clue.text = $"Target pressure  {targetPressure}";
                }
                else clue.text = string.Join("   /   ", Array.ConvertAll(solution, index => Symbols[index]));
            }
            if (!valid) Debug.LogWarning("Check the dial count, clue, gate, solution and reachable pressure range.", this);
        }

        private void OnEnable()
        {
            if (gate) gate.Unlocked += OnUnlocked;
        }

        private void OnDisable()
        {
            Cancel();
            if (gate) gate.Unlocked -= OnUnlocked;
        }

        public bool CanInteract(Interactor actor) => valid && actor && isActiveAndEnabled && gate &&
            gate.isActiveAndEnabled && !gate.IsOpening && !IsComplete && !InventorySession.IsOpenFor(actor);

        public void Interact(Interactor actor)
        {
            if (!CanInteract(actor)) return;
            if (session) { Cancel(); return; }
            var modal = FuseInventory.Resolve(actor)?.Session;
            if (!modal || !modal.OpenPuzzle(actor, this, Cancel)) return;
            user = actor;
            session = modal;
            selected = 0;
            incorrect = false;
        }

        public void OnFocusExit(Interactor actor)
        {
            if (actor == user) Cancel();
        }

        public void Cancel()
        {
            var modal = session;
            session = null;
            user = null;
            if (modal) modal.ClosePuzzle(this);
        }

        public void Rotate(int index, int direction)
        {
            if (!valid || !gate || gate.IsOpening || IsComplete || index < 0 || index >= settings.Length ||
                !dials[index] || Mathf.Abs(direction) != 1) return;
            selected = index;
            incorrect = false;
            int previous = settings[index];
            settings[index] = (previous + direction + 4) % 4;
            dials[index].localRotation = initial[index] * Quaternion.Euler(0, 0, -90 * settings[index]);
            if (pressureMode) Pressure += (settings[index] - previous) * contributions[index];
        }

        public bool Submit()
        {
            if (!valid || !gate || !gate.isActiveAndEnabled || gate.IsOpening || IsComplete) return false;
            incorrect = pressureMode ? Pressure != targetPressure : !settings.AsSpan().SequenceEqual(solution);
            if (incorrect) return false;
            Cancel();
            gate.Release();
            return true;
        }

        private void OnUnlocked(EnvironmentalGate source)
        {
            Cancel();
            GetComponent<BoxCollider>().enabled = false;
            foreach (var visual in GetComponentsInChildren<Renderer>()) visual.enabled = false;
            Completed?.Invoke(this);
        }

#if UNITY_EDITOR
        internal bool SolveForPreset()
        {
            if (!Application.isPlaying || !valid || IsComplete) return false;
            for (int i = 0; i < solution.Length; i++)
                for (int turn = 0; turn < 4 && settings[i] != solution[i]; turn++) Rotate(i, 1);
            if (!Submit()) return false;
            gate.FinishMotionForPreset();
            return IsComplete;
        }
#endif

        private Rect Dial(int index) => new Rect(400 - settings.Length * 66 + index * 132, 144, 124, 140);
        private static Rect Confirm => new Rect(402, 312, 135, 38);
        private static Rect Close => new Rect(546, 312, 108, 38);

        private void Update()
        {
            if (!session) return;
            if (session.Clicked)
            {
                var p = session.LocalPointer;
                if (Confirm.Contains(p)) Submit();
                else if (Close.Contains(p)) Cancel();
                else for (int i = 0; i < settings.Length; i++)
                {
                    var rect = Dial(i);
                    if (!rect.Contains(p)) continue;
                    selected = i;
                    if (p.y < rect.y + 40) Rotate(i, 1);
                    else if (p.y > rect.yMax - 40) Rotate(i, -1);
                }
                return;
            }
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.tabKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame) Cancel();
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) Submit();
            else if (keys.leftArrowKey.wasPressedThisFrame) selected = (selected + settings.Length - 1) % settings.Length;
            else if (keys.rightArrowKey.wasPressedThisFrame) selected = (selected + 1) % settings.Length;
            else if (keys.upArrowKey.wasPressedThisFrame) Rotate(selected, 1);
            else if (keys.downArrowKey.wasPressedThisFrame) Rotate(selected, -1);
        }

        private static void DrawSymbol(Vector2 center, int symbol)
        {

            var color = new Color(1, 1, 1, .18f);
            if (symbol == 1)
            {
                InventorySession.Box(new Rect(center.x - 21, center.y - 4, 42, 8), color);
                InventorySession.Box(new Rect(center.x - 4, center.y - 21, 8, 42), color);
            }
            else if (symbol == 3)
            {
                for (int i = -1; i <= 1; i++)
                    InventorySession.Box(new Rect(center.x + i * 12 - 3, center.y - 20, 6, 40), color);
            }
            else
            {
                for (int i = -20; i <= 20; i += 2)
                {
                    float x = symbol == 0 ? Mathf.Sqrt(400 - i * i) : 20 - Mathf.Abs(i);
                    InventorySession.Box(new Rect(center.x - x - 1, center.y + i, 3, 2), color);
                    InventorySession.Box(new Rect(center.x + x - 1, center.y + i, 3, 2), color);
                }
            }
        }

        private void OnGUI()
        {
            if (!session || Event.current.type != EventType.Repaint) return;
            text ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            var saved = GUI.color;
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(InventorySession.Origin, Quaternion.identity, Vector3.one * InventorySession.Scale);
            InventorySession.Box(new Rect(50, 75, 700, 300), new Color(.055f, .075f, .09f, .98f));
            string heading = pressureMode ? $"Pressure   {Pressure}    /    Target   {targetPressure}" : "Mechanical lock";
            InventorySession.Write(new Rect(60, 85, 680, 44), heading, Color.white, text);
            if (pressureMode)
            {
                int limit = 0;
                foreach (int contribution in contributions) limit += contribution * 3;
                float unit = 390f / limit;
                InventorySession.Box(new Rect(205, 129, 390, 7), new Color(.22f, .26f, .28f));
                InventorySession.Box(new Rect(205 + targetPressure * unit, 129, unit, 7), Color.green);
                InventorySession.Box(new Rect(205 + Pressure * unit, 126, 3, 13), Color.white);
            }
            for (int i = 0; i < settings.Length; i++)
            {
                var rect = Dial(i);
                InventorySession.Box(rect, selected == i ? new Color(.68f, .45f, .16f) : new Color(.16f, .19f, .2f));
                session.Button(new Rect(rect.x, rect.y, rect.width, 40), "↑", "Turn");
                session.Button(new Rect(rect.x, rect.yMax - 40, rect.width, 40), "↓", "Turn");
                string value = pressureMode ? $"{settings[i]} × {contributions[i]}" : Symbols[settings[i]];
                if (!pressureMode) DrawSymbol(rect.center, settings[i]);
                InventorySession.Write(new Rect(rect.x, rect.y + 40, rect.width, 60), value, Color.white, text);
            }
            string status = incorrect ? "Incorrect setting" : "←  →   Select dial";
            InventorySession.Write(new Rect(65, 312, 310, 38), status, incorrect ? Color.yellow : Color.white, text);
            session.Button(Confirm, "Enter", "Confirm");
            session.Button(Close, "Tab", "Close");
            GUI.matrix = matrix;
            session.DrawPointer();
            GUI.color = saved;
        }
    }
}
