using UnityEngine;

namespace Trapped.Gameplay
{
    public class SafeCheckpointVolume : MonoBehaviour
    {
        public string requiredSolvedStageId = "A2";
        public Transform safePoint;
        [HideInInspector] public TrappedGameplayController controller;

        void OnTriggerEnter(Collider other)
        {
            if (controller != null && other.GetComponentInParent<FirstPersonController>() != null)
                controller.PromoteSafePoint(requiredSolvedStageId, safePoint != null ? safePoint : transform);
        }
    }
}
