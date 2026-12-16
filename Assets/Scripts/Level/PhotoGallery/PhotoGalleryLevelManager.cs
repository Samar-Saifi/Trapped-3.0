using System.Collections.Generic;
using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class PhotoGalleryLevelManager : MonoBehaviour
    {
        [Header("Player & Systems")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private PhotoInventory inventory;
        [SerializeField] private AlignmentChecker alignmentChecker;
        [SerializeField] private PlacementPreview placementPreview;
        [SerializeField] private RetrySystem retrySystem;
        [SerializeField] private HintSystem hintSystem;
        [SerializeField] private CheckpointSystem checkpointSystem;
        [SerializeField] private PhotoGalleryHUD hud;

        [Header("Level Content (Ordered P0..P4, then optional P5)")]
        [SerializeField] private List<AnchorZone> orderedAnchors = new List<AnchorZone>();
        [SerializeField] private List<PhotoPickup> pickups = new List<PhotoPickup>();
        [SerializeField] private List<CheckpointTrigger> checkpoints = new List<CheckpointTrigger>();
        [SerializeField] private SecretCollectible secretCollectible;
        [SerializeField] private ExitGoalTrigger exitGoalTrigger;
        [SerializeField] private float pickupLookDistance = 3.2f;
        [SerializeField] private LayerMask pickupRaycastMask = ~0;

        private readonly RaycastHit[] rayHits = new RaycastHit[12];
        private PhotoPickup lookedAtPickup;
        private bool levelCompleted;

        private void Awake()
        {
            if (alignmentChecker != null) alignmentChecker.SetAnchorZones(orderedAnchors);
            if (retrySystem != null && inventory != null) retrySystem.SetInventory(inventory);
            if (inventory != null && pickupRaycastMask == ~0)
            {
                int playerLayer = inventory.gameObject.layer;
                pickupRaycastMask = ~(1 << playerLayer);
            }
        }

        private void OnEnable()
        {
            if (secretCollectible != null) secretCollectible.Collected += OnSecretCollected;
        }

        private void OnDisable()
        {
            if (secretCollectible != null) secretCollectible.Collected -= OnSecretCollected;
        }

        private void Start()
        {
            if (checkpointSystem != null)
            {
                checkpointSystem.RestoreProgress(orderedAnchors, pickups, checkpoints, secretCollectible, playerTransform);
            }

            RefreshProgressAndHints();
        }

        private void Update()
        {
            if (PhotoGalleryInput.ResetSavePressedThisFrame())
            {
                ResetLevelProgress();
                return;
            }

            UpdateLookedAtPickup();
            UpdatePrompt();

            if (inventory != null && inventory.HasPhoto && PhotoGalleryInput.DropPressedThisFrame())
            {
                if (retrySystem != null && retrySystem.TryReturnCarriedPhoto(out string msg) && hud != null)
                {
                    hud.ShowStatus(msg);
                }
                return;
            }

            if (inventory != null && inventory.HasPhoto && alignmentChecker != null && alignmentChecker.HasCandidate)
            {
                if (PhotoGalleryInput.PlacePressedThisFrame())
                {
                    HandlePlaceAttempt();
                }
                return;
            }

            if (lookedAtPickup != null && PhotoGalleryInput.InteractPressedThisFrame())
            {
                if (retrySystem != null && retrySystem.TryPickUpOrRetrieve(lookedAtPickup, out string msg))
                {
                    if (hud != null) hud.ShowStatus(msg);
                    RefreshProgressAndHints();
                }
            }
        }

        private void HandlePlaceAttempt()
        {
            AnchorZone targetAnchor = alignmentChecker.CurrentAnchor;
            PhotoPickup heldPhoto = inventory.DetachActivePhoto();
            if (heldPhoto == null || targetAnchor == null) return;

            if (alignmentChecker.Aligned && !alignmentChecker.IsWrongAnchor)
            {
                Vector3 placedScale = heldPhoto.PuzzleData != null ? heldPhoto.PuzzleData.PreviewLocalScale * 0.42f : new Vector3(0.7f, 0.9f, 0.04f);
                heldPhoto.PlaceAt(targetAnchor.TargetPose.position, targetAnchor.TargetPose.rotation, placedScale, targetAnchor);
                targetAnchor.SetOccupied(heldPhoto);

                if (targetAnchor.PlacementEvent != null)
                {
                    targetAnchor.PlacementEvent.ExecuteSuccess(playSound: true);
                }

                if (checkpointSystem != null)
                {
                    string cpId = $"CP_{heldPhoto.PuzzleId}";
                    Transform cpTransform = FindCheckpointTransform(cpId);
                    checkpointSystem.SavePuzzleSolved(heldPhoto.PuzzleId, cpId, cpTransform);
                }

                if (hud != null)
                {
                    string pName = heldPhoto.PuzzleData != null ? heldPhoto.PuzzleData.PuzzleName : heldPhoto.PuzzleId;
                    hud.ShowStatus($"Placed [{heldPhoto.PuzzleId}] {pName}! Checkpoint saved.");
                }

                RefreshProgressAndHints();
                return;
            }

            // Misaligned or wrong anchor: leave print retrievable and track failed attempt.
            if (retrySystem != null)
            {
                retrySystem.PlaceAsDecorativeFailure(heldPhoto, alignmentChecker.PreviewPosition, alignmentChecker.PreviewRotation, targetAnchor);
            }

            if (hintSystem != null)
            {
                hintSystem.RegisterFailedPlacement();
            }

            if (hud != null)
            {
                string reason = alignmentChecker.IsWrongAnchor
                    ? "Wrong anchor! Press E to pick photo back up."
                    : "Not aligned yet! Press E to pick up and realign.";
                hud.ShowStatus(reason);
            }
        }

        private void UpdateLookedAtPickup()
        {
            lookedAtPickup = null;
            if (inventory == null || inventory.PlayerCamera == null || inventory.HasPhoto) return;

            Camera cam = inventory.PlayerCamera;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            int hitCount = Physics.SphereCastNonAlloc(ray, 0.16f, rayHits, pickupLookDistance, pickupRaycastMask, QueryTriggerInteraction.Collide);

            float wallDist = pickupLookDistance;
            for (int i = 0; i < hitCount; i++)
            {
                if (!rayHits[i].collider.isTrigger && rayHits[i].distance < wallDist)
                {
                    wallDist = rayHits[i].distance;
                }
            }

            float bestDist = wallDist + 0.1f;
            for (int i = 0; i < hitCount; i++)
            {
                if (rayHits[i].distance > bestDist) continue;
                PhotoPickup candidate = rayHits[i].collider.GetComponentInParent<PhotoPickup>();
                if (candidate != null)
                {
                    bestDist = rayHits[i].distance;
                    lookedAtPickup = candidate;
                }
            }
        }

        private void UpdatePrompt()
        {
            if (hud == null) return;

            if (inventory != null && inventory.HasPhoto)
            {
                if (alignmentChecker != null && alignmentChecker.HasCandidate)
                {
                    hud.SetPrompt(alignmentChecker.Aligned
                        ? "[E / Click] Place Photo"
                        : "[Q] Return Photo");
                }
                else
                {
                    hud.SetPrompt("[Q] Return Photo");
                }
                return;
            }

            if (lookedAtPickup != null)
            {
                string id = lookedAtPickup.PuzzleId;
                hud.SetPrompt(lookedAtPickup.State == PhotoPickupState.Placed
                    ? $"[E] Retrieve [{id}] (Retry)"
                    : $"[E] Pick Up [{id}]");
                return;
            }

            hud.SetPrompt(string.Empty);
        }

        private void RefreshProgressAndHints()
        {
            int totalMain = 0;
            int solvedMain = 0;
            AnchorZone nextUnsolvedMain = null;

            for (int i = 0; i < orderedAnchors.Count; i++)
            {
                AnchorZone anchor = orderedAnchors[i];
                if (anchor == null || anchor.PuzzleData == null || anchor.PuzzleData.IsOptional) continue;

                totalMain++;
                if (anchor.IsOccupied)
                {
                    solvedMain++;
                }
                else if (nextUnsolvedMain == null)
                {
                    nextUnsolvedMain = anchor;
                }
            }

            if (hintSystem != null)
            {
                hintSystem.SetActivePuzzle(nextUnsolvedMain);
            }

            if (hud != null)
            {
                bool secretFound = checkpointSystem != null && checkpointSystem.SecretCollected;
                hud.SetProgressText(solvedMain, totalMain, secretFound);
            }
        }

        private void OnSecretCollected()
        {
            if (checkpointSystem != null) checkpointSystem.SaveSecretCollected();
            if (hud != null) hud.ShowStatus("Optional Secret [P5] Mirror Collectible Found!", 3.5f);
            RefreshProgressAndHints();
        }

        public void NotifyReachedExit()
        {
            if (levelCompleted) return;
            levelCompleted = true;

            bool secretFound = checkpointSystem != null && checkpointSystem.SecretCollected;
            string msg = secretFound
                ? "Exit Tower Reached! All puzzles + P5 Secret complete! (F9 to replay)"
                : "Exit Tower Reached! Photo Gallery MVP complete! (F9 to replay)";

            if (hud != null) hud.ShowStatus(msg, 8f);
        }

        public void ResetLevelProgress()
        {
            if (inventory != null && inventory.HasPhoto)
            {
                inventory.DropActivePhotoToSpawn();
            }

            for (int i = 0; i < orderedAnchors.Count; i++)
            {
                AnchorZone anchor = orderedAnchors[i];
                if (anchor == null) continue;
                anchor.ClearOccupied();
                if (anchor.PlacementEvent != null) anchor.PlacementEvent.Revert();
            }

            for (int i = 0; i < pickups.Count; i++)
            {
                if (pickups[i] != null) pickups[i].ReturnToSpawn();
            }

            if (secretCollectible != null) secretCollectible.ResetCollectible();
            if (exitGoalTrigger != null) exitGoalTrigger.ResetTrigger();
            levelCompleted = false;

            if (checkpointSystem != null)
            {
                checkpointSystem.ClearSavedProgress();
                checkpointSystem.RespawnPlayerAtLastCheckpoint(playerTransform);
            }

            RefreshProgressAndHints();
            if (hud != null) hud.ShowStatus("Progress reset to Start Room");
        }

        private Transform FindCheckpointTransform(string checkpointId)
        {
            for (int i = 0; i < checkpoints.Count; i++)
            {
                if (checkpoints[i] != null && checkpoints[i].CheckpointId == checkpointId)
                {
                    return checkpoints[i].RespawnPoint;
                }
            }
            return null;
        }
    }
}
