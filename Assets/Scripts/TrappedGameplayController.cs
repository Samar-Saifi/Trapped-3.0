using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Trapped.Gameplay
{
    public class TrappedGameplayController : MonoBehaviour
    {
        [Header("Core Components")]
        public PlayerBinder playerBinder;
        public PhotoInventory inventory;
        public ViewfinderController viewfinder;
        public DynamicPlacementSystem dynamicPlacement;
        public HintController hintController;
        public PauseControlsOverlay pauseOverlay;
        public AudioSource sfxSource;

        [Header("Level Content")]
        public PhotoPrintData[] allPrints;
        public PhotoAnchorStation[] anchorStations;
        public PhotoPickup[] pickups;
        public LadderInteractable ladderInteractable;
        public SecretCollectible secretCollectible;

        [Header("Minimal HUD Feedback")]
        public GameObject miniCardContainer;
        public RawImage miniCardImage;
        public TMP_Text interactPromptText;

        [Header("Exit State")]
        public GameObject exitUnlockedIndicator;
        public GameObject exitLockedBarrier;
        public Renderer exitBeaconRenderer;

        [Header("Completion Event")]
        public UnityEvent onGameplayCompleted;
        public event Action OnGameplayCompleted;

        readonly List<string> solveOrder = new List<string>();
        readonly HashSet<string> dynamicallySolvedStages = new HashSet<string>();
        LadderInteractable activeLadder;
        DynamicPlacementQuery lastDynamicQuery;
        List<DynamicPlacementSnapshot> savedCheckpointSnapshots = new List<DynamicPlacementSnapshot>();

        Transform currentSafeTransform;
        Vector3 localSafeOffset;
        Quaternion localSafeRotation;
        bool hasSafeLocalOffset;

        bool isPaused;
        bool hasCompleted;
        float inputDebounceUntil;
        string transientWhisper = "";
        float transientWhisperUntil;

        AudioClip pickupClip;
        AudioClip placeClip;
        AudioClip failClip;
        AudioClip completeClip;

        public bool IsPaused => isPaused;
        public bool HasCompleted => hasCompleted;

        void Awake()
        {
            BuildAudioClips();
            if (dynamicPlacement == null)
            {
                dynamicPlacement = GetComponent<DynamicPlacementSystem>();
                if (dynamicPlacement == null)
                    dynamicPlacement = gameObject.AddComponent<DynamicPlacementSystem>();
            }
            dynamicPlacement.Initialize(anchorStations, exitLockedBarrier);
        }

        void Start()
        {
            if (playerBinder != null)
            {
                playerBinder.ResolveOrSpawnPlayer();
                playerBinder.SetControlsActive(true);
                if (playerBinder.spawnPoint != null)
                    SetSafeCheckpointTransform(playerBinder.spawnPoint);
            }

            ResetWorldUnsolved();
            isPaused = false;
            hasCompleted = false;
            Time.timeScale = 1f;
            if (pauseOverlay != null) pauseOverlay.SetPaused(false);
        }

        string lastPromptDisplayed = null;
        MaterialPropertyBlock beaconMpb;
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        void OnDestroy()
        {
            Time.timeScale = 1f;
            OnGameplayCompleted = null;
            if (pickupClip != null) Destroy(pickupClip);
            if (placeClip != null) Destroy(placeClip);
            if (failClip != null) Destroy(failClip);
            if (completeClip != null) Destroy(completeClip);
        }

        void Update()
        {
            if (GameplayInput.PausePressed)
            {
                TogglePause();
                return;
            }

            if (isPaused || Time.unscaledTime < inputDebounceUntil)
            {
                if (viewfinder != null) viewfinder.StepVisuals(Time.unscaledDeltaTime, isPaused, GetActiveWhisper());
                return;
            }

            float dt = Time.deltaTime;
            PhotoAnchorStation nextRequired = GetNextRequiredUnsolvedStation();
            if (hintController != null)
                hintController.Tick(dt, nextRequired, inventory);

            // Active ladder climb consumes W/S/Space/E cleanly
            if (activeLadder != null && activeLadder.IsClimbing)
            {
                if (GameplayInput.InteractPressed)
                    activeLadder.BeginOrDismount(playerBinder.Controller);
                else
                    activeLadder.StepClimb(GameplayInput.VerticalAxis(), GameplayInput.JumpPressed, dt);

                if (!activeLadder.IsClimbing) activeLadder = null;
                if (viewfinder != null) viewfinder.StepVisuals(dt, false, GetActiveWhisper());
                UpdateMinimalHUD();
                return;
            }
            if (ladderInteractable != null && ladderInteractable.IsClimbing)
            {
                if (GameplayInput.InteractPressed)
                    ladderInteractable.BeginOrDismount(playerBinder.Controller);
                else
                    ladderInteractable.StepClimb(GameplayInput.VerticalAxis(), GameplayInput.JumpPressed, dt);

                if (viewfinder != null) viewfinder.StepVisuals(dt, false, GetActiveWhisper());
                UpdateMinimalHUD();
                return;
            }

            if (GameplayInput.HintPressed && hintController != null)
            {
                string hint = hintController.RequestHint(nextRequired, inventory);
                ShowWhisper(hint, 4.0f);
            }

            if (GameplayInput.UndoPressed)
                TryUndoLastSolve();

            if (GameplayInput.SwitchPhotoPressed && inventory != null)
            {
                if (inventory.CycleNextUnsolved(IsPrintUsed))
                {
                    if (viewfinder != null && viewfinder.IsFraming)
                        viewfinder.ConfigurePhoto(inventory.ActivePrint, false);
                    if (pickupClip != null && sfxSource != null) sfxSource.PlayOneShot(pickupClip, 0.25f);
                }
            }

            if (GameplayInput.InteractPressed)
            {
                if (!TryInteractWithLadder())
                    TryCollectNearbyPickup();
            }

            if (GameplayInput.ToggleViewfinderPressed && viewfinder != null && inventory != null)
            {
                if (!viewfinder.IsFraming && inventory.ActivePrint != null)
                    viewfinder.SetFraming(true, inventory.ActivePrint, anchorStations);
                else
                {
                    viewfinder.SetFraming(false, null, anchorStations);
                    if (dynamicPlacement != null) dynamicPlacement.HidePreview();
                }
            }

            if (viewfinder != null)
            {
                if (viewfinder.IsFraming && playerBinder != null && playerBinder.PlayerCamera != null && inventory != null && inventory.ActivePrint != null)
                {
                    if (GameplayInput.ResetRotationPressed) viewfinder.ResetRoll();
                    float rollDelta = GameplayInput.RotationDelta(dt);
                    if (Mathf.Abs(rollDelta) > 0.0001f) viewfinder.AdjustRoll(rollDelta);

                    lastDynamicQuery = dynamicPlacement.Evaluate(
                        playerBinder.PlayerCamera,
                        inventory.ActivePrint,
                        viewfinder.RollDegrees,
                        playerBinder.Controller != null ? playerBinder.Controller.FeetPosition : playerBinder.PlayerCamera.transform.position,
                        0.35f,
                        playerBinder.Controller != null ? playerBinder.Controller.StandHeight : 1.8f,
                        AreMandatoryGatesSolved());

                    dynamicPlacement.UpdatePreview(lastDynamicQuery, true);
                    viewfinder.ApplyDynamicFeedback(lastDynamicQuery.HasTarget, lastDynamicQuery.IsValid, lastDynamicQuery.Reason);

                    if (GameplayInput.PlacePhotoPressed && viewfinder.CanAttemptConfirmNow())
                        HandleDynamicPlaceAttempt(lastDynamicQuery);
                }
                else if (dynamicPlacement != null)
                {
                    dynamicPlacement.HidePreview();
                }
                viewfinder.StepVisuals(dt, false, GetActiveWhisper());
            }

            UpdateMinimalHUD();
        }

        public void TogglePause()
        {
            isPaused = !isPaused;
            if (isPaused)
            {
                Time.timeScale = 0f;
                if (playerBinder != null) playerBinder.SetControlsActive(false);
                if (pauseOverlay != null) pauseOverlay.SetPaused(true);
            }
            else
            {
                Time.timeScale = 1f;
                inputDebounceUntil = Time.unscaledTime + 0.15f;
                if (pauseOverlay != null) pauseOverlay.SetPaused(false);
                if (playerBinder != null) playerBinder.SetControlsActive(true);
            }
        }

        public void RecoverFromFall()
        {
            if (activeLadder != null) { activeLadder.ForceCancel(); activeLadder = null; }
            if (ladderInteractable != null) ladderInteractable.ForceCancel();
            if (viewfinder != null) viewfinder.ClearAll(anchorStations, true);
            if (dynamicPlacement != null) dynamicPlacement.HidePreview();
            if (playerBinder != null && playerBinder.Controller != null)
            {
                Vector3 pos = currentSafeTransform != null
                    ? currentSafeTransform.position
                    : (hasSafeLocalOffset ? transform.TransformPoint(localSafeOffset) : transform.position);
                Quaternion rot = currentSafeTransform != null
                    ? currentSafeTransform.rotation
                    : (hasSafeLocalOffset ? transform.rotation * localSafeRotation : transform.rotation);

                playerBinder.Controller.transform.position = pos;
                playerBinder.Controller.SetFeetPosition(pos);
                playerBinder.Controller.SetHorizontalVelocity(Vector3.zero);
                playerBinder.Controller.SetVerticalVelocity(0f);
                playerBinder.Controller.transform.rotation = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
                Physics.SyncTransforms();
            }
            PlayClip(failClip, 0.30f);
        }

        public void PromoteSafePoint(string requiredStageId, Transform safeTarget)
        {
            PhotoAnchorStation st = FindStation(requiredStageId);
            if (st != null && !st.IsSolved) return;
            SetSafeCheckpointTransform(safeTarget);
        }

        public void NotifySecretCollectibleFound()
        {
            PlayClip(completeClip, 0.45f);
            ShowWhisper("Secret found.", 2.5f);
        }

        public void TryCompleteGameplay()
        {
            if (hasCompleted || !AreMandatoryGatesSolved()) return;

            hasCompleted = true;
            if (viewfinder != null) viewfinder.ClearAll(anchorStations);
            if (ladderInteractable != null) ladderInteractable.ForceCancel();

            if (exitBeaconRenderer != null)
            {
                beaconMpb ??= new MaterialPropertyBlock();
                beaconMpb.SetColor(EmissionColorId, new Color(0.95f, 0.80f, 0.36f) * 1.4f);
                exitBeaconRenderer.SetPropertyBlock(beaconMpb);
            }

            PlayClip(completeClip, 0.65f);
            OnGameplayCompleted?.Invoke();
            onGameplayCompleted?.Invoke();
        }

        void HandlePlaceAttempt(AlignmentResult eval, PhotoAnchorStation candidate)
        {
            if (candidate == null)
            {
                PlayClip(failClip, 0.25f);
                ShowWhisper("Move in front of a missing structure frame.", 2.0f);
                return;
            }

            if (!eval.IsAligned)
            {
                if (hintController != null) hintController.RegisterFailure(candidate, inventory);
                PlayClip(failClip, 0.30f);
                if (!string.IsNullOrEmpty(eval.Whisper)) ShowWhisper(eval.Whisper, 2.6f);
                return;
            }

            if (playerBinder != null && playerBinder.Controller != null &&
                candidate.WouldIntersectPlayerOnSolve(playerBinder.Controller.FeetPosition, 0.35f, playerBinder.Controller.StandHeight))
            {
                ShowWhisper("Step slightly back to restore this structure.", 2.0f);
                PlayClip(failClip, 0.25f);
                return;
            }

            candidate.SetSolvedState(true, true);
            if (!solveOrder.Contains(candidate.stageId))
                solveOrder.Add(candidate.stageId);
            if (candidate.safeRecoveryPoint != null)
                SetSafeCheckpointTransform(candidate.safeRecoveryPoint);

            if (hintController != null) hintController.ResetProgress(anchorStations);
            if (inventory != null) inventory.ClearActive();
            if (viewfinder != null)
            {
                viewfinder.TriggerConfirmFlash();
                viewfinder.ClearAll(anchorStations);
            }

            UpdateExitBarrierState();
            PlayClip(placeClip, 0.55f);
        }

        public void RestoreCheckpointState()
        {
            if (dynamicPlacement != null)
                dynamicPlacement.RestoreSnapshots(savedCheckpointSnapshots);
            UpdateExitBarrierState();
        }

        public void HandleDynamicPlaceAttempt(DynamicPlacementQuery query)
        {
            if (!query.IsValid)
            {
                PhotoAnchorStation hintTarget = FindStation(query.TargetStageId);
                if (hintController != null && hintTarget != null) hintController.RegisterFailure(hintTarget, inventory);
                PlayClip(failClip, 0.30f);
                if (!string.IsNullOrEmpty(query.Reason)) ShowWhisper(query.Reason, 2.4f);
                return;
            }

            if (dynamicPlacement.HasRecordForPrint(query.PrintId))
            {
                ShowWhisper("Photograph already placed.", 1.8f);
                PlayClip(failClip, 0.25f);
                return;
            }

            Vector3 feet = playerBinder != null && playerBinder.Controller != null ? playerBinder.Controller.FeetPosition : query.Position;
            Quaternion rot = playerBinder != null && playerBinder.Controller != null ? playerBinder.Controller.transform.rotation : Quaternion.identity;

            DynamicPlacementRecord rec = dynamicPlacement.Place(query, feet, rot, true);
            if (rec == null) return;

            if (!string.IsNullOrEmpty(query.TargetStageId))
            {
                dynamicallySolvedStages.Add(query.TargetStageId);
                if (!solveOrder.Contains(query.TargetStageId))
                    solveOrder.Add(query.TargetStageId);
            }

            savedCheckpointSnapshots = dynamicPlacement.CaptureSnapshots();
            SetSafeCheckpointAt(feet, rot);

            if (hintController != null) hintController.ResetProgress(anchorStations);
            if (inventory != null) inventory.ClearActive();
            if (viewfinder != null)
            {
                viewfinder.TriggerConfirmFlash();
                viewfinder.ClearAll(anchorStations);
            }
            dynamicPlacement.HidePreview();

            UpdateExitBarrierState();
            PlayClip(placeClip, 0.55f);
        }

        void SetSafeCheckpointAt(Vector3 pos, Quaternion rot)
        {
            currentSafeTransform = null;
            localSafeOffset = transform.InverseTransformPoint(pos);
            localSafeRotation = Quaternion.Inverse(transform.rotation) * rot;
            hasSafeLocalOffset = true;
        }

        void TryUndoLastSolve()
        {
            if (playerBinder == null || playerBinder.Controller == null) return;

            if (dynamicPlacement != null && dynamicPlacement.Records.Count > 0)
            {
                var lastRec = dynamicPlacement.Records[dynamicPlacement.Records.Count - 1];
                if (!dynamicPlacement.CanSafeUndo(lastRec, playerBinder.Controller.FeetPosition, 0.35f, playerBinder.Controller.StandHeight))
                {
                    ShowWhisper("Step clear of the doorway to retrieve the photograph.", 2.0f);
                    return;
                }
                if (viewfinder != null) viewfinder.ClearAll(anchorStations);
                dynamicPlacement.HidePreview();
                string undoStage = lastRec.StageId;
                string undoPrint = lastRec.PrintId;
                dynamicPlacement.UndoRecord(lastRec);

                if (!string.IsNullOrEmpty(undoStage) && !HasRemainingDynamicRecordForStage(undoStage))
                {
                    dynamicallySolvedStages.Remove(undoStage);
                    solveOrder.Remove(undoStage);
                }

                savedCheckpointSnapshots = dynamicPlacement.CaptureSnapshots();
                PhotoPrintData dp = FindPrint(undoPrint);
                if (dp != null && inventory != null) inventory.Acquire(dp, true);
                UpdateExitBarrierState();
                PlayClip(pickupClip, 0.35f);
                return;
            }

            if (solveOrder.Count == 0) return;
            string lastId = solveOrder[solveOrder.Count - 1];
            PhotoAnchorStation st = FindStation(lastId);
            if (st == null || !st.IsSolved) return;

            if (!st.CanSafeUndo(playerBinder.Controller.FeetPosition, 0.35f, playerBinder.Controller.StandHeight))
            {
                ShowWhisper("Step to the front approach side to retrieve the photograph.", 2.0f);
                return;
            }

            if (viewfinder != null) viewfinder.ClearAll(anchorStations);
            st.SetSolvedState(false, false);
            solveOrder.RemoveAt(solveOrder.Count - 1);

            PhotoPrintData p = FindPrint(st.validPrintId);
            if (p != null && inventory != null) inventory.Acquire(p, true);
            UpdateExitBarrierState();
            PlayClip(pickupClip, 0.35f);
        }

        bool HasRemainingDynamicRecordForStage(string stageId)
        {
            if (dynamicPlacement == null) return false;
            var recs = dynamicPlacement.Records;
            for (int i = 0; i < recs.Count; i++)
                if (string.Equals(recs[i].StageId, stageId, StringComparison.Ordinal)) return true;
            return false;
        }

        bool TryInteractWithLadder()
        {
            if (playerBinder == null || playerBinder.Controller == null) return false;
            Vector3 feet = playerBinder.Controller.FeetPosition;

            if (dynamicPlacement != null)
            {
                LadderInteractable dynLad = dynamicPlacement.FindNearestLadder(feet);
                if (dynLad != null)
                {
                    if (viewfinder != null) viewfinder.ClearAll(anchorStations);
                    dynamicPlacement.HidePreview();
                    activeLadder = dynLad;
                    dynLad.BeginOrDismount(playerBinder.Controller);
                    return true;
                }
            }

            if (ladderInteractable == null) return false;
            PhotoAnchorStation a4 = FindStation("A4");
            if (a4 == null || !a4.IsSolved) return false;
            if (!ladderInteractable.CanInteract(feet)) return false;

            if (viewfinder != null) viewfinder.ClearAll(anchorStations);
            ladderInteractable.BeginOrDismount(playerBinder.Controller);
            return true;
        }

        void TryCollectNearbyPickup()
        {
            PhotoPickup best = FindNearbyPickup();
            if (best == null || best.IsCollected || best.printData == null) return;

            best.SetCollected(true);
            if (inventory != null) inventory.Acquire(best.printData, true);
            if (viewfinder != null && viewfinder.IsFraming)
                viewfinder.ConfigurePhoto(inventory.ActivePrint, true);
            PlayClip(pickupClip, 0.45f);
        }

        PhotoPickup FindNearbyPickup()
        {
            if (pickups == null || playerBinder == null || playerBinder.Controller == null) return null;
            PhotoPickup best = null;
            float bestDist = 3.2f;
            Vector3 p = playerBinder.Controller.FeetPosition + Vector3.up * 1.0f;
            for (int i = 0; i < pickups.Length; i++)
            {
                PhotoPickup pk = pickups[i];
                if (pk == null || pk.IsCollected) continue;
                float d = Vector3.Distance(p, pk.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = pk;
                }
            }
            return best;
        }

        void ResetWorldUnsolved()
        {
            solveOrder.Clear();
            dynamicallySolvedStages.Clear();
            savedCheckpointSnapshots.Clear();
            if (activeLadder != null) { activeLadder.ForceCancel(); activeLadder = null; }
            if (ladderInteractable != null) ladderInteractable.ForceCancel();
            if (dynamicPlacement != null) dynamicPlacement.ClearAll();
            if (viewfinder != null) viewfinder.ClearAll(anchorStations, true);
            if (inventory != null) inventory.ResetAll();
            if (hintController != null) hintController.ResetProgress(anchorStations);

            if (anchorStations != null)
            {
                for (int i = 0; i < anchorStations.Length; i++)
                {
                    if (anchorStations[i] == null) continue;
                    anchorStations[i].CacheReferences();
                    anchorStations[i].SetSolvedState(false, false);
                }
            }

            if (pickups != null)
            {
                for (int i = 0; i < pickups.Length; i++)
                    if (pickups[i] != null) pickups[i].SetCollected(false);
            }

            if (secretCollectible != null) secretCollectible.SetCollected(false);
            UpdateExitBarrierState();
        }

        void UpdateMinimalHUD()
        {
            bool hasActive = inventory != null && inventory.ActivePrint != null;
            if (miniCardContainer != null)
                miniCardContainer.SetActive(hasActive);
            if (miniCardImage != null && hasActive)
                miniCardImage.texture = inventory.ActivePrint.printTexture;

            if (interactPromptText != null)
            {
                string prompt = "";
                if ((activeLadder != null && activeLadder.IsClimbing) || (ladderInteractable != null && ladderInteractable.IsClimbing))
                    prompt = "W / S  Climb   |   E  Dismount";
                else
                {
                    bool canDynLadder = dynamicPlacement != null &&
                        playerBinder != null && playerBinder.Controller != null &&
                        dynamicPlacement.FindNearestLadder(playerBinder.Controller.FeetPosition) != null;
                    PhotoAnchorStation a4 = FindStation("A4");
                    if (canDynLadder || (a4 != null && a4.IsSolved && ladderInteractable != null &&
                        playerBinder != null && playerBinder.Controller != null &&
                        ladderInteractable.CanInteract(playerBinder.Controller.FeetPosition)))
                        prompt = "E  Climb";
                    else
                    {
                        PhotoPickup pk = FindNearbyPickup();
                        if (pk != null && !pk.IsCollected)
                            prompt = "E  Take";
                    }
                }
                if (!string.Equals(prompt, lastPromptDisplayed, StringComparison.Ordinal))
                {
                    lastPromptDisplayed = prompt;
                    interactPromptText.gameObject.SetActive(!string.IsNullOrEmpty(prompt));
                    interactPromptText.text = prompt;
                }
            }
        }

        void UpdateExitBarrierState()
        {
            bool unlocked = AreMandatoryGatesSolved();
            if (exitUnlockedIndicator != null) exitUnlockedIndicator.SetActive(unlocked);
            if (exitLockedBarrier != null) exitLockedBarrier.SetActive(!unlocked);
        }

        bool AreMandatoryGatesSolved()
        {
            if (anchorStations == null) return false;
            int solvedReq = 0;
            for (int i = 0; i < anchorStations.Length; i++)
            {
                var st = anchorStations[i];
                if (st != null && st.required && (st.IsSolved || dynamicallySolvedStages.Contains(st.stageId)))
                    solvedReq++;
            }
            return solvedReq >= 5;
        }

        bool IsPrintUsed(string printId)
        {
            if (dynamicPlacement != null)
            {
                var recs = dynamicPlacement.Records;
                for (int i = 0; i < recs.Count; i++)
                    if (string.Equals(recs[i].PrintId, printId, StringComparison.Ordinal)) return true;
            }
            if (anchorStations == null) return false;
            for (int i = 0; i < anchorStations.Length; i++)
            {
                if (anchorStations[i] != null && anchorStations[i].IsSolved &&
                    string.Equals(anchorStations[i].validPrintId, printId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        PhotoAnchorStation GetNextRequiredUnsolvedStation()
        {
            if (anchorStations == null) return null;
            for (int i = 0; i < anchorStations.Length; i++)
            {
                var st = anchorStations[i];
                if (st != null && st.required && !st.IsSolved && !dynamicallySolvedStages.Contains(st.stageId))
                    return st;
            }
            return null;
        }

        PhotoAnchorStation FindStation(string id)
        {
            if (anchorStations == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < anchorStations.Length; i++)
            {
                if (anchorStations[i] != null && string.Equals(anchorStations[i].stageId, id, StringComparison.Ordinal))
                    return anchorStations[i];
            }
            return null;
        }

        PhotoPrintData FindPrint(string id)
        {
            if (allPrints == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < allPrints.Length; i++)
            {
                if (allPrints[i] != null && string.Equals(allPrints[i].printId, id, StringComparison.Ordinal))
                    return allPrints[i];
            }
            return null;
        }

        void SetSafeCheckpointTransform(Transform t)
        {
            currentSafeTransform = t;
            if (t != null)
            {
                localSafeOffset = transform.InverseTransformPoint(t.position);
                localSafeRotation = Quaternion.Inverse(transform.rotation) * t.rotation;
                hasSafeLocalOffset = true;
            }
        }

        string GetActiveWhisper() => Time.unscaledTime <= transientWhisperUntil ? transientWhisper : "";

        void ShowWhisper(string msg, float duration)
        {
            transientWhisper = msg;
            transientWhisperUntil = Time.unscaledTime + duration;
        }

        void PlayClip(AudioClip clip, float volume)
        {
            if (sfxSource != null && clip != null)
                sfxSource.PlayOneShot(clip, volume);
        }

        void BuildAudioClips()
        {
            pickupClip = CreateTone(560f, 0.11f, 0.16f);
            placeClip = CreateTone(720f, 0.24f, 0.22f);
            failClip = CreateTone(210f, 0.15f, 0.18f);
            completeClip = CreateTone(880f, 0.35f, 0.24f);
        }

        static AudioClip CreateTone(float hz, float duration, float amp)
        {
            int sr = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float env = 1f - ((float)i / samples);
                data[i] = Mathf.Sin(2f * Mathf.PI * hz * t) * amp * env;
            }
            var clip = AudioClip.Create("Tone", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
