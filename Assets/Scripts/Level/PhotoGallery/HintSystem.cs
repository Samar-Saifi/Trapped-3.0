using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class HintSystem : MonoBehaviour
    {
        [SerializeField] private GhostArrow ghostArrow;
        [SerializeField] private float fallbackGlowDelay = 75f;
        [SerializeField] private int fallbackFailThreshold = 3;

        private AnchorZone activeTargetAnchor;
        private float idleTimer;
        private int failedAttempts;
        private bool glowShown;
        private bool arrowShown;

        public float IdleTimer => idleTimer;
        public int FailedAttempts => failedAttempts;

        public void SetActivePuzzle(AnchorZone targetAnchor)
        {
            if (activeTargetAnchor != null && activeTargetAnchor.HintGlow != null)
            {
                activeTargetAnchor.HintGlow.SetGlowActive(false);
            }

            activeTargetAnchor = targetAnchor;
            idleTimer = 0f;
            failedAttempts = 0;
            glowShown = false;
            arrowShown = false;

            if (ghostArrow != null) ghostArrow.Hide();
        }

        public void RegisterFailedPlacement()
        {
            if (activeTargetAnchor == null || activeTargetAnchor.IsOccupied) return;

            failedAttempts++;
            int threshold = activeTargetAnchor.PuzzleData != null
                ? activeTargetAnchor.PuzzleData.FailedAttemptsForArrow
                : fallbackFailThreshold;

            if (!arrowShown && failedAttempts >= threshold && ghostArrow != null)
            {
                arrowShown = true;
                ghostArrow.ShowTarget(activeTargetAnchor.TargetPose);
            }
        }

        private void Update()
        {
            if (activeTargetAnchor == null || activeTargetAnchor.IsOccupied) return;

            idleTimer += Time.deltaTime;
            float glowDelay = activeTargetAnchor.PuzzleData != null
                ? activeTargetAnchor.PuzzleData.GlowDelaySeconds
                : fallbackGlowDelay;

            if (!glowShown && idleTimer >= glowDelay)
            {
                glowShown = true;
                if (activeTargetAnchor.HintGlow != null)
                {
                    activeTargetAnchor.HintGlow.SetGlowActive(true);
                }
            }
        }
    }
}
