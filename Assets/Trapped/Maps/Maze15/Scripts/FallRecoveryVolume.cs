using UnityEngine;

namespace Trapped.Gameplay
{
    public class FallRecoveryVolume : MonoBehaviour
    {
        [HideInInspector] public TrappedGameplayController controller;

        void OnTriggerEnter(Collider other)
        {
            if (controller != null && other.GetComponentInParent<FirstPersonController>() != null)
                controller.RecoverFromFall();
        }
    }
}
