using System;
using System.Collections;
using UnityEngine;

namespace Trapped.Gameplay
{
    public enum AnchorKind
    {
        EntranceDoor,
        NotchedGate,
        Stairs,
        Bridge,
        Ladder,
        MirrorAlcove
    }

    public struct AlignmentResult
    {
        public bool CorrectPrint;
        public bool IsDecoyMismatch;
        public bool InViewingRegion;
        public bool AllowedSide;
        public bool FacingValid;
        public bool DistanceValid;
        public bool AllPointsOnScreen;
        public bool Occluded;
        public bool IsAligned;
        public float RmsError;
        public float WorstPointError;
        public float Score01;
        public string Whisper;
    }

    public class PhotoAnchorStation : MonoBehaviour
    {
        [Header("Station Identity")]
        public string stageId = "A0";
        public string validPrintId = "P0";
        public string stageTitle = "Entrance Gate";
        public AnchorKind anchorKind = AnchorKind.EntranceDoor;
        public bool required = true;

        [Header("Perspective Reference")]
        public Transform[] landmarkTransforms;
        public Transform authoredReferencePose;
        public Transform safeRecoveryPoint;
        public Transform destinationLandingPoint;

        [Header("Local-Space Approach Bounds")]
        public Vector3 localViewingCenter;
        public Vector3 localViewingSize = new Vector3(5.6f, 4.0f, 6.0f);
        public Vector3 localApproachNormal = new Vector3(0f, 0f, -1f);
        public float maxViewDistance = 9.5f;
        public float minFacingDot = 0.65f;

        [Header("Tolerances")]
        public float rmsTolerance = 0.025f;
        public float maxPointTolerance = 0.045f;
        public float maxRollDegrees = 8f;

        [Header("Structure & Materialization")]
        public GameObject blockerRoot;
        public GameObject restoredRoot;
        public GameObject ghostPreviewRoot;
        public Transform[] animatedParts;
        public GameObject[] clueHighlights;
        public GameObject regionHintRing;
        public Collider[] ignoredOcclusionColliders;
        public LayerMask occlusionMask = 1;

        Collider[] restoredColliders;
        Collider[] blockerColliders;
        Renderer[] ghostRenderers;
        Renderer[] clueRenderers;
        MaterialPropertyBlock ghostMpb;
        MaterialPropertyBlock clueMpb;
        Vector3[] cachedPartScales;
        Vector3[] cachedPartPositions;
        Vector2[] worldScreenCache;
        Vector2[] printScreenCache;
        readonly RaycastHit[] occlusionHitBuffer = new RaycastHit[16];
        readonly Collider[] overlapColliderBuffer = new Collider[16];
        Coroutine activeAnim;
        bool isSolved;

        public bool IsSolved => isSolved;

        void Awake()
        {
            CacheReferences();
            ApplyImmediateState(false);
        }

        void OnDisable()
        {
            if (activeAnim != null)
            {
                StopCoroutine(activeAnim);
                activeAnim = null;
                RestoreAnimatedTransforms();
            }
        }

        public void CacheReferences()
        {
            if (restoredRoot != null)
                restoredColliders = restoredRoot.GetComponentsInChildren<Collider>(true);
            if (blockerRoot != null)
                blockerColliders = blockerRoot.GetComponentsInChildren<Collider>(true);
            if (ghostPreviewRoot != null)
                ghostRenderers = ghostPreviewRoot.GetComponentsInChildren<Renderer>(true);

            if (clueHighlights != null)
            {
                clueRenderers = new Renderer[clueHighlights.Length];
                for (int i = 0; i < clueHighlights.Length; i++)
                {
                    if (clueHighlights[i] != null)
                        clueRenderers[i] = clueHighlights[i].GetComponent<Renderer>();
                }
            }

            if (landmarkTransforms != null && (worldScreenCache == null || worldScreenCache.Length != landmarkTransforms.Length))
            {
                worldScreenCache = new Vector2[landmarkTransforms.Length];
                printScreenCache = new Vector2[landmarkTransforms.Length];
            }

            ghostMpb ??= new MaterialPropertyBlock();
            clueMpb ??= new MaterialPropertyBlock();

            if (animatedParts != null && (cachedPartScales == null || cachedPartScales.Length != animatedParts.Length))
            {
                cachedPartScales = new Vector3[animatedParts.Length];
                cachedPartPositions = new Vector3[animatedParts.Length];
                for (int i = 0; i < animatedParts.Length; i++)
                {
                    if (animatedParts[i] == null) continue;
                    cachedPartScales[i] = animatedParts[i].localScale;
                    cachedPartPositions[i] = animatedParts[i].localPosition;
                }
            }
        }

