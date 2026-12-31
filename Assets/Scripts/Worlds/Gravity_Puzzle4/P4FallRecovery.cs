using UnityEngine;

namespace SuryaP4
{
    public sealed class P4FallRecovery : MonoBehaviour
    {
        [SerializeField] private P4CheckpointManager manager;

        public void Configure(P4CheckpointManager owner) => manager = owner;

        private void OnTriggerEnter(Collider other)
        {
            FirstPersonController player = other.GetComponentInParent<FirstPersonController>();
            if (player != null) manager?.Recover(player);
        }
    }
}
