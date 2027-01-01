using UnityEngine;

namespace SuryaP4
{
    public sealed class P4CompletionTrigger : MonoBehaviour
    {
        [SerializeField] private P4ReactorController reactor;
        private bool completed;
        public void Configure(P4ReactorController engine) => reactor = engine;
        private void OnTriggerEnter(Collider other)
        {
            if (completed || reactor == null || !reactor.Powered || other.GetComponentInParent<FirstPersonController>() == null) return;
            completed = true;
            if (GameManager.Instance != null) GameManager.Instance.CompleteLevel();
            P4HUDController.Find()?.Notify("NEXT SECTOR REACHED", 5f);
        }
    }
}
