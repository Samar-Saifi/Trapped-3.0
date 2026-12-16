using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trapped.PhotoGallery
{
    public class CheckpointSystem : MonoBehaviour
    {
        private const string SolvedKey = "Trapped_PG_SolvedIds_v1";
        private const string CheckpointKey = "Trapped_PG_LastCheckpoint_v1";
        private const string SecretKey = "Trapped_PG_SecretCollected_v1";

        [SerializeField] private Transform defaultSpawnPoint;

        private readonly HashSet<string> solvedPuzzleIds = new HashSet<string>(StringComparer.Ordinal);
        private Transform currentRespawnPoint;
        private string lastCheckpointId = string.Empty;
        private bool secretCollected;

        public string LastCheckpointId => lastCheckpointId;
        public bool SecretCollected => secretCollected;
        public Transform CurrentRespawnPoint => currentRespawnPoint != null ? currentRespawnPoint : defaultSpawnPoint;

        public void ReachCheckpoint(string checkpointId, Transform respawnPoint)
        {
            if (string.IsNullOrEmpty(checkpointId)) return;
            lastCheckpointId = checkpointId;
            if (respawnPoint != null) currentRespawnPoint = respawnPoint;
            PlayerPrefs.SetString(CheckpointKey, lastCheckpointId);
            PlayerPrefs.Save();
        }

        public void SavePuzzleSolved(string puzzleId, string checkpointId, Transform respawnPoint)
        {
            if (!string.IsNullOrEmpty(puzzleId))
            {
                solvedPuzzleIds.Add(puzzleId);
                PlayerPrefs.SetString(SolvedKey, string.Join(",", solvedPuzzleIds));
            }

            if (!string.IsNullOrEmpty(checkpointId))
            {
                lastCheckpointId = checkpointId;
                PlayerPrefs.SetString(CheckpointKey, lastCheckpointId);
            }

            if (respawnPoint != null)
            {
                currentRespawnPoint = respawnPoint;
            }

            PlayerPrefs.Save();
        }

        public void SaveSecretCollected()
        {
            secretCollected = true;
            PlayerPrefs.SetInt(SecretKey, 1);
            PlayerPrefs.Save();
        }

        public bool IsPuzzleSolved(string puzzleId) => !string.IsNullOrEmpty(puzzleId) && solvedPuzzleIds.Contains(puzzleId);

        public void RestoreProgress(
            IReadOnlyList<AnchorZone> anchors,
            IReadOnlyList<PhotoPickup> pickups,
            IReadOnlyList<CheckpointTrigger> checkpoints,
            SecretCollectible secret,
            Transform playerTransform)
        {
            solvedPuzzleIds.Clear();
            string saved = PlayerPrefs.GetString(SolvedKey, string.Empty);
            if (!string.IsNullOrEmpty(saved))
            {
                string[] parts = saved.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++) solvedPuzzleIds.Add(parts[i]);
            }

            lastCheckpointId = PlayerPrefs.GetString(CheckpointKey, string.Empty);
            secretCollected = PlayerPrefs.GetInt(SecretKey, 0) == 1;

            for (int i = 0; i < anchors.Count; i++)
            {
                AnchorZone anchor = anchors[i];
                if (anchor == null || !solvedPuzzleIds.Contains(anchor.PuzzleId)) continue;

                PhotoPickup matchingPickup = FindPickupById(pickups, anchor.PuzzleId);
                if (matchingPickup != null)
                {
                    matchingPickup.PlaceAt(anchor.TargetPose.position, anchor.TargetPose.rotation, anchor.PuzzleData.PreviewLocalScale * 0.4f, anchor);
                    anchor.SetOccupied(matchingPickup);
                }

                if (anchor.PlacementEvent != null)
                {
                    anchor.PlacementEvent.ExecuteSuccess(playSound: false);
                }
            }

            if (secret != null && secretCollected)
            {
                secret.MarkAlreadyCollected();
            }

            if (!string.IsNullOrEmpty(lastCheckpointId) && checkpoints != null)
            {
                for (int i = 0; i < checkpoints.Count; i++)
                {
                    if (checkpoints[i] != null && checkpoints[i].CheckpointId == lastCheckpointId)
                    {
                        currentRespawnPoint = checkpoints[i].RespawnPoint;
                        break;
                    }
                }
            }

            if (currentRespawnPoint != null && playerTransform != null && (solvedPuzzleIds.Count > 0 || !string.IsNullOrEmpty(lastCheckpointId)))
            {
                TeleportPlayer(playerTransform, currentRespawnPoint.position, currentRespawnPoint.rotation);
            }
        }

        public void RespawnPlayerAtLastCheckpoint(Transform playerTransform)
        {
            Transform target = CurrentRespawnPoint;
            if (target == null || playerTransform == null) return;
            TeleportPlayer(playerTransform, target.position, target.rotation);
        }

        public void ClearSavedProgress()
        {
            solvedPuzzleIds.Clear();
            lastCheckpointId = string.Empty;
            secretCollected = false;
            currentRespawnPoint = defaultSpawnPoint;
            PlayerPrefs.DeleteKey(SolvedKey);
            PlayerPrefs.DeleteKey(CheckpointKey);
            PlayerPrefs.DeleteKey(SecretKey);
            PlayerPrefs.Save();
        }

        private static PhotoPickup FindPickupById(IReadOnlyList<PhotoPickup> pickups, string puzzleId)
        {
            if (pickups == null) return null;
            for (int i = 0; i < pickups.Count; i++)
            {
                if (pickups[i] != null && pickups[i].PuzzleId == puzzleId) return pickups[i];
            }
            return null;
        }

        public static void TeleportPlayer(Transform playerTransform, Vector3 position, Quaternion rotation)
        {
            FirstPersonController fpc = playerTransform.GetComponent<FirstPersonController>();
            if (fpc != null)
            {
                fpc.BeginScriptedMove();
                playerTransform.SetPositionAndRotation(position, rotation);
                fpc.SetFeetPosition(position);
                fpc.EndScriptedMove(Vector3.zero);
                return;
            }

            playerTransform.SetPositionAndRotation(position, rotation);
        }
    }
}
