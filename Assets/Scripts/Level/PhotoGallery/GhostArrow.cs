using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class GhostArrow : MonoBehaviour
    {
        [SerializeField] private Transform playerCamera;
        [SerializeField] private float forwardDistance = 1.8f;
        [SerializeField] private float verticalOffset = 0.28f;
        [SerializeField] private float rotateSmoothing = 10f;

        private Transform targetTransform;

        private void Awake()
        {
            gameObject.SetActive(false);
        }

        public void ShowTarget(Transform target)
        {
            targetTransform = target;
            bool shouldShow = targetTransform != null;
            if (gameObject.activeSelf != shouldShow) gameObject.SetActive(shouldShow);
        }

        public void Hide()
        {
            targetTransform = null;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (targetTransform == null || playerCamera == null)
            {
                Hide();
                return;
            }

            Vector3 flatFwd = Vector3.ProjectOnPlane(playerCamera.forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = playerCamera.forward;
            flatFwd.Normalize();

            Vector3 anchorPos = playerCamera.position + flatFwd * forwardDistance + Vector3.up * verticalOffset;
            transform.position = anchorPos;

            Vector3 dir = targetTransform.position - anchorPos;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion desired = Quaternion.LookRotation(dir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, desired, 1f - Mathf.Exp(-rotateSmoothing * Time.deltaTime));
            }
        }
    }
}
