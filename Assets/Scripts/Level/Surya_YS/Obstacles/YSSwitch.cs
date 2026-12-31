using System;
using UnityEngine;

namespace SuryaYS
{
    public sealed class YSSwitch : MonoBehaviour, IInteractable
    {
        [SerializeField] private GravityDeviceController device;
        [SerializeField] private Vector3 requiredUp;
        [SerializeField] private string action;
        [SerializeField] private string instruction;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Material amber;
        [SerializeField] private Material cyan;
        [SerializeField] private YSGravityBody energyBody;
        [SerializeField] private BoxCollider receiver;

        private bool activated;
        public event Action Changed;
        public string Instruction => instruction;
        public bool Satisfied => activated && (energyBody == null || InReceiver());
        public string InteractionPrompt => Satisfied ? action + " - secured" : action;

        public bool CanInteract(Interactor interactor) => interactor.PlayerController != null;

        private bool InReceiver()
        {
            return receiver.enabled && receiver.gameObject.activeInHierarchy &&
                receiver.bounds.Contains(energyBody.Position);
        }

        public void Interact(Interactor interactor)
        {
            if (!device.IsUnlocked || Satisfied || !interactor.PlayerController.IsGrounded ||
                Vector3.Dot(interactor.PlayerController.Up, requiredUp) < 0.995f)
                return;

            if (energyBody != null)
            {
                if (!InReceiver())
                    return;
                energyBody.Lock();
            }

            activated = true;
            indicator.sharedMaterial = cyan;
            Changed?.Invoke();
        }

        public void ResetSwitch()
        {
            activated = false;
            if (energyBody != null)
                energyBody.Restore();
            indicator.sharedMaterial = amber;
            Changed?.Invoke();
        }
    }
}
