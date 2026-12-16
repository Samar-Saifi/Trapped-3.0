using UnityEngine;

namespace Trapped.PhotoGallery
{
    [RequireComponent(typeof(Collider))]
    public class CheckpointTrigger : MonoBehaviour
    {
        [SerializeField] private string checkpointId = "CP_Start";
        [SerializeField] private Transform respawnPoint;
        [SerializeField] private CheckpointSystem checkpointSystem;

        private Collider triggerCollider;

        public string CheckpointId => checkpointId;
        public Transform RespawnPoint => respawnPoint != null ? respawnPoint : transform;

        private void Awake()
        {
            triggerCollider = GetComponent<Collider>();
            if (triggerCollider != null) triggerCollider.isTrigger = true;
            if (respawnPoint == null) respawnPoint = transform;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (checkpointSystem == null) return;
            if (other.GetComponentInParent<PhotoInventory>() != null || other.GetComponentInParent<FirstPersonController>() != null)
            {
                checkpointSystem.ReachCheckpoint(checkpointId, RespawnPoint);
            }
        }
    }
}
