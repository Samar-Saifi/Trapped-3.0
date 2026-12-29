using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class CodeKeypad : MonoBehaviour, IInteractable
    {
        [SerializeField] private CodeClue clue;
        [SerializeField] private EnvironmentalGate gate;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Material unlockedMaterial;
        private Interactor user;
        private InventorySession session;
        private bool incorrect;
        [SerializeField, Min(.1f)] private float confirmationSeconds = .85f;
        private float closeAt;
        private float pressedAt;
        private int lastDigit = -1;
        private GUIStyle text;
        public string Entry { get; private set; } = "";
        public bool IsEntering => user != null;
        public bool IsComplete => gate && gate.IsUnlocked;
        public event Action<CodeKeypad> Completed;
        public string InteractionPrompt => IsEntering ? "Cancel entry" : "Use keypad";

        private void Start()
        {
            if (!gate || !clue || !clue.IsValid) Debug.LogWarning("Keypad needs a gate and a valid four-digit clue.", this);
        }

        private void OnEnable()
        {
            if (gate) gate.Unlocked += OnUnlocked;
        }

        private void OnDisable()
        {
            if (gate) gate.Unlocked -= OnUnlocked;
            Cancel();
        }

        public bool CanInteract(Interactor interactor) =>
            isActiveAndEnabled && !InventorySession.IsOpenFor(interactor) && clue && clue.IsValid && gate && !gate.IsOpening && !IsComplete;

        public void Interact(Interactor interactor)
        {
            if (!CanInteract(interactor) || !interactor) return;
            if (IsEntering) Cancel();
            else
            {
                var modal = Fuses.FuseInventory.Resolve(interactor)?.Session;
                if (!modal || !modal.OpenPuzzle(interactor, this, Cancel)) return;
                user = interactor;
                session = modal;
            }
        }

        public void OnFocusExit(Interactor interactor)
        {
            if (user == interactor) Cancel();
        }

        private void Update()
        {
            if (!IsEntering) return;
            if (closeAt > 0)
            {
                if (Time.unscaledTime >= closeAt) Cancel();
                return;
            }
            if (!user.isActiveAndEnabled || !ReferenceEquals(user.CurrentTarget, this))
            {
                Cancel();
                return;
            }
            var keyboard = Keyboard.current;
            if (session.Clicked)
            {
                for (int i = 0; i < 10; i++)
                    if (Digit(i).Contains(session.LocalPointer)) { EnterDigit(i); return; }
                if (EraseButton.Contains(session.LocalPointer)) Erase();
                else if (ClearButton.Contains(session.LocalPointer)) Clear();
                else if (CloseButton.Contains(session.LocalPointer)) Cancel();
                else if (SubmitButton.Contains(session.LocalPointer)) Submit();
                return;
            }
            if (keyboard == null) return;
            if (keyboard.tabKey.wasPressedThisFrame) Cancel();
            else if (keyboard.backspaceKey.wasPressedThisFrame) Erase();
            else if (keyboard.deleteKey.wasPressedThisFrame) Clear();
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) Submit();
            else
            {
                for (int i = 0; i < 10; i++)
                {
                    var digit = i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1);
                    var pad = i == 0 ? Key.Numpad0 : Key.Numpad1 + (i - 1);
                    if (keyboard[digit].wasPressedThisFrame || keyboard[pad].wasPressedThisFrame) EnterDigit(i);
                }
            }
        }

        public void EnterDigit(int digit)
        {
            if (closeAt > 0 || !IsEntering || digit < 0 || digit > 9) return;
            if (incorrect) Clear();
            if (Entry.Length >= 4) return;
            Entry += digit.ToString();
            lastDigit = digit;
            pressedAt = Time.unscaledTime;
        }

        public void Erase()
        {
            if (closeAt > 0 || !IsEntering || Entry.Length == 0) return;
            incorrect = false;
            Entry = Entry.Substring(0, Entry.Length - 1);
        }

        public void Clear()
        {
            Entry = "";
            incorrect = false;
        }

        public void Cancel()
        {
            closeAt = 0;
            lastDigit = -1;
            var modal = session;
            session = null;
            user = null;
            if (modal) modal.ClosePuzzle(this);
            Clear();
        }

        public bool Submit()
        {
            if (!IsEntering || Entry.Length != 4 || !CanInteract(user)) return false;
            incorrect = !Accept(Entry);
            if (incorrect) return false;
            closeAt = Time.unscaledTime + confirmationSeconds;
            return true;
        }

        private bool Accept(string code)
        {
            if (code != clue.Code) return false;
            gate.Release();
            return true;
        }

#if UNITY_EDITOR
        internal bool SubmitForPreset(Interactor actor, CodeClue document)
        {
            if (!Application.isPlaying || !CanInteract(actor) || document != clue || !document.IsInspected ||
                !Accept(document.Code)) return false;
            gate.FinishMotionForPreset();
            return IsComplete;
        }
#endif
        private void OnUnlocked(EnvironmentalGate source)
        {
            if (closeAt <= 0) Cancel();
            if (indicator && unlockedMaterial) indicator.sharedMaterial = unlockedMaterial;
            Completed?.Invoke(this);
        }

        private static Rect Digit(int i)
        {
            int index = i == 0 ? 10 : i - 1;
            return new Rect(235 + index % 3 * 112, 137 + index / 3 * 56, 106, 50);
        }

        private static Rect ClearButton => new Rect(235, 305, 106, 50);
        private static Rect EraseButton => new Rect(459, 305, 106, 50);
        private static Rect SubmitButton => new Rect(235, 366, 202, 46);
        private static Rect CloseButton => new Rect(445, 366, 120, 46);

        private void OnGUI()
        {
            if (!IsEntering || !session || Event.current.type != EventType.Repaint) return;
            text ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 22 };
            var saved = GUI.color;
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(InventorySession.Origin, Quaternion.identity, Vector3.one * InventorySession.Scale);
            InventorySession.Box(new Rect(212, 12, 376, 416), new Color(.055f, .075f, .09f, .99f));
            bool granted = closeAt > 0;
            var ink = granted ? new Color(.36f, .95f, .68f) : incorrect ? new Color(1f, .5f, .3f) : Color.white;
            InventorySession.Write(new Rect(230, 18, 340, 42),
                granted ? "ACCESS GRANTED" : incorrect ? "INCORRECT CODE" : "SECURITY   /   LOCKED", ink, text);
            for (int i = 0; i < 4; i++)
            {
                var cell = new Rect(235 + i * 84, 65, 78, 60);
                InventorySession.Box(cell, new Color(.02f, .04f, .045f));
                InventorySession.Write(cell, i < Entry.Length ? Entry[i].ToString() : "_", ink, text);
            }
            for (int i = 0; i < 10; i++)
            {
                var rect = Digit(i);
                bool down = i == lastDigit && Time.unscaledTime - pressedAt < .14f;
                InventorySession.Box(rect, down ? new Color(.65f, .44f, .16f) :
                    rect.Contains(session.LocalPointer) ? new Color(.28f, .37f, .4f) : new Color(.14f, .18f, .2f));
                if (down) rect.y += 3;
                InventorySession.Write(rect, i.ToString(), Color.white, text);
            }
            session.Button(ClearButton, "Del", "Clear", !granted);
            session.Button(EraseButton, null, "Erase", !granted);
            session.Button(SubmitButton, "Enter", "Confirm", !granted && Entry.Length == 4);
            session.Button(CloseButton, "Tab", "Close", !granted);
            GUI.matrix = matrix;
            session.DrawPointer();
            GUI.color = saved;
        }
    }
}
