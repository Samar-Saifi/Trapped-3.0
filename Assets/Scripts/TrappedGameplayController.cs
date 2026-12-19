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
                    viewfinder.SetFraming(false, null, anchorStations);
            }

            AlignmentResult eval = default;
            if (viewfinder != null)
            {
                if (viewfinder.IsFraming && playerBinder != null && playerBinder.PlayerCamera != null)
                {
                    if (GameplayInput.ResetRotationPressed) viewfinder.ResetRoll();
                    float rollDelta = GameplayInput.RotationDelta(dt);
                    if (Mathf.Abs(rollDelta) > 0.0001f) viewfinder.AdjustRoll(rollDelta);

                    eval = viewfinder.EvaluateFrame(playerBinder.PlayerCamera, inventory.ActivePrint, anchorStations);
                    if (GameplayInput.PlacePhotoPressed && viewfinder.CanAttemptConfirmNow())
                        HandlePlaceAttempt(eval, viewfinder.CurrentCandidate);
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
            if (ladderInteractable != null) ladderInteractable.ForceCancel();
            if (viewfinder != null) viewfinder.ClearAll(anchorStations, true);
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

        void TryUndoLastSolve()
        {
            if (solveOrder.Count == 0 || playerBinder == null || playerBinder.Controller == null) return;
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

        bool TryInteractWithLadder()
        {
            if (ladderInteractable == null || playerBinder == null || playerBinder.Controller == null) return false;
            PhotoAnchorStation a4 = FindStation("A4");
            if (a4 == null || !a4.IsSolved) return false;
            if (!ladderInteractable.CanInteract(playerBinder.Controller.FeetPosition)) return false;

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
            if (ladderInteractable != null) ladderInteractable.ForceCancel();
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
                if (ladderInteractable != null && ladderInteractable.IsClimbing)
                    prompt = "W / S  Climb   |   E  Dismount";
                else
                {
                    PhotoAnchorStation a4 = FindStation("A4");
                    if (a4 != null && a4.IsSolved && ladderInteractable != null &&
                        playerBinder != null && playerBinder.Controller != null &&
                        ladderInteractable.CanInteract(playerBinder.Controller.FeetPosition))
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
                if (anchorStations[i] != null && anchorStations[i].required && anchorStations[i].IsSolved)
                    solvedReq++;
            }
            return solvedReq >= 5;
        }

        bool IsPrintUsed(string printId)
        {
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
                if (anchorStations[i] != null && anchorStations[i].required && !anchorStations[i].IsSolved)
                    return anchorStations[i];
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
