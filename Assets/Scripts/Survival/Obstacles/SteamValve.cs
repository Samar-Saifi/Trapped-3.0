using System;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class SteamValve : MonoBehaviour, IInteractable
    {
        [SerializeField] private EnvironmentalGate passage;
        [SerializeField] private Transform steam;
        [SerializeField] private Transform wheel;
        [SerializeField, Min(0.1f)] private float shutdownSeconds = 2f;
        [SerializeField] private Transform[] vapor;
        private Vector3 steamScale;
        private float clearedUntil;
        private GUIStyle message;
        private Quaternion wheelRotation;
        public float Progress { get; private set; }
        public bool IsShuttingDown { get; private set; }
        public bool IsComplete => passage && passage.IsUnlocked;
        public event Action<SteamValve> Completed;
        public string InteractionPrompt => IsShuttingDown ? $"Steam shutdown {Progress:P0}" : "Shut off steam";

        private void Awake()
        {
            if (!passage) Debug.LogWarning("Steam valve needs its remote passage.", this);
            if (steam) steamScale = steam.localScale;
            if (wheel) wheelRotation = wheel.localRotation;
        }

        private void OnEnable()
        {
            if (passage) passage.Unlocked += OnUnlocked;
        }

        private void OnDisable()
        {
            if (passage) passage.Unlocked -= OnUnlocked;
        }

        public bool CanInteract(Interactor interactor) =>
            isActiveAndEnabled && passage && !IsComplete && !passage.IsOpening && !InventorySession.IsOpenFor(interactor);

        public void Interact(Interactor interactor)
        {
            if (CanInteract(interactor)) IsShuttingDown = true;
        }

        private void Update() => Advance(Time.deltaTime);

#if UNITY_EDITOR
        internal void FinishMotionForPreset()
        {
            Advance(60f);
            passage.FinishMotionForPreset();
        }
#endif

        private void Advance(float delta)
        {
            if (!passage || IsComplete) return;
            if (vapor != null)
            {
                for (int i = 0; i < vapor.Length; i++)
                {
                    if (!vapor[i]) continue;
                    float t = Mathf.Repeat(Time.time * .72f + i * .137f, 1);
                    float drift = Mathf.Sin(i * 3.8f + t * 4);
                    vapor[i].localPosition = new Vector3(drift * t * .29f, 1.03f - t * 2.1f, Mathf.Sin(i) * t * .29f);
                    vapor[i].localScale = Vector3.one * (Mathf.Sin(t * Mathf.PI) * .51f + .14f) * (1 - Progress);
                }
            }
            if (!IsShuttingDown) return;
            Progress = Mathf.MoveTowards(Progress, 1, delta / Mathf.Max(.1f, shutdownSeconds));
            if (wheel) wheel.localRotation = wheelRotation * Quaternion.Euler(0, 0, 360 * Progress);
            if (steam) steam.localScale = steamScale * (1 - Progress);
            if (Progress >= 1) passage.Release();
        }

        private void OnGUI()
        {
            if (clearedUntil <= Time.unscaledTime || Event.current.type != EventType.Repaint) return;
            message ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
            var color = GUI.color;
            var box = new Rect(Screen.width * .5f - 110, Screen.height * .75f, 220, 36);
            InventorySession.Box(box, new Color(.055f, .075f, .09f, .95f));
            InventorySession.Write(box, "Steam passage clear", Color.white, message);
            GUI.color = color;
        }

        private void OnUnlocked(EnvironmentalGate gate)
        {
            IsShuttingDown = false;
            Progress = 1;
            clearedUntil = Time.unscaledTime + 2;
            Completed?.Invoke(this);
        }
    }
}