        public void SetSolvedState(bool solved, bool animate = false)
        {
            if (activeAnim != null)
            {
                StopCoroutine(activeAnim);
                activeAnim = null;
            }
            isSolved = solved;

            if (!animate || !Application.isPlaying)
            {
                ApplyImmediateState(solved);
                return;
            }

            if (solved)
                activeAnim = StartCoroutine(AnimateMaterializationRoutine());
            else
                ApplyImmediateState(false);
        }

        void ApplyImmediateState(bool solved)
        {
            if (blockerRoot != null) blockerRoot.SetActive(!solved);
            if (restoredRoot != null) restoredRoot.SetActive(solved);
            if (ghostPreviewRoot != null) ghostPreviewRoot.SetActive(false);
            if (!solved && regionHintRing != null) regionHintRing.SetActive(false);
            RestoreAnimatedTransforms();
        }

        void RestoreAnimatedTransforms()
        {
            if (animatedParts == null || cachedPartScales == null) return;
            for (int i = 0; i < animatedParts.Length; i++)
            {
                if (animatedParts[i] == null) continue;
                animatedParts[i].gameObject.SetActive(true);
                animatedParts[i].localScale = cachedPartScales[i];
                animatedParts[i].localPosition = cachedPartPositions[i];
            }
        }

        IEnumerator AnimateMaterializationRoutine()
        {
            if (blockerRoot != null) blockerRoot.SetActive(false);
            if (ghostPreviewRoot != null) ghostPreviewRoot.SetActive(false);
            if (regionHintRing != null) regionHintRing.SetActive(false);
            if (restoredRoot != null) restoredRoot.SetActive(true);

            if (animatedParts == null || animatedParts.Length == 0 || cachedPartScales == null)
            {
                activeAnim = null;
                yield break;
            }

            if (anchorKind == AnchorKind.Stairs || anchorKind == AnchorKind.Ladder)
            {
                for (int i = 0; i < animatedParts.Length; i++)
                {
                    if (animatedParts[i] == null) continue;
                    animatedParts[i].localScale = new Vector3(
                        cachedPartScales[i].x,
                        0.02f,
                        cachedPartScales[i].z);
                }

                float perStep = 0.045f;
                float elapsed = 0f;
                float total = 0.35f + animatedParts.Length * perStep;
                while (elapsed < total)
                {
                    elapsed += Time.deltaTime;
                    for (int i = 0; i < animatedParts.Length; i++)
                    {
                        if (animatedParts[i] == null) continue;
                        float t = Mathf.Clamp01((elapsed - i * perStep) / 0.18f);
                        float ease = 1f - (1f - t) * (1f - t);
                        float sy = Mathf.Lerp(0.02f, cachedPartScales[i].y, ease);
                        animatedParts[i].localScale = new Vector3(cachedPartScales[i].x, sy, cachedPartScales[i].z);
                    }
                    yield return null;
                }
            }
            else if (anchorKind == AnchorKind.Bridge)
            {
                // Extend bridge smoothly across the chasm along local +X
                Vector3 westAnchor = cachedPartPositions[0] - Vector3.right * (cachedPartScales[0].x * 0.5f);
                float duration = 0.55f;
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                    for (int i = 0; i < animatedParts.Length; i++)
                    {
                        if (animatedParts[i] == null) continue;
                        float sx = Mathf.Lerp(0.05f, cachedPartScales[i].x, t);
                        animatedParts[i].localScale = new Vector3(sx, cachedPartScales[i].y, cachedPartScales[i].z);
                        animatedParts[i].localPosition = new Vector3(
                            westAnchor.x + sx * 0.5f,
                            cachedPartPositions[i].y,
                            cachedPartPositions[i].z);
                    }
                    yield return null;
                }
            }
            else
            {
                // Gates & mirror alcove settle smoothly into the open archways
                float duration = 0.42f;
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                    for (int i = 0; i < animatedParts.Length; i++)
                    {
                        if (animatedParts[i] == null) continue;
                        animatedParts[i].localScale = Vector3.Lerp(cachedPartScales[i] * 0.72f, cachedPartScales[i], t);
                    }
                    yield return null;
                }
            }

