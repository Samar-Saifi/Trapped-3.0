using UnityEngine;

namespace Trapped.PhotoGallery
{
    [RequireComponent(typeof(Collider))]
    public class LadderClimbZone : MonoBehaviour
    {
        [SerializeField] private float climbSpeed = 4.2f;
        [SerializeField] private float topExitY = 8.05f;
        [SerializeField] private float bottomExitY = 4.05f;

        private FirstPersonController activePlayer;
        private bool isClimbing;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            FirstPersonController fpc = other.GetComponentInParent<FirstPersonController>();
            if (fpc == null) return;
            activePlayer = fpc;
        }

        private void OnTriggerStay(Collider other)
        {
            if (activePlayer == null) return;

            Vector2 move = PhotoGalleryInput.MoveAxis();
            bool climbUp = move.y > 0.1f || PhotoGalleryInput.JumpHeld();
            bool climbDown = move.y < -0.1f;

            if (!isClimbing && (climbUp || climbDown))
            {
                isClimbing = true;
                activePlayer.BeginScriptedMove();
            }

            if (!isClimbing) return;

            float dir = climbUp ? 1f : (climbDown ? -1f : 0f);
            Vector3 pos = activePlayer.transform.position;
            pos.y = Mathf.Clamp(pos.y + dir * climbSpeed * Time.deltaTime, bottomExitY, topExitY + 0.15f);

            // Nudge slightly onto top platform once reaching topExitY.
            if (climbUp && pos.y >= topExitY)
            {
                pos.y = topExitY;
                pos += transform.forward * 0.45f;
                activePlayer.transform.position = pos;
                activePlayer.SetFeetPosition(pos);
                ReleasePlayer();
                return;
            }

            activePlayer.transform.position = pos;
            activePlayer.SetFeetPosition(pos);
        }

        private void OnTriggerExit(Collider other)
        {
            FirstPersonController fpc = other.GetComponentInParent<FirstPersonController>();
            if (fpc != null && fpc == activePlayer)
            {
                ReleasePlayer();
                activePlayer = null;
            }
        }

        private void OnDisable()
        {
            ReleasePlayer();
            activePlayer = null;
        }

        private void ReleasePlayer()
        {
            if (isClimbing && activePlayer != null)
            {
                activePlayer.EndScriptedMove(Vector3.zero);
            }
            isClimbing = false;
        }
    }
}
