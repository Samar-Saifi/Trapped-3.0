using UnityEngine;

namespace Trapped.PhotoGallery
{
    public enum PhotoPickupState
    {
        WorldAvailable,
        Carried,
        Placed
    }

    [RequireComponent(typeof(Collider))]
    public class PhotoPickup : MonoBehaviour
    {
        [SerializeField] private PhotoPuzzleData puzzleData;
        [SerializeField] private Collider interactionCollider;
        [SerializeField] private Renderer photoRenderer;
        [SerializeField] private Vector3 carriedLocalPosition = Vector3.zero;
        [SerializeField] private Vector3 carriedLocalEuler = Vector3.zero;
        [SerializeField] private Vector3 carriedLocalScale = new Vector3(0.28f, 0.36f, 0.025f);

        private Transform spawnParent;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private Vector3 spawnScale;
        private MaterialPropertyBlock propBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public PhotoPuzzleData PuzzleData => puzzleData;
        public string PuzzleId => puzzleData != null ? puzzleData.PuzzleId : string.Empty;
        public PhotoPickupState State { get; private set; } = PhotoPickupState.WorldAvailable;
        public AnchorZone PlacedAnchor { get; private set; }

        private void Awake()
        {
            if (interactionCollider == null) interactionCollider = GetComponent<Collider>();
            if (interactionCollider != null) interactionCollider.isTrigger = true;
            if (photoRenderer == null) photoRenderer = GetComponentInChildren<Renderer>();

            spawnParent = transform.parent;
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            spawnScale = transform.localScale;

            ApplyPhotoTint();
        }

        public void OnPickedUp(Transform carryAnchor)
        {
            State = PhotoPickupState.Carried;
            PlacedAnchor = null;

            if (interactionCollider != null) interactionCollider.enabled = false;

            transform.SetParent(carryAnchor, false);
            transform.localPosition = carriedLocalPosition;
            transform.localRotation = Quaternion.Euler(carriedLocalEuler);
            transform.localScale = carriedLocalScale;
        }

        public void ReturnToSpawn()
        {
            State = PhotoPickupState.WorldAvailable;
            PlacedAnchor = null;

            transform.SetParent(spawnParent, false);
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            transform.localScale = spawnScale;

            if (interactionCollider != null) interactionCollider.enabled = true;
        }

        public void PlaceAt(Vector3 worldPos, Quaternion worldRot, Vector3 worldScale, AnchorZone anchorOrNull)
        {
            State = anchorOrNull != null ? PhotoPickupState.Placed : PhotoPickupState.WorldAvailable;
            PlacedAnchor = anchorOrNull;

            transform.SetParent(spawnParent, true);
            transform.SetPositionAndRotation(worldPos, worldRot);
            transform.localScale = worldScale;

            // Keep trigger enabled so placed or misplaced photos can be picked up again.
            if (interactionCollider != null) interactionCollider.enabled = true;
        }

        private void ApplyPhotoTint()
        {
            if (photoRenderer == null || puzzleData == null) return;
            propBlock ??= new MaterialPropertyBlock();
            photoRenderer.GetPropertyBlock(propBlock);
            propBlock.SetColor(BaseColorId, puzzleData.PhotoTintColor);
            propBlock.SetColor(ColorId, puzzleData.PhotoTintColor);
            photoRenderer.SetPropertyBlock(propBlock);
        }
    }
}
