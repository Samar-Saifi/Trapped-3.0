using UnityEngine;

namespace Trapped.PhotoGallery
{
    [RequireComponent(typeof(Collider))]
    public class AnchorZone : MonoBehaviour
    {
        [SerializeField] private PhotoPuzzleData puzzleData;
        [SerializeField] private PhotoSurfaceType surfaceTypeOverride;
        [SerializeField] private bool useOverrideSurfaceType;
        [SerializeField] private Transform targetPose;
        [SerializeField] private PlacementEvent placementEvent;
        [SerializeField] private HintGlow hintGlow;
        [SerializeField, Min(0.5f)] private float idealViewDistance = 2.6f;

        private Collider triggerCollider;

        public PhotoPuzzleData PuzzleData => puzzleData;
        public string PuzzleId => puzzleData != null ? puzzleData.PuzzleId : string.Empty;
        public PhotoSurfaceType SurfaceType => useOverrideSurfaceType
            ? surfaceTypeOverride
            : (puzzleData != null ? puzzleData.SurfaceType : surfaceTypeOverride);
        public Transform TargetPose => targetPose != null ? targetPose : transform;
        public PlacementEvent PlacementEvent => placementEvent;
        public HintGlow HintGlow => hintGlow;
        public float IdealViewDistance => idealViewDistance;
        public bool IsOccupied { get; private set; }
        public PhotoPickup PlacedPhoto { get; private set; }

        private void Awake()
        {
            triggerCollider = GetComponent<Collider>();
            if (triggerCollider != null) triggerCollider.isTrigger = true;
            if (targetPose == null) targetPose = transform;
            if (hintGlow == null) hintGlow = GetComponentInChildren<HintGlow>(true);
        }

        public void SetOccupied(PhotoPickup photo)
        {
            PlacedPhoto = photo;
            IsOccupied = photo != null;
            if (IsOccupied && hintGlow != null)
            {
                hintGlow.SetGlowActive(false);
            }
        }

        public void ClearOccupied()
        {
            PlacedPhoto = null;
            IsOccupied = false;
        }

        public void ComputeLivePreviewPose(Camera cam, Vector3 baseScale, out Vector3 previewPos, out Quaternion previewRot, out float scaleRatio)
        {
            Transform target = TargetPose;
            Vector3 planeNormal = -target.forward;
            Plane anchorPlane = new Plane(planeNormal, target.position);
            Ray aimRay = new Ray(cam.transform.position, cam.transform.forward);

            if (anchorPlane.Raycast(aimRay, out float hitDist) && hitDist > 0.1f && hitDist < 20f)
            {
                previewPos = aimRay.GetPoint(hitDist);
            }
            else
            {
                float fallbackDist = Vector3.Distance(cam.transform.position, target.position);
                previewPos = cam.transform.position + cam.transform.forward * fallbackDist;
            }

            Vector3 offset = previewPos - target.position;
            float maxOffset = puzzleData != null ? puzzleData.MaxDistance * 0.65f : 3.2f;
            if (offset.sqrMagnitude > maxOffset * maxOffset)
            {
                previewPos = target.position + offset.normalized * maxOffset;
            }

            // Align rotation with the viewer so facing the clue straight-on brings the score up.
            Vector3 toTargetFromCam = (target.position - cam.transform.position);
            if (toTargetFromCam.sqrMagnitude < 1e-4f) toTargetFromCam = cam.transform.forward;

            if (SurfaceType == PhotoSurfaceType.Floor)
            {
                Vector3 camFlatFwd = Vector3.ProjectOnPlane(cam.transform.forward, target.forward);
                if (camFlatFwd.sqrMagnitude < 1e-4f) camFlatFwd = target.up;
                previewRot = Quaternion.LookRotation(target.forward, camFlatFwd.normalized);
            }
            else
            {
                Vector3 flatCamDir = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                Vector3 flatTargetDir = Vector3.ProjectOnPlane(target.forward, Vector3.up);
                float yawDelta = (flatCamDir.sqrMagnitude > 1e-4f && flatTargetDir.sqrMagnitude > 1e-4f)
                    ? Vector3.SignedAngle(flatTargetDir, flatCamDir, Vector3.up)
                    : 0f;
                previewRot = target.rotation * Quaternion.Euler(0f, yawDelta * 0.5f, 0f);
            }

            float currentDist = Vector3.Distance(cam.transform.position, previewPos);
            scaleRatio = Mathf.Clamp(currentDist / Mathf.Max(0.5f, idealViewDistance), 0.5f, 1.6f);
        }

        private void OnDrawGizmosSelected()
        {
            Transform target = targetPose != null ? targetPose : transform;
            Gizmos.color = IsOccupied ? Color.green : Color.cyan;
            Vector3 scale = puzzleData != null ? puzzleData.PreviewLocalScale : new Vector3(1.6f, 2.0f, 0.06f);
            Gizmos.matrix = Matrix4x4.TRS(target.position, target.rotation, scale);
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
            Gizmos.matrix = Matrix4x4.identity;

            if (puzzleData != null)
            {
                Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.35f);
                Gizmos.DrawWireSphere(target.position, puzzleData.MaxDistance);
            }
        }
    }
}
