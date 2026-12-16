using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class RetrySystem : MonoBehaviour
    {
        [SerializeField] private PhotoInventory inventory;

        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<PhotoInventory>();
        }

        public void SetInventory(PhotoInventory photoInventory) => inventory = photoInventory;

        public bool TryPickUpOrRetrieve(PhotoPickup pickup, out string feedback)
        {
            feedback = string.Empty;
            if (pickup == null || inventory == null) return false;

            if (inventory.HasPhoto)
            {
                feedback = "Already carrying a photo (press Q to return it first)";
                return false;
            }

            if (pickup.State == PhotoPickupState.Placed && pickup.PlacedAnchor != null)
            {
                AnchorZone anchor = pickup.PlacedAnchor;
                anchor.ClearOccupied();
                if (anchor.PlacementEvent != null)
                {
                    anchor.PlacementEvent.Revert();
                }

                if (inventory.TryPickUp(pickup))
                {
                    feedback = $"Picked up [{pickup.PuzzleId}] to retry";
                    return true;
                }
                return false;
            }

            if (inventory.TryPickUp(pickup))
            {
                string name = pickup.PuzzleData != null ? pickup.PuzzleData.PuzzleName : pickup.PuzzleId;
                feedback = $"Picked up [{pickup.PuzzleId}] {name}";
                return true;
            }

            return false;
        }

        public bool TryReturnCarriedPhoto(out string feedback)
        {
            feedback = string.Empty;
            if (inventory == null || !inventory.HasPhoto) return false;

            string id = inventory.ActivePhoto.PuzzleId;
            if (inventory.DropActivePhotoToSpawn())
            {
                feedback = $"Returned [{id}] to its pickup spot";
                return true;
            }
            return false;
        }

        public void PlaceAsDecorativeFailure(PhotoPickup photo, Vector3 pos, Quaternion rot, AnchorZone nearAnchor)
        {
            if (photo == null) return;
            // Nudge slightly out from the wall/floor so the player can still pick it up.
            Vector3 flatScale = new Vector3(0.45f, 0.56f, 0.03f);
            Vector3 surfaceOffset = nearAnchor != null ? -nearAnchor.TargetPose.forward * 0.08f : Vector3.zero;
            photo.PlaceAt(pos + surfaceOffset, rot, flatScale, null);

            if (nearAnchor != null && nearAnchor.PlacementEvent != null)
            {
                nearAnchor.PlacementEvent.PlayFailFeedback();
            }
        }
    }
}
