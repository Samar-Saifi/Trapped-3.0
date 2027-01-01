using System;
using UnityEngine;

namespace Survival.Fuses
{
    public enum DoorState { Closed, Opening, Open, Closing, Obstructed }

    [DisallowMultipleComponent, RequireComponent(typeof(FusePowerRequirement))]
    public sealed class FusePoweredDoor : MonoBehaviour
    {
        [SerializeField] private Transform leftPanel;
        [SerializeField] private Transform rightPanel;
        [SerializeField] private Vector3 leftClosed = new(-0.33f, 1.1f, 0f);
        [SerializeField] private Vector3 rightClosed = new(0.33f, 1.1f, 0f);
        [SerializeField, Min(0f)] private float displacement = 0.68f;
        [SerializeField, Min(0.01f)] private float openingDuration = 1.5f;
        [SerializeField, Min(0.01f)] private float closingDuration = 0.5f;
        [SerializeField] private BoxCollider passageBlocker;
        [SerializeField] private bool latchOpen;
        [SerializeField] private Vector3 safetyCenter = new(0, 1.1f, 0);
        [SerializeField] private Vector3 safetySize = new(1.32f, 2.2f, 0.44f);
        [SerializeField] private Renderer[] indicators = Array.Empty<Renderer>();
        [SerializeField] private Material offline;
        [SerializeField] private Material partial;
        [SerializeField] private Material online;

        private FusePowerRequirement requirement;
        public DoorState State { get; private set; }
        public float Travel { get; private set; }
        public bool IsUnlocked { get; private set; }
        public event Action<FusePoweredDoor> Unlocked;
        public event Action<FusePoweredDoor, DoorState> StateChanged;
        public event Action<FusePoweredDoor> Opened;
        public event Action<FusePoweredDoor> Closed;

        private void OnEnable()
        {
            requirement = GetComponent<FusePowerRequirement>();
            requirement.PowerChanged += OnPowerChanged;
            requirement.ProgressChanged += ShowProgress;
            PositionPanels();
            ShowProgress(requirement);
            UpdateState();
        }

        private void OnDisable()
        {
            requirement.PowerChanged -= OnPowerChanged;
            requirement.ProgressChanged -= ShowProgress;
        }

        private void OnPowerChanged(FusePowerRequirement source, bool powered) => UpdateState();

        private void ShowProgress(FusePowerRequirement source)
        {
            for (int i = 0; i < indicators.Length; i++)
                if (indicators[i])
                    indicators[i].sharedMaterial = source.IsPowered || IsUnlocked ? online : i < source.PoweredCount ? partial : offline;
        }

        private void FixedUpdate() => Advance(Time.fixedDeltaTime);

#if UNITY_EDITOR
        internal void FinishMotionForPreset() => Advance(60f);
#endif

        private void Advance(float delta)
        {
            UpdateState();
            if (State == DoorState.Open || State == DoorState.Closed || State == DoorState.Obstructed) return;
            bool closing = State == DoorState.Closing;
            float duration = closing ? closingDuration : openingDuration;
            float target = closing ? 0f : 1f;
            if (Travel == target) return;
            Travel = Mathf.MoveTowards(Travel, target, delta / Mathf.Max(0.01f, duration));
            PositionPanels();
            if (Travel != target) return;

            UpdateState();
            if (closing) Closed?.Invoke(this);
            else Opened?.Invoke(this);
        }

        private void PositionPanels()
        {
            var offset = Vector3.right * Mathf.SmoothStep(0f, displacement, Travel);
            leftPanel.localPosition = leftClosed - offset;
            rightPanel.localPosition = rightClosed + offset;
        }

        private void UpdateState()
        {
            DoorState next;
            bool unlock = latchOpen && !IsUnlocked && requirement.IsPowered;
            if (unlock) IsUnlocked = true;
            if (requirement.IsPowered || IsUnlocked) next = Travel >= 1f ? DoorState.Open : DoorState.Opening;
            else if (Travel <= 0f) next = DoorState.Closed;
            else next = !passageBlocker.enabled && Obstructed() ? DoorState.Obstructed : DoorState.Closing;

            // Commit the aperture before notifying observers or waiting for a physics tick.
            // Once sealed, contact with its outer face cannot interrupt the panels.
            passageBlocker.enabled = next != DoorState.Open && next != DoorState.Obstructed;
            if (unlock)
            {
                ShowProgress(requirement);
                Unlocked?.Invoke(this);
            }
            if (next == State) return;
            State = next;
            StateChanged?.Invoke(this, next);
        }

        internal bool IsExteriorApproach(FirstPersonController player)
        {
            Vector3 center = transform.InverseTransformPoint(player.CapsuleCenter);
            return center.z - player.Radius > 0.55f;
        }

        private bool Obstructed()
        {
            var halfSize = Vector3.Scale(safetySize * 0.5f, transform.lossyScale);
            var hits = Physics.OverlapBox(transform.TransformPoint(safetyCenter), halfSize,
                transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            // Check every collider independently. Future occupants can supply another actor component here.
            foreach (var hit in hits)
                if (hit.GetComponentInParent<FirstPersonController>()) return true;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(safetyCenter, safetySize);
        }
    }
}
