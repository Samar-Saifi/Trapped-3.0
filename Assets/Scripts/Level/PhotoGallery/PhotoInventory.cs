using System;
using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class PhotoInventory : MonoBehaviour
    {
        [SerializeField] private Transform carryAnchor;
        [SerializeField] private Camera playerCamera;

        public PhotoPickup ActivePhoto { get; private set; }
        public bool HasPhoto => ActivePhoto != null;
        public Camera PlayerCamera => playerCamera;

        public event Action<PhotoPickup> ActivePhotoChanged;
        public event Action<string> StatusMessageRaised;

        private void Awake()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            EnsureCarryAnchor();
        }

        public bool TryPickUp(PhotoPickup pickup)
        {
            if (pickup == null) return false;
            if (HasPhoto)
            {
                StatusMessageRaised?.Invoke("Hands full (Q to return current photo)");
                return false;
            }

            EnsureCarryAnchor();
            ActivePhoto = pickup;
            pickup.OnPickedUp(carryAnchor);
            ActivePhotoChanged?.Invoke(ActivePhoto);
            return true;
        }

        public PhotoPickup DetachActivePhoto()
        {
            PhotoPickup released = ActivePhoto;
            ActivePhoto = null;
            ActivePhotoChanged?.Invoke(null);
            return released;
        }

        public bool DropActivePhotoToSpawn()
        {
            if (!HasPhoto) return false;

            PhotoPickup released = ActivePhoto;
            ActivePhoto = null;
            released.ReturnToSpawn();
            ActivePhotoChanged?.Invoke(null);
            return true;
        }

        private void EnsureCarryAnchor()
        {
            if (carryAnchor != null || playerCamera == null) return;
            var anchorGo = new GameObject("PhotoCarryAnchor");
            carryAnchor = anchorGo.transform;
            carryAnchor.SetParent(playerCamera.transform, false);
            carryAnchor.localPosition = new Vector3(0.32f, -0.22f, 0.55f);
            carryAnchor.localRotation = Quaternion.Euler(4f, -12f, 0f);
        }
    }
}
