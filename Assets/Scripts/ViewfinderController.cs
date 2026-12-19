using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Trapped.Gameplay
{
    public class ViewfinderController : MonoBehaviour
    {
        [Header("Display Elements")]
        public GameObject viewfinderRoot;
        public RectTransform photoRect;
        public RawImage photoImage;
        public Image photoBorderImage;
        public Image alignmentLineFill;
        public Image crosshairImage;
        public TMP_Text whisperText;

        [Header("Motion Settings")]
        public float baseHeightFraction = 0.62f;
        public float openTransitionSpeed = 9f;
        public float rollLerpSpeed = 18f;

        bool isFraming;
        float openBlend;
        float targetRollDeg;
        float currentRollDeg;
        float nextConfirmAllowedTime;
        float flashPulse;

        PhotoAnchorStation currentCandidate;
        AlignmentResult lastResult;

        public bool IsFraming => isFraming;
        public float RollDegrees => targetRollDeg;
        public PhotoAnchorStation CurrentCandidate => currentCandidate;
        public AlignmentResult LastResult => lastResult;

        public void ConfigurePhoto(PhotoPrintData print, bool resetRoll = true)
        {
            if (photoImage != null)
                photoImage.texture = print != null ? print.printTexture : null;
            UpdatePhotoRectAspect(print != null ? print.aspectRatio : 4f / 3f);
            if (resetRoll)
            {
                targetRollDeg = 0f;
                currentRollDeg = 0f;
                ApplyTransformState();
            }
        }

        public void SetFraming(bool active, PhotoPrintData activePrint, PhotoAnchorStation[] stations, bool resetRoll = true)
        {
            if (active && activePrint == null) active = false;
            isFraming = active;

            if (active)
            {
                if (viewfinderRoot != null && !viewfinderRoot.activeSelf)
                    viewfinderRoot.SetActive(true);
                ConfigurePhoto(activePrint, resetRoll);
            }
            else
            {
                ClearGhosts(stations);
                currentCandidate = null;
                lastResult = default;
            }
        }

        public void ClearAll(PhotoAnchorStation[] stations, bool immediate = false)
        {
            isFraming = false;
            targetRollDeg = 0f;
            currentRollDeg = 0f;
            currentCandidate = null;
            lastResult = default;
            ClearGhosts(stations);
            if (immediate)
            {
                openBlend = 0f;
                ApplyTransformState();
                if (viewfinderRoot != null) viewfinderRoot.SetActive(false);
            }
        }

        public void TriggerConfirmFlash()
        {
            flashPulse = 1f;
        }

        public void AdjustRoll(float deltaDeg)
        {
            if (!isFraming || Mathf.Abs(deltaDeg) < 0.0001f) return;
            targetRollDeg = Mathf.Repeat(targetRollDeg + deltaDeg + 180f, 360f) - 180f;
        }

        public void ApplyDynamicFeedback(bool hasTarget, bool isValid, string reason)
        {
            lastResult = new AlignmentResult
            {
                InViewingRegion = hasTarget,
                AllowedSide = hasTarget,
                FacingValid = hasTarget,
                IsAligned = hasTarget && isValid,
                Score01 = isValid ? 1f : (hasTarget ? 0.45f : 0f),
                Whisper = isValid ? "" : (reason ?? "")
            };
            Color borderColor = isValid
                ? new Color(0.24f, 0.92f, 0.48f, 0.94f)
                : (hasTarget
                    ? new Color(0.95f, 0.38f, 0.30f, 0.85f)
                    : new Color(0.90f, 0.90f, 0.92f, 0.62f));
            if (photoBorderImage != null)
            {
                borderColor.a *= openBlend;
                photoBorderImage.color = borderColor;
            }
            if (alignmentLineFill != null)
            {
                alignmentLineFill.fillAmount = Mathf.Clamp01(lastResult.Score01);
                Color lineCol = borderColor;
                lineCol.a = openBlend * 0.95f;
                alignmentLineFill.color = lineCol;
            }
        }

        public void ResetRoll()
        {
            targetRollDeg = 0f;
        }

        public void StepVisuals(float dt, bool paused, string whisperOverride)
        {
            if (!paused)
            {
                float targetBlend = isFraming ? 1f : 0f;
                openBlend = Mathf.MoveTowards(openBlend, targetBlend, openTransitionSpeed * dt);
                currentRollDeg = Mathf.Lerp(currentRollDeg, targetRollDeg, 1f - Mathf.Exp(-rollLerpSpeed * dt));
                if (Mathf.Abs(currentRollDeg - targetRollDeg) < 0.02f) currentRollDeg = targetRollDeg;
                flashPulse = Mathf.Max(0f, flashPulse - dt * 3.5f);
            }

            if (viewfinderRoot != null)
            {
                bool shouldShow = isFraming || openBlend > 0.01f;
                if (viewfinderRoot.activeSelf != shouldShow)
                    viewfinderRoot.SetActive(shouldShow);
            }

            ApplyTransformState();

            if (crosshairImage != null)
            {
                crosshairImage.color = isFraming && lastResult.IsAligned
                    ? new Color(0.28f, 0.94f, 0.54f, 0.95f)
                    : new Color(1f, 1f, 1f, 0.65f);
            }

            if (whisperText != null)
            {
                string msg = !string.IsNullOrEmpty(whisperOverride)
                    ? whisperOverride
                    : (isFraming && openBlend > 0.9f ? lastResult.Whisper : "");
                whisperText.gameObject.SetActive(!string.IsNullOrEmpty(msg));
                whisperText.text = msg ?? "";
            }
        }

        public Vector2 UvToScreenPoint(Vector2 uv, float aspect)
        {
            float screenH = Mathf.Max(1f, Screen.height);
            float photoH = screenH * baseHeightFraction;
            float photoW = photoH * Mathf.Max(0.4f, aspect);
            Vector2 localPx = new Vector2((uv.x - 0.5f) * photoW, (uv.y - 0.5f) * photoH);
            float rad = currentRollDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            Vector2 rotated = new Vector2(localPx.x * cos - localPx.y * sin, localPx.x * sin + localPx.y * cos);
            return new Vector2(Screen.width * 0.5f, screenH * 0.5f) + rotated;
        }

        public AlignmentResult EvaluateFrame(Camera cam, PhotoPrintData activePrint, PhotoAnchorStation[] stations)
        {
            lastResult = default;
            currentCandidate = null;
            if (!isFraming || cam == null || activePrint == null || stations == null)
                return lastResult;

            UpdatePhotoRectAspect(activePrint.aspectRatio);

            PhotoAnchorStation bestStation = null;
            float bestPriority = float.MaxValue;
            AlignmentResult bestEval = default;

            for (int i = 0; i < stations.Length; i++)
            {
                PhotoAnchorStation st = stations[i];
                if (st == null || st.IsSolved) continue;

                float dist = Vector3.Distance(cam.transform.position, st.transform.position);
                if (dist > st.maxViewDistance + 1.5f) continue;

                AlignmentResult ev = st.Evaluate(cam, activePrint, this, currentRollDeg);
                float priority = dist;
                if (ev.InViewingRegion && ev.AllowedSide && ev.FacingValid)
                    priority = ev.RmsError * 10f;
                if (ev.IsAligned)
                    priority -= 100f;

                if (bestStation == null || priority < bestPriority)
                {
                    bestPriority = priority;
                    bestStation = st;
                    bestEval = ev;
                }
            }

            currentCandidate = bestStation;
            lastResult = bestEval;

            for (int i = 0; i < stations.Length; i++)
            {
                PhotoAnchorStation st = stations[i];
                if (st == null) continue;
                bool showGhost = st == bestStation &&
                                 bestEval.InViewingRegion &&
                                 bestEval.AllowedSide &&
                                 bestEval.FacingValid &&
                                 (bestEval.CorrectPrint || bestEval.IsDecoyMismatch);
                st.SetGhostVisible(showGhost, bestEval.IsAligned);
            }

            ApplyFrameColors(bestEval);
            return lastResult;
        }

        public bool CanAttemptConfirmNow()
        {
            if (!isFraming) return false;
            if (Time.unscaledTime < nextConfirmAllowedTime) return false;
            nextConfirmAllowedTime = Time.unscaledTime + 0.30f;
            return true;
        }

        void ApplyTransformState()
        {
            if (photoRect != null)
            {
                float eased = 1f - (1f - openBlend) * (1f - openBlend);
                float s = Mathf.Lerp(0.86f, 1f, eased);
                photoRect.localScale = new Vector3(s, s, 1f);
                photoRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-80f, 0f, eased));
                photoRect.localRotation = Quaternion.Euler(0f, 0f, currentRollDeg);
            }
            if (photoImage != null)
            {
                Color c = Color.white;
                c.a = Mathf.Lerp(0f, 0.56f, openBlend) + flashPulse * 0.28f;
                photoImage.color = c;
            }
        }

        void ApplyFrameColors(AlignmentResult ev)
        {
            Color borderColor = ev.IsAligned
                ? new Color(0.24f, 0.92f, 0.48f, 0.94f)
                : (ev.Score01 > 0.65f
                    ? new Color(0.95f, 0.78f, 0.28f, 0.85f)
                    : new Color(0.90f, 0.90f, 0.92f, 0.62f));

            if (photoBorderImage != null)
            {
                borderColor.a *= openBlend;
                photoBorderImage.color = borderColor;
            }
            if (alignmentLineFill != null)
            {
                alignmentLineFill.fillAmount = Mathf.Clamp01(ev.Score01);
                Color lineCol = borderColor;
                lineCol.a = openBlend * 0.95f;
                alignmentLineFill.color = lineCol;
            }
        }

        void UpdatePhotoRectAspect(float aspect)
        {
            if (photoRect == null) return;
            RectTransform parent = photoRect.parent as RectTransform;
            float parentH = parent != null && parent.rect.height > 10f ? parent.rect.height : Screen.height;
            float h = parentH * baseHeightFraction;
            float w = h * Mathf.Max(0.4f, aspect);
            photoRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            photoRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
        }

        static void ClearGhosts(PhotoAnchorStation[] stations)
        {
            if (stations == null) return;
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] != null) stations[i].SetGhostVisible(false, false);
            }
        }
    }
}
