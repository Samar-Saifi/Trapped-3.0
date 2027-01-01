using UnityEngine;

namespace SuryaP4
{
    public sealed class P4CheckpointManager : MonoBehaviour
    {
        [SerializeField] private FirstPersonController player;
        [SerializeField] private P4HUDController hud;
        [SerializeField] private Transform initialCheckpoint;
        private Vector3 position;
        private Vector3 forward = Vector3.forward;
        private Vector3 up = Vector3.up;
        private float nextRecovery;
        private bool initialized;

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<FirstPersonController>();
            if (hud == null) hud = FindAnyObjectByType<P4HUDController>();
            if (initialCheckpoint != null) SetCheckpoint(initialCheckpoint.position, initialCheckpoint.forward, initialCheckpoint.up);
            else Debug.LogError("[P4] Initial checkpoint is not assigned.", this);
        }

        public void Configure(FirstPersonController target, P4HUDController display, Transform initial)
        {
            player = target; hud = display; initialCheckpoint = initial;
        }

        public void SetCheckpoint(Vector3 point, Vector3 facing, Vector3 surfaceUp)
        {
            position = point; up = surfaceUp.sqrMagnitude > .5f ? surfaceUp.normalized : Vector3.up;
            Vector3 tangent = Vector3.ProjectOnPlane(facing, up); forward = tangent.sqrMagnitude > .01f ? tangent.normalized : Vector3.ProjectOnPlane(Vector3.forward, up).normalized;
            initialized = true;
            if (GameManager.Instance != null) GameManager.Instance.AddCheckpoint(position, forward, up);
        }

        public void Recover(FirstPersonController fallingPlayer)
        {
            if (!initialized || fallingPlayer == null || fallingPlayer != player || Time.time < nextRecovery) return;
            if (Vector3.Dot(fallingPlayer.Up, up) < .99f && !fallingPlayer.CanFlipGravity) { nextRecovery = Time.time + .2f; return; }
            nextRecovery = Time.time + 1.5f;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddCheckpoint(position, forward, up);
                GameManager.Instance.Respawn();
            }
            else
            {
                if (Vector3.Dot(fallingPlayer.Up, up) < .99f && fallingPlayer.CanFlipGravity) fallingPlayer.SetGravityUp(up);
                if (!fallingPlayer.ScriptedMoveActive)
                {
                    fallingPlayer.BeginScriptedMove(); fallingPlayer.transform.position = position; fallingPlayer.SetFeetPosition(position); Physics.SyncTransforms(); fallingPlayer.EndScriptedMove(Vector3.zero);
                    float yaw = Vector3.SignedAngle(fallingPlayer.Facing, forward, fallingPlayer.Up); fallingPlayer.AddYaw(yaw);
                }
            }
            hud?.Notify("RECOVERED AT THE LAST SAFE PLATFORM", 2f);
        }
    }

}
