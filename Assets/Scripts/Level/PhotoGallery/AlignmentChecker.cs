using System.Collections.Generic;
using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class AlignmentChecker : MonoBehaviour
    {
        [SerializeField] private PhotoInventory inventory;
        [SerializeField] private List<AnchorZone> anchorZones = new List<AnchorZone>();

        public bool HasCandidate { get; private set; }
        public bool Aligned { get; private set; }
        public bool IsWrongAnchor { get; private set; }
        public float AlignmentScore { get; private set; }
        public AnchorZone CurrentAnchor { get; private set; }
        public Vector3 PreviewPosition { get; private set; }
        public Quaternion PreviewRotation { get; private set; }
        public Vector3 PreviewScale { get; private set; }

        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<PhotoInventory>();
        }

        public void SetAnchorZones(IEnumerable<AnchorZone> zones)
        {
            anchorZones.Clear();
            if (zones != null) anchorZones.AddRange(zones);
        }

        private void Update()
        {
            Evaluate();
        }

        public void Evaluate()
        {
            if (inventory == null || !inventory.HasPhoto || inventory.PlayerCamera == null)
            {
                ResetState();
                return;
            }

            PhotoPuzzleData photoData = inventory.ActivePhoto.PuzzleData;
            if (photoData == null)
            {
                ResetState();
                return;
            }

            Camera cam = inventory.PlayerCamera;
            AnchorZone bestAnchor = FindCheapCandidate(cam, photoData);
            if (bestAnchor == null)
            {
                ResetState();
                return;
            }

            HasCandidate = true;
            CurrentAnchor = bestAnchor;

            bestAnchor.ComputeLivePreviewPose(cam, photoData.PreviewLocalScale, out Vector3 previewPos, out Quaternion previewRot, out float scaleRatio);
            PreviewPosition = previewPos;
            PreviewRotation = previewRot;
            PreviewScale = photoData.PreviewLocalScale * scaleRatio;

            bool idMatches = string.Equals(bestAnchor.PuzzleId, photoData.PuzzleId, System.StringComparison.Ordinal);
            bool surfaceMatches = bestAnchor.SurfaceType == photoData.SurfaceType;

            if (!idMatches || !surfaceMatches)
            {
                IsWrongAnchor = true;
                Aligned = false;
                AlignmentScore = 0.2f;
                return;
            }

            IsWrongAnchor = false;
            Transform target = bestAnchor.TargetPose;

            float posDelta = Vector3.Distance(previewPos, target.position);
            float rotDelta = Quaternion.Angle(previewRot, target.rotation);
            float scaleDelta = Mathf.Abs(scaleRatio - 1f);

            float posScore = 1f - Mathf.Clamp01(posDelta / Mathf.Max(0.01f, photoData.PositionTolerance * 2f));
            float rotScore = 1f - Mathf.Clamp01(rotDelta / Mathf.Max(1f, photoData.RotationTolerance * 2f));
            float scaleScore = 1f - Mathf.Clamp01(scaleDelta / Mathf.Max(0.01f, photoData.ScaleTolerance * 2f));

            AlignmentScore = Mathf.Clamp01((posScore * 0.45f) + (rotScore * 0.35f) + (scaleScore * 0.20f));

            bool posOk = posDelta <= photoData.PositionTolerance;
            bool rotOk = rotDelta <= photoData.RotationTolerance;
            bool scaleOk = scaleDelta <= photoData.ScaleTolerance;

            Aligned = posOk && rotOk && scaleOk && AlignmentScore >= photoData.RequiredAlignmentScore;
            if (Aligned) AlignmentScore = 1f;
        }

        private AnchorZone FindCheapCandidate(Camera cam, PhotoPuzzleData activeData)
        {
            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;

            AnchorZone closest = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < anchorZones.Count; i++)
            {
                AnchorZone zone = anchorZones[i];
                if (zone == null || zone.IsOccupied) continue;

                float maxDist = zone.PuzzleData != null ? Mathf.Max(zone.PuzzleData.MaxDistance, activeData.MaxDistance) : activeData.MaxDistance;
                Vector3 toTarget = zone.TargetPose.position - camPos;
                float distSq = toTarget.sqrMagnitude;
                if (distSq > maxDist * maxDist) continue;

                float maxAngle = zone.PuzzleData != null ? Mathf.Max(zone.PuzzleData.MaxAimAngle, activeData.MaxAimAngle) : activeData.MaxAimAngle;
                if (distSq > 0.0001f && Vector3.Angle(camFwd, toTarget) > maxAngle) continue;

                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    closest = zone;
                }
            }

            return closest;
        }

        private void ResetState()
        {
            HasCandidate = false;
            Aligned = false;
            IsWrongAnchor = false;
            AlignmentScore = 0f;
            CurrentAnchor = null;
        }

        private void OnDrawGizmosSelected()
        {
            if (!HasCandidate || CurrentAnchor == null) return;
            Gizmos.color = Aligned ? Color.green : (IsWrongAnchor ? Color.red : Color.yellow);
            Gizmos.matrix = Matrix4x4.TRS(PreviewPosition, PreviewRotation, PreviewScale);
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
