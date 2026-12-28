using System;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class LabReturnRelease : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameObject gate;
        [SerializeField] private Transform handle;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Material unlockedMaterial;
        [SerializeField] private bool valve;
        [SerializeField, Min(0.1f)] private float turnDuration = 1.2f;
        private float progress;
        private Quaternion initialRotation;

        public bool IsUnlocked { get; private set; }
        public bool IsOperating { get; private set; }
        public event Action<LabReturnRelease> Unlocked;
        public string InteractionPrompt => IsOperating ? "Turning valve..." :
            valve ? "Turn return valve" : "Release maintenance hatch";

        private void Awake() => initialRotation = handle.localRotation;

        public bool CanInteract(Interactor interactor)
        {
            if (!isActiveAndEnabled || IsUnlocked || !interactor || !interactor.PlayerController ||
                InventorySession.IsOpenFor(interactor)) return false;
            var player = interactor.PlayerController;
            Vector3 approach = transform.InverseTransformPoint(player.CapsuleCenter);
            if (approach.z <= player.Radius || Mathf.Abs(approach.x) > 1.2f || approach.z > 2.5f) return false;
            var collider = GetComponent<BoxCollider>();
            if (interactor.CurrentHit.collider != collider || !ReferenceEquals(interactor.CurrentTarget, this))
                return false;
            var origin = interactor.transform.position;
            var direction = interactor.CurrentHit.point - origin;
            int mask = ~(1 << player.gameObject.layer);
            return Physics.Raycast(origin, direction, out var hit, direction.magnitude + 0.01f, mask,
                QueryTriggerInteraction.Collide) && hit.collider == collider;
        }

        public void Interact(Interactor interactor)
        {
            if (IsOperating || !CanInteract(interactor)) return;
            BeginRelease();
        }

        private void BeginRelease()
        {
            if (valve) IsOperating = true;
            else Unlock();
        }

        private void Update() => Advance(Time.deltaTime);

#if UNITY_EDITOR
        internal void ReleaseForPreset()
        {
            if (IsUnlocked || IsOperating) return;
            BeginRelease();
            Advance(60f);
        }
#endif

        private void Advance(float delta)
        {
            if (!IsOperating) return;
            progress = Mathf.MoveTowards(progress, 1f, delta / turnDuration);
            handle.localRotation = initialRotation * Quaternion.Euler(0, 0, progress * 360f);
            if (progress >= 1f) Unlock();
        }

        private void Unlock()
        {
            IsOperating = false;
            IsUnlocked = true;
            if (!valve) handle.localRotation = initialRotation * Quaternion.Euler(0, 0, -90f);
            gate.SetActive(false);
            GetComponent<BoxCollider>().enabled = false;
            // Lift the control clear of the passage with the hatch.
            transform.localPosition += Vector3.up * 1.22f;
            indicator.sharedMaterial = unlockedMaterial;
            Unlocked?.Invoke(this);
        }
    }
}
