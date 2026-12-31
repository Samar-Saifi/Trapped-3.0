using System;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class MovableObstruction : MonoBehaviour, IInteractable
    {
        [SerializeField] private Vector3 localDisplacement = Vector3.right * 1.5f;
        [SerializeField, Min(.1f)] private float duration = 1.5f;
        private Vector3 start;
        private Vector3 destination;
        private BoxCollider body;
        private bool valid;
        public bool IsMoving { get; private set; }
        public bool IsBlocked { get; private set; }
        public bool IsComplete { get; private set; }
        public float Progress { get; private set; }
        public event Action<MovableObstruction> Completed;
        public string InteractionPrompt => IsBlocked ? "Clear the trolley path" :
            IsMoving ? "Moving trolley..." : "Move trolley";

        private void Awake()
        {
            body = GetComponent<BoxCollider>();
            start = transform.localPosition;
            destination = start + transform.localRotation * localDisplacement;
            valid = localDisplacement.sqrMagnitude > .01f && duration > 0 && !body.isTrigger;
            if (!valid) Debug.LogWarning("Trolley needs a displacement, positive duration and solid collider.", this);
        }

        public bool CanInteract(Interactor interactor) => valid && isActiveAndEnabled && !IsComplete && !InventorySession.IsOpenFor(interactor);

        public void Interact(Interactor interactor)
        {
            if (CanInteract(interactor)) IsMoving = true;
        }

        private void FixedUpdate() => Advance(Time.fixedDeltaTime);

#if UNITY_EDITOR
        internal void FinishMotionForPreset() => Advance(60f);
#endif

        private void Advance(float seconds)
        {
            if (!IsMoving) return;
            float next = Mathf.MoveTowards(Progress, 1f, seconds / duration);
            var position = Vector3.Lerp(start, destination, Mathf.SmoothStep(0, 1, next));
            var delta = position - transform.localPosition;
            if (transform.parent) delta = transform.parent.TransformVector(delta);
            var halfSize = Vector3.Scale(body.size, transform.lossyScale) * .5f;
            var localDelta = Quaternion.Inverse(transform.rotation) * delta;
            halfSize += new Vector3(Mathf.Abs(localDelta.x), Mathf.Abs(localDelta.y), Mathf.Abs(localDelta.z)) * .5f;
            var center = transform.TransformPoint(body.center) + delta * .5f;
            IsBlocked = false;
            foreach (var hit in Physics.OverlapBox(center, halfSize, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.GetComponentInParent<FirstPersonController>()) continue;
                IsBlocked = true;
                return;
            }
            transform.localPosition = position;
            Progress = next;
            if (Progress < 1f) return;
            IsMoving = false;
            IsComplete = true;
            Completed?.Invoke(this);
        }
    }
}
