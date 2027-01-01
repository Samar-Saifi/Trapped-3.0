using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Survival.Fuses;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(FuseInventory))]
    public sealed partial class InventorySession : MonoBehaviour
    {
        [SerializeField] private Key inventoryKey = Key.Tab;
        [SerializeField, Min(.5f)] private float notificationSeconds = 2.4f;
        private static readonly Dictionary<FirstPersonController, InventorySession> sessions = new();
        private readonly List<SurvivalItem> groups = new();
        private readonly List<CodeClue> documents = new();
        private SurvivalItem combining;
        private bool showingDocuments;

        public void CombineAction()
        {
            if (!IsOpen || IsContextual || InStorage || showingDocuments || Examining || Selected == null) return;
            if (combining == null)
            {
                if (Selected is Fuse) return;
                Feedback = null;
                combining = Selected;
                return;
            }
            if (!inventory.Combine(combining, Selected))
            {
                Reject("These items cannot be combined.");
                return;
            }
            combining = null;
            inventory.GetGroups(groups);
            selected = groups.FindIndex(item => item.Definition.Id == ItemId.DriveAssembly);
            Feedback = null;
        }
        private bool reading;
        private bool reverse;
        private int documentIndex;
        public int DocumentCount => documents.Count;
        private FuseInventory inventory;

        internal bool CollectDocument(CodeClue note)
        {
            if (!note || !isActiveAndEnabled || HasModal || documents.Contains(note)) return false;
            documents.Add(note);
            Reject("Document acquired   /   " + note.Title);
            return true;
        }

        private void ToggleDocuments()
        {
            combining = null;
            showingDocuments = !showingDocuments;
            reading = reverse = false;
        }

        private void ReadDocument()
        {
            if (documents.Count == 0) return;
            reading = true;
            reverse = false;
            documents[documentIndex].Examined = true;
        }

        private void FlipDocument()
        {
            reverse = !reverse;
            if (reverse) documents[documentIndex].Discovered = true;
        }

        private void UpdateDocuments(Keyboard keys)
        {
            if (keys == null) return;
            if (reading)
            {
                if (keys.backspaceKey.wasPressedThisFrame) reading = false;
                else if (keys.fKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) FlipDocument();
                return;
            }
            if (keys.backspaceKey.wasPressedThisFrame) ToggleDocuments();
            else if (keys.upArrowKey.wasPressedThisFrame) documentIndex = Mathf.Max(0, documentIndex - 1);
            else if (keys.downArrowKey.wasPressedThisFrame) documentIndex = Mathf.Min(documents.Count - 1, documentIndex + 1);
            else if (keys.enterKey.wasPressedThisFrame) ReadDocument();
        }
        private PlayerInputHandler input;
        private FirstPersonController sessionOwner;
        private Interactor user;
        private IItemTarget target;
        private int openedFrame;
        private int closedFrame = -1;
        private int selected;
        private bool previousLook;
        private bool committing;
        private Vector2 pointer;
        private Component puzzle;
        private Action cancelPuzzle;
        public bool HasModal => IsOpen || puzzle;
        internal bool Clicked => Time.frameCount != openedFrame && Mouse.current?.leftButton.wasPressedThisFrame == true;
        internal bool Pressed => Mouse.current?.leftButton.isPressed == true;
        public bool IsOpen { get; private set; }
        public bool IsContextual => target != null;
        public int GroupCount => groups.Count;
        public SurvivalItem Selected => selected < groups.Count ? groups[selected] : null;
        public string Feedback { get; private set; }

        public static bool IsOpenFor(Interactor interactor) => interactor && interactor.PlayerController &&
            sessions.TryGetValue(interactor.PlayerController, out var session) && session.IsOpen;

        private void Awake() => inventory = GetComponent<FuseInventory>();

        private void OnEnable() => inventory.ItemChanged += Notify;

        private void OnDisable()
        {
            Close();
            inventory.ItemChanged -= Notify;
            notifications.Clear();
            Feedback = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Close();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Close();
        }

        private bool Acquire(Interactor interactor)
        {
            if (HasModal || committing || closedFrame == Time.frameCount || !isActiveAndEnabled || !inventory.isActiveAndEnabled ||
                !interactor || interactor.PlayerController != inventory.Owner || !inventory.Owner ||
                sessions.ContainsKey(interactor.PlayerController) || !interactor.isActiveAndEnabled) return false;
            var controls = inventory.Owner.InputHandler;
            if (!controls || !controls.isActiveAndEnabled || !controls.LookEnabled) return false;
            // A generator owns the same reversible look gate while repairing.
            previousLook = controls.SetLookEnabled(false);
            if (!previousLook) return false;
            input = controls;
            user = interactor;
            sessionOwner = inventory.Owner;
            sessions.Add(sessionOwner, this);
            openedFrame = Time.frameCount;
            pointer = new Vector2(Screen.width * .5f, Screen.height * .5f);
            return true;
        }

        internal bool OpenPuzzle(Interactor actor, Component owner, Action cancel)
        {
            if (!owner || !ReferenceEquals(actor.CurrentTarget, owner) || !Acquire(actor)) return false;
            puzzle = owner;
            cancelPuzzle = cancel;
            return true;
        }

        internal void ClosePuzzle(Component owner)
        {
            if (puzzle == owner) Close();
        }

        public bool Open(Interactor interactor, IItemTarget context = null)
        {
            if (context != null && (!interactor || !ReferenceEquals(interactor.CurrentTarget, context) ||
                !context.CanUse(interactor))) return false;
            if (!Acquire(interactor)) return false;
            showingDocuments = reading = reverse = false;
            target = context;
            IsOpen = true;
            selected = 0;
            inventory.GetGroups(groups);
            Feedback = null;
            return true;
        }

        public void Close()
        {
            if (ReferenceEquals(sessionOwner, null)) return;
            closedFrame = Time.frameCount;
            locker = null;
            EndPreview();
            IsOpen = false;
            if (input) input.SetLookEnabled(previousLook);
            sessions.Remove(sessionOwner);
            sessionOwner = null;
            input = null;
            user = null;
            target = null;
            combining = null;
            groups.Clear();
            puzzle = null;
            var cancel = cancelPuzzle;
            cancelPuzzle = null;
            cancel?.Invoke();
        }

        public void Select(int index)
        {
            if (IsOpen && !Examining && index >= 0 && index < groups.Count) selected = index;
        }

        public bool UseSelected()
        {
            if (!IsOpen || !IsContextual || committing || Time.frameCount == openedFrame) return false;
            var item = Selected;
            var original = target;
            var actor = user;
            bool eligible = Eligible();
            committing = true;
            Close();
            try
            {
                if (!eligible || original is not Component component || !component ||
                    !ReferenceEquals(actor.CurrentTarget, original) || !original.CanUse(actor) ||
                    !StillInReach(actor, component)) return Reject("Target is no longer available.");
                if (item == null || !inventory.Contains(item)) return Reject("Choose a carried item.");
                string error = original.Use(inventory, actor, item);
                return error == null || Reject(error);
            }
            finally { committing = false; }
        }

        private bool Eligible() => inventory.isActiveAndEnabled && inventory.Owner && inventory.Owner.isActiveAndEnabled &&
            user && user.isActiveAndEnabled && user.PlayerController == inventory.Owner &&
            input && input.isActiveAndEnabled && input.LookEnabled && inventory.Owner == sessionOwner;

        private static bool StillInReach(Interactor actor, Component component)
        {
            var origin = actor.transform.position;
            int mask = ~(1 << actor.PlayerController.gameObject.layer);
            return Physics.Raycast(origin, actor.transform.forward, out var hit, 3f, mask, QueryTriggerInteraction.Collide)
                && hit.collider.GetComponentInParent<IItemTarget>() == component as IItemTarget;
        }

        internal void ShowFeedback(string message) => Reject(message);

        private bool Reject(string message)
        {
            Feedback = message;
            feedbackUntil = Time.unscaledTime + notificationSeconds;
            return false;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (!ReferenceEquals(puzzle, null))
            {
                if (!Eligible() || !puzzle || !ReferenceEquals(user.CurrentTarget, puzzle)) Close();
                else MovePointer();
                return;
            }
            if (!IsOpen)
            {
                if (keyboard != null && keyboard[inventoryKey].wasPressedThisFrame && inventory.Owner)
                    Open(inventory.Owner.GetComponentInChildren<Interactor>());
                return;
            }
            if (!Eligible() || (target != null && (target is not Component component || !component ||
                !ReferenceEquals(user.CurrentTarget, target) || !StillInReach(user, component))))
            {
                Close();
                Reject("Interaction interrupted.");
                return;
            }
            if (Time.frameCount == openedFrame) return;
            if (input.InteractPressed)
            {
                if (user.CurrentTarget is GeneratorInteractable) Close();
                return;
            }
            if (InStorage)
            {
                UpdateStorage(keyboard);
                return;
            }
            if (Examining)
            {
                if (keyboard?[inventoryKey].wasPressedThisFrame == true) Close();
                else UpdatePreview(keyboard);
                return;
            }
            if (keyboard != null)
            {
                if (!IsContextual && !showingDocuments && keyboard.xKey.wasPressedThisFrame)
                {
                    Examine();
                    return;
                }
                if (!IsContextual && keyboard.dKey.wasPressedThisFrame)
                {
                    ToggleDocuments();
                    return;
                }
                if (showingDocuments && !keyboard[inventoryKey].wasPressedThisFrame)
                {
                    UpdateDocuments(keyboard);
                    if (showingDocuments) ReadPointer();
                    return;
                }
                if (combining != null && keyboard.backspaceKey.wasPressedThisFrame)
                {
                    combining = null;
                    Feedback = null;
                    return;
                }
                if (!IsContextual && keyboard.cKey.wasPressedThisFrame)
                {
                    CombineAction();
                    return;
                }
                if (keyboard[inventoryKey].wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame)
                {
                    Close();
                    return;
                }
                if (keyboard.leftArrowKey.wasPressedThisFrame) Select(selected - 1);
                if (keyboard.rightArrowKey.wasPressedThisFrame) Select(selected + 1);
                if (keyboard.upArrowKey.wasPressedThisFrame) Select(selected - Columns);
                if (keyboard.downArrowKey.wasPressedThisFrame) Select(selected + Columns);
                if (Selected != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                {
                    if (combining != null) CombineAction();
                    else UseSelected();
                }
            }
            if (IsOpen) ReadPointer();
        }
    }
}
