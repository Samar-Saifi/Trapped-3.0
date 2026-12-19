using UnityEngine;

namespace Trapped.Gameplay
{
    public class GameplayExitTrigger : MonoBehaviour
    {
        [HideInInspector] public TrappedGameplayController controller;

        void OnTriggerEnter(Collider other)
        {
            if (controller != null && other.GetComponentInParent<FirstPersonController>() != null)
                controller.TryCompleteGameplay();
        }
    }
}
