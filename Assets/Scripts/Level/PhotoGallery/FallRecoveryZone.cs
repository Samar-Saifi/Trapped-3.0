using UnityEngine;

namespace Trapped.PhotoGallery
{
    [RequireComponent(typeof(Collider))]
    public class FallRecoveryZone : MonoBehaviour
    {
        [SerializeField] private CheckpointSystem checkpointSystem;
        [SerializeField] private PhotoGalleryHUD hud;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            FirstPersonController fpc = other.GetComponentInParent<FirstPersonController>();
            if (fpc == null || checkpointSystem == null) return;

            checkpointSystem.RespawnPlayerAtLastCheckpoint(fpc.transform);
            if (hud != null)
            {
                hud.ShowStatus("Returned to last checkpoint");
            }
        }
    }
}
