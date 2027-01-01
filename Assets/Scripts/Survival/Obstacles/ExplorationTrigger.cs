using System;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class ExplorationTrigger : MonoBehaviour
    {
        [SerializeField] private string identifier;
        public string Identifier => identifier;
        public bool IsDiscovered { get; private set; }
        public event Action<ExplorationTrigger, FirstPersonController> Discovered;

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        private void Awake()
        {
            if (!GetComponent<BoxCollider>().isTrigger)
                Debug.LogWarning("Exploration volume requires a trigger collider.", this);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsDiscovered || !isActiveAndEnabled) return;
            var player = other.GetComponentInParent<FirstPersonController>();
            if (!player) return;
            IsDiscovered = true;
            Discovered?.Invoke(this, player);
        }
    }
}