            RestoreAnimatedTransforms();
            activeAnim = null;
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public void SetGhostVisible(bool visible, bool aligned)
        {
            if (ghostPreviewRoot == null || isSolved) return;
            ghostPreviewRoot.SetActive(visible);
            if (!visible || ghostRenderers == null) return;

            ghostMpb ??= new MaterialPropertyBlock();
            Color c = aligned
                ? new Color(0.25f, 0.90f, 0.52f, 0.36f)
                : new Color(0.95f, 0.76f, 0.30f, 0.20f);
            ghostMpb.SetColor(BaseColorId, c);
            ghostMpb.SetColor(ColorId, c);

            for (int i = 0; i < ghostRenderers.Length; i++)
            {
                if (ghostRenderers[i] != null) ghostRenderers[i].SetPropertyBlock(ghostMpb);
            }
        }

        public void SetClueHighlight(bool active)
        {
            if (clueRenderers == null) return;
            clueMpb ??= new MaterialPropertyBlock();
            clueMpb.SetColor(EmissionColorId, active ? new Color(0.95f, 0.84f, 0.38f) * 0.42f : Color.black);
            for (int i = 0; i < clueRenderers.Length; i++)
            {
                if (clueRenderers[i] != null)
                    clueRenderers[i].SetPropertyBlock(clueMpb);
            }
        }

        public void SetRegionHintVisible(bool visible)
        {
            if (regionHintRing != null)
                regionHintRing.SetActive(visible && !isSolved);
        }

        public bool IsPointInViewingRegion(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - localViewingCenter;
            Vector3 half = localViewingSize * 0.5f;
            return Mathf.Abs(local.x) <= half.x &&
                   Mathf.Abs(local.y) <= half.y &&
                   Mathf.Abs(local.z) <= half.z;
        }

