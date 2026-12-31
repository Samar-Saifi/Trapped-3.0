using UnityEngine;

namespace SuryaYS
{
    public sealed class YSResetStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private FirstPersonController player;
        [SerializeField] private YSGravityBody testBody;
        [SerializeField] private Transform spawn;
        [SerializeField] private YSGate gate;
        [SerializeField] private YSObservatory observatory;

        private bool pending;

        public string InteractionPrompt => observatory != null ? "Reset Observatory" :
            testBody != null ? "Reset calibration" : "Reset containment";

        public bool CanInteract(Interactor interactor)
        {
            return !pending && interactor.PlayerController == player && !player.ScriptedMoveActive &&
                player.CapsuleCenter.z < gate.Plane - 2f;
        }

        public void Interact(Interactor interactor)
        {
            if (CanInteract(interactor))
                pending = true;
        }

        private void FixedUpdate()
        {
            if (!pending || player.ScriptedMoveActive || GameManager.Instance.IsPaused)
                return;

            // Rotate before teleporting. A flip preserves the capsule center, not the feet.
            if (player.Up != Vector3.up)
            {
                if (!player.CanFlipGravity)
                    return;

                player.SetGravityUp(Vector3.up);
                if (player.Up != Vector3.up)
                    return;
            }

            GameManager.Instance.AddCheckpoint(spawn.position, spawn.forward, Vector3.up);
            GameManager.Instance.Respawn();
            if (testBody != null)
                testBody.Restore();
            gate.ResetGate();
            if (observatory != null)
                observatory.ResetMirrors();
            pending = false;
        }

        private void OnDisable()
        {
            pending = false;
        }
    }
}
