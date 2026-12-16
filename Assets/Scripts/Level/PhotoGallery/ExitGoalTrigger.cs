using UnityEngine;

namespace Trapped.PhotoGallery
{
    [RequireComponent(typeof(Collider))]
    public class ExitGoalTrigger : MonoBehaviour
    {
        [SerializeField] private PhotoGalleryLevelManager levelManager;

        private bool triggered;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (triggered || levelManager == null) return;
            if (other.GetComponentInParent<PhotoInventory>() == null && other.GetComponentInParent<FirstPersonController>() == null)
            {
                return;
            }

            triggered = true;
            levelManager.NotifyReachedExit();
        }

        public void ResetTrigger() => triggered = false;
    }
}