        public AlignmentResult Evaluate(Camera cam, PhotoPrintData print, ViewfinderController vf, float rollDeg)
        {
            var res = new AlignmentResult();
            if (isSolved || cam == null || print == null || vf == null)
                return res;

            Vector3 camPos = cam.transform.position;
            Vector3 toAnchor = transform.position - camPos;
            float dist = toAnchor.magnitude;

            res.DistanceValid = dist <= maxViewDistance;
            res.InViewingRegion = IsPointInViewingRegion(camPos);

            Vector3 worldNormal = transform.TransformDirection(localApproachNormal.normalized);
            Vector3 fromAnchor = camPos - transform.position;
            res.AllowedSide = Vector3.Dot(fromAnchor.normalized, worldNormal) > 0.15f;
            res.FacingValid = dist > 0.01f && Vector3.Dot(cam.transform.forward, toAnchor / dist) >= minFacingDot;
            res.CorrectPrint = !print.isDecoy && string.Equals(print.printId, validPrintId, StringComparison.Ordinal);
            res.IsDecoyMismatch = print.isDecoy && string.Equals(print.targetStageId, stageId, StringComparison.Ordinal);

            if (!res.AllowedSide)
            {
                res.Whisper = "Approach from the front of the frame.";
                return res;
            }
            if (!res.DistanceValid || !res.InViewingRegion)
            {
                res.Whisper = dist > maxViewDistance ? "Move closer to the frame." : "Step in front of the landmarks.";
                return res;
            }
            if (!res.FacingValid)
            {
                res.Whisper = "Aim toward the landmarks.";
                return res;
            }

            if (landmarkTransforms == null || landmarkTransforms.Length < 3 ||
                print.landmarkUVs == null || print.landmarkUVs.Length != landmarkTransforms.Length)
            {
                res.Whisper = res.IsDecoyMismatch && !string.IsNullOrEmpty(print.decoyMismatchClue)
                    ? print.decoyMismatchClue
                    : "Wrong photograph for this spot.";
                return res;
            }

            float minDim = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));
            if (worldScreenCache == null || worldScreenCache.Length != landmarkTransforms.Length)
            {
                worldScreenCache = new Vector2[landmarkTransforms.Length];
                printScreenCache = new Vector2[landmarkTransforms.Length];
            }

            float sumSq = 0f;
            float maxErr = 0f;
            bool allOnScreen = true;
            bool anyOccluded = false;

            for (int i = 0; i < landmarkTransforms.Length; i++)
            {
                Transform lm = landmarkTransforms[i];
                if (lm == null) { allOnScreen = false; break; }

                Vector3 sp = cam.WorldToScreenPoint(lm.position);
                if (sp.z <= 0.05f || sp.x < 0f || sp.x > Screen.width || sp.y < 0f || sp.y > Screen.height)
                    allOnScreen = false;
                worldScreenCache[i] = new Vector2(sp.x, sp.y);
                printScreenCache[i] = vf.UvToScreenPoint(print.landmarkUVs[i], print.aspectRatio);

                float normDist = Vector2.Distance(worldScreenCache[i], printScreenCache[i]) / minDim;
                sumSq += normDist * normDist;
                if (normDist > maxErr) maxErr = normDist;

                if (IsLineOccluded(camPos, lm.position))
                    anyOccluded = true;
            }

            res.AllPointsOnScreen = allOnScreen;
            res.Occluded = anyOccluded;
            res.RmsError = Mathf.Sqrt(sumSq / landmarkTransforms.Length);
            res.WorstPointError = maxErr;

            float normScore = 1f - Mathf.Clamp01(res.RmsError / Mathf.Max(0.001f, rmsTolerance * 4f));
            res.Score01 = res.Occluded ? normScore * 0.35f : normScore;

            if (!allOnScreen)
            {
                res.Whisper = "Keep all landmarks inside view.";
                return res;
            }
            if (anyOccluded)
            {
                res.Whisper = "View of landmarks is obstructed.";
                return res;
            }
            if (res.IsDecoyMismatch)
            {
                res.Whisper = string.IsNullOrEmpty(print.decoyMismatchClue)
                    ? "Detail mismatch."
                    : print.decoyMismatchClue;
                return res;
            }
            if (!res.CorrectPrint)
            {
                res.Whisper = "Wrong photograph for this spot.";
                return res;
            }

            res.IsAligned = res.RmsError <= rmsTolerance &&
                            res.WorstPointError <= maxPointTolerance &&
                            Mathf.Abs(Mathf.DeltaAngle(0f, rollDeg)) <= 35f;

            if (res.IsAligned)
            {
                res.Score01 = 1f;
                return res;
            }

            res.Whisper = BuildDirectionalWhisper(rollDeg, worldScreenCache, printScreenCache);
            return res;
        }

        string BuildDirectionalWhisper(float rollDeg, Vector2[] worldPts, Vector2[] printPts)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(0f, rollDeg)) > maxRollDegrees)
                return rollDeg > 0f ? "Rotate photo CCW (Q)." : "Rotate photo CW (F).";

            Vector2 avgW = Vector2.zero;
            Vector2 avgP = Vector2.zero;
            for (int i = 0; i < worldPts.Length; i++)
            {
                avgW += worldPts[i];
                avgP += printPts[i];
            }
            avgW /= worldPts.Length;
            avgP /= printPts.Length;

            float spanW = 0f;
            float spanP = 0f;
            for (int i = 0; i < worldPts.Length; i++)
            {
                spanW += Vector2.Distance(worldPts[i], avgW);
                spanP += Vector2.Distance(printPts[i], avgP);
            }

            if (spanP > 1f && Mathf.Abs(spanW - spanP) / spanP > 0.14f)
                return spanW < spanP ? "Move slightly closer." : "Step slightly back.";

            Vector2 d = avgW - avgP;
            if (Mathf.Abs(d.x) >= Mathf.Abs(d.y))
                return d.x > 0f ? "Shift right." : "Shift left.";
            return d.y > 0f ? "Aim higher." : "Aim lower.";
        }

        bool IsLineOccluded(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.05f) return false;

            int count = Physics.RaycastNonAlloc(from, dir / dist, occlusionHitBuffer, dist - 0.12f, occlusionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = occlusionHitBuffer[i].collider;
                if (c == null || IsIgnoredCollider(c)) continue;
                if (Vector3.Distance(occlusionHitBuffer[i].point, to) <= 0.25f) continue;
                return true;
            }
            return false;
        }

        bool IsIgnoredCollider(Collider col)
        {
            if (ignoredOcclusionColliders != null)
            {
                for (int i = 0; i < ignoredOcclusionColliders.Length; i++)
                    if (ignoredOcclusionColliders[i] == col) return true;
            }
            if (blockerColliders != null)
            {
                for (int i = 0; i < blockerColliders.Length; i++)
                    if (blockerColliders[i] == col) return true;
            }
            return false;
        }

        public bool WouldIntersectPlayerOnSolve(Vector3 playerFeet, float radius, float height)
        {
            if (restoredRoot == null) return false;
            bool wasActive = restoredRoot.activeSelf;
            restoredRoot.SetActive(true);
            bool overlaps = CheckCapsuleOverlap(restoredColliders, playerFeet, radius, height);
            restoredRoot.SetActive(wasActive);
            return overlaps;
        }

        public bool CanSafeUndo(Vector3 playerFeet, float radius, float height)
        {
            if (!isSolved) return false;
            Vector3 worldNormal = transform.TransformDirection(localApproachNormal.normalized);
            if (Vector3.Dot((playerFeet - transform.position).normalized, worldNormal) <= 0.15f)
                return false;
            if (CheckCapsuleOverlap(restoredColliders, playerFeet, radius, height))
                return false;
            if (blockerRoot != null)
            {
                bool wasActive = blockerRoot.activeSelf;
                blockerRoot.SetActive(true);
                bool hitsBlocker = CheckCapsuleOverlap(blockerColliders, playerFeet, radius, height);
                blockerRoot.SetActive(wasActive);
                if (hitsBlocker) return false;
            }
            return true;
        }

        bool CheckCapsuleOverlap(Collider[] cols, Vector3 feet, float radius, float height)
        {
            if (cols == null || cols.Length == 0) return false;
            Vector3 p0 = feet + Vector3.up * (radius + 0.05f);
            Vector3 p1 = feet + Vector3.up * Mathf.Max(radius + 0.1f, height - radius - 0.05f);
            int count = Physics.OverlapCapsuleNonAlloc(p0, p1, Mathf.Max(0.15f, radius - 0.05f), overlapColliderBuffer, 1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < cols.Length; j++)
                    if (overlapColliderBuffer[i] == cols[j]) return true;
            }
            return false;
        }
    }
}
