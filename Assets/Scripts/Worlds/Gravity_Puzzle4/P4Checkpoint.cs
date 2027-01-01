using UnityEngine;

namespace SuryaP4
{
    public sealed class P4Checkpoint : MonoBehaviour
    {
        [SerializeField] private P4CheckpointManager manager;
        [SerializeField] private Vector3 safeUp = Vector3.up;

        public void Configure(P4CheckpointManager owner, Vector3 up)
        {
            manager = owner;
            safeUp = up;
        }

        private void OnTriggerEnter(Collider other)
        {
            FirstPersonController player = other.GetComponentInParent<FirstPersonController>();
            if (player != null && manager != null && Vector3.Dot(player.Up, safeUp) > .9f)
                manager.SetCheckpoint(player.transform.position, player.Facing, safeUp);
        }
    }
}
