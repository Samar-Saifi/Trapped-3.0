using TMPro;
using UnityEngine;

namespace SuryaYS
{
    public sealed class YSInteractionPrompt : MonoBehaviour
    {
        [SerializeField] private Interactor interactor;
        [SerializeField] private TMP_Text label;
        [SerializeField] private GameObject prompt;

        private IInteractable target;
        private GameManager manager;
        private string lastMessage;

        private void OnEnable()
        {
            interactor.TargetChanged += SetTarget;
            if (manager != null)
                manager.PlayerRespawned += OnRespawn;
            SetTarget(interactor.CurrentTarget);
        }

        private void Start()
        {
            manager = GameManager.Instance;
            manager.PlayerRespawned += OnRespawn;
        }

        private void OnDisable()
        {
            if (interactor != null)
                interactor.TargetChanged -= SetTarget;
            if (manager != null)
                manager.PlayerRespawned -= OnRespawn;
            target = null;
            if (prompt != null)
                prompt.SetActive(false);
        }

        private void OnRespawn(Vector3 position)
        {
            SetTarget(null);
        }

        private void SetTarget(IInteractable next)
        {
            target = next;
            Refresh();
        }

        private void LateUpdate()
        {
            Refresh();
        }

        private void Refresh()
        {
            bool visible = interactor != null && interactor.isActiveAndEnabled && target != null &&
                (target is not Object unityObject || unityObject != null) &&
                target.CanInteract(interactor);
            if (prompt.activeSelf != visible)
                prompt.SetActive(visible);
            if (!visible)
                return;

            string message = target.InteractionPrompt;
            if (message != lastMessage)
            {
                label.text = "[ E ]  " + message;
                lastMessage = message;
            }
        }
    }
}
