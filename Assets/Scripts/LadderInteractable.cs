using UnityEngine;

namespace Trapped.Gameplay
{
    public class LadderInteractable : MonoBehaviour
    {
        public Transform bottomMountPoint;
        public Transform topMountPoint;
        public Transform bottomDismountPoint;
        public Transform topDismountPoint;
        public float climbSpeed = 3.2f;
        public float capsuleRadius = 0.35f;
        public float capsuleHeight = 1.8f;

        FirstPersonController activeController;
        bool isClimbing;
        float progress01;

        public bool IsClimbing => isClimbing;

        public bool CanInteract(Vector3 playerFeet)
        {
            if (isClimbing) return true;
            if (bottomMountPoint == null || topMountPoint == null) return false;
            float dBot = Vector3.Distance(playerFeet, bottomMountPoint.position);
            float dTop = Vector3.Distance(playerFeet, topMountPoint.position);
            return Mathf.Min(dBot, dTop) <= 2.4f;
        }

        public void BeginOrDismount(FirstPersonController controller)
        {
            if (controller == null) return;
            if (isClimbing)
            {
                Vector3 exitTarget = progress01 >= 0.5f && topDismountPoint != null
                    ? topDismountPoint.position
                    : (bottomDismountPoint != null ? bottomDismountPoint.position : controller.FeetPosition);
                TryDismountAt(exitTarget);
                return;
            }

            if (controller.ScriptedMoveActive) return;

            float dBot = Vector3.Distance(controller.FeetPosition, bottomMountPoint.position);
            float dTop = Vector3.Distance(controller.FeetPosition, topMountPoint.position);
            progress01 = dTop < dBot ? 0.96f : 0.04f;

            activeController = controller;
            isClimbing = true;
            activeController.BeginScriptedMove();
            Vector3 p = Vector3.Lerp(bottomMountPoint.position, topMountPoint.position, progress01);
            activeController.transform.position = p;
            activeController.SetFeetPosition(p);
            Physics.SyncTransforms();
        }

        public void StepClimb(float verticalInput, bool jumpPressed, float dt)
        {
            if (!isClimbing || activeController == null) return;

            if (jumpPressed)
            {
                Vector3 exitTarget = progress01 >= 0.5f && topDismountPoint != null
                    ? topDismountPoint.position
                    : (bottomDismountPoint != null ? bottomDismountPoint.position : activeController.FeetPosition);
                TryDismountAt(exitTarget);
                return;
            }

            float span = Mathf.Max(0.5f, Vector3.Distance(bottomMountPoint.position, topMountPoint.position));
            progress01 = Mathf.Clamp01(progress01 + (verticalInput * climbSpeed * dt) / span);
            Vector3 p = Vector3.Lerp(bottomMountPoint.position, topMountPoint.position, progress01);
            activeController.transform.position = p;
            activeController.SetFeetPosition(p);
            Physics.SyncTransforms();

            if (progress01 >= 0.995f && verticalInput > 0.1f && topDismountPoint != null)
                TryDismountAt(topDismountPoint.position);
            else if (progress01 <= 0.005f && verticalInput < -0.1f && bottomDismountPoint != null)
                TryDismountAt(bottomDismountPoint.position);
        }

        public void ForceCancel()
        {
            if (!isClimbing) return;
            if (activeController != null)
            {
                activeController.EndScriptedMove(Vector3.zero);
                activeController = null;
            }
            isClimbing = false;
        }

        void TryDismountAt(Vector3 dismountFeet)
        {
            if (activeController == null || !IsClearForPlayer(dismountFeet))
                return;

            activeController.transform.position = dismountFeet;
            activeController.SetFeetPosition(dismountFeet);
            Physics.SyncTransforms();
            activeController.EndScriptedMove(Vector3.zero);
            activeController = null;
            isClimbing = false;
        }

        bool IsClearForPlayer(Vector3 feet)
        {
            Vector3 p0 = feet + Vector3.up * (capsuleRadius + 0.05f);
            Vector3 p1 = feet + Vector3.up * Mathf.Max(capsuleRadius + 0.1f, capsuleHeight - capsuleRadius - 0.05f);
            return !Physics.CheckCapsule(p0, p1, capsuleRadius * 0.9f, 1, QueryTriggerInteraction.Ignore);
        }

        void OnDisable()
        {
            ForceCancel();
        }
    }
}
