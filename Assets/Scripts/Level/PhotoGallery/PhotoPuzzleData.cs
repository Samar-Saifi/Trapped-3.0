using UnityEngine;

namespace Trapped.PhotoGallery
{
    public enum PhotoSurfaceType
    {
        Wall,
        Floor,
        Gap
    }

    public enum PhotoGeometryKind
    {
        Door,
        Corridor,
        Stairs,
        Bridge,
        Ladder,
        SecretMirror
    }

    [CreateAssetMenu(
        fileName = "PhotoPuzzleData",
        menuName = "Trapped/Photo Gallery/Photo Puzzle Data",
        order = 1)]
    public class PhotoPuzzleData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string puzzleId = "P0";
        [SerializeField] private string puzzleName = "Simple Door";
        [SerializeField] private bool isOptional;

        [Header("Puzzle Metadata")]
        [SerializeField] private PhotoSurfaceType surfaceType = PhotoSurfaceType.Wall;
        [SerializeField] private PhotoGeometryKind geometryKind = PhotoGeometryKind.Door;
        [SerializeField] private Vector3 anchorReferencePosition;
        [SerializeField] private string foundAtDescription;
        [SerializeField] private string placeAtDescription;
        [SerializeField] private string alignmentClue;
        [SerializeField] private Color photoTintColor = new Color(0.92f, 0.88f, 0.78f, 1f);
        [SerializeField] private Vector3 previewLocalScale = new Vector3(1.6f, 2.0f, 0.06f);

        [Header("Cheap Check Thresholds")]
        [SerializeField, Min(1f)] private float maxDistance = 5.0f;
        [SerializeField, Range(5f, 80f)] private float maxAimAngle = 35f;

        [Header("Detailed Alignment Tolerances")]
        [SerializeField, Range(0.1f, 1.0f)] private float positionTolerance = 0.42f;
        [SerializeField, Range(5f, 30f)] private float rotationTolerance = 13f;
        [SerializeField, Range(0.05f, 0.5f)] private float scaleTolerance = 0.18f;
        [SerializeField, Range(0.5f, 0.98f)] private float requiredAlignmentScore = 0.75f;

        [Header("Hints")]
        [SerializeField, Range(15f, 150f)] private float glowDelaySeconds = 75f;
        [SerializeField, Min(1)] private int failedAttemptsForArrow = 3;

        public string PuzzleId => puzzleId;
        public string PuzzleName => puzzleName;
        public bool IsOptional => isOptional;
        public PhotoSurfaceType SurfaceType => surfaceType;
        public PhotoGeometryKind GeometryKind => geometryKind;
        public Vector3 AnchorReferencePosition => anchorReferencePosition;
        public string FoundAtDescription => foundAtDescription;
        public string PlaceAtDescription => placeAtDescription;
        public string AlignmentClue => alignmentClue;
        public Color PhotoTintColor => photoTintColor;
        public Vector3 PreviewLocalScale => previewLocalScale;

        public float MaxDistance => maxDistance;
        public float MaxAimAngle => maxAimAngle;
        public float PositionTolerance => positionTolerance;
        public float RotationTolerance => rotationTolerance;
        public float ScaleTolerance => scaleTolerance;
        public float RequiredAlignmentScore => requiredAlignmentScore;
        public float GlowDelaySeconds => glowDelaySeconds;
        public int FailedAttemptsForArrow => failedAttemptsForArrow;
    }
}
