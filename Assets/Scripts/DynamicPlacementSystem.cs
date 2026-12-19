using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Trapped.Gameplay
{
    public struct DynamicPlacementQuery
    {
        public bool HasTarget;
        public bool IsValid;
        public AnchorKind Kind;
        public string PrintId;
        public string TargetStageId;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 SurfaceNormal;
        public float SpanLength;
        public float Height;
        public float Width;
        public float FloorBaseY;
        public Vector3 BridgeStart;
        public Vector3 BridgeEnd;
        public BoxCollider TargetWallCollider;
        public Transform TargetWallTransform;
        public Vector3 OpeningCenterWorld;
        public float OpeningWidth;
        public float OpeningHeight;
        public string Reason;
    }

    public class DynamicPlacementRecord
    {
        public string StageId;
        public string PrintId;
        public AnchorKind Kind;
        public GameObject SpawnedRoot;
        public GameObject DisabledOriginalObject;
        public LadderInteractable SpawnedLadder;
        public Vector3 PlacementPosition;
        public Quaternion PlacementRotation;
        public Vector3 BridgeStart;
        public Vector3 BridgeEnd;
        public float Width;
        public float Height;
        public float SpanLength;
        public Vector3 SafeRecoveryPosition;
        public Quaternion SafeRecoveryRotation;
    }

    [Serializable]
    public struct DynamicPlacementSnapshot
    {
        public string StageId;
        public string PrintId;
        public AnchorKind Kind;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 BridgeStart;
        public Vector3 BridgeEnd;
        public float Width;
        public float Height;
        public float SpanLength;
        public string DisabledObjectPath;
        public GameObject DisabledObjectRef;
        public Vector3 SafeRecoveryPosition;
        public Quaternion SafeRecoveryRotation;
    }

    public class DynamicPlacementSystem : MonoBehaviour
    {
        [Header("Placement Settings")]
        public float maxPlacementDistance = 12f;
        public float minPlacementDistance = 1.2f;
        public float doorWidth = 2.6f;
        public float doorHeight = 3.2f;
        public float stairsWidth = 3.0f;
        public float stairsRise = 3.0f;
        public float stairsRun = 5.8f;
        public int stairsStepCount = 12;
        public float ladderWidth = 1.25f;
        public float ladderHeight = 3.4f;
        public float bridgeWidth = 2.8f;
        public float bridgeMinSpan = 1.8f;
        public float bridgeMaxSpan = 9.0f;
        public LayerMask environmentMask = 1;

        const float PlayableHalfX = 44.5f;
        const float PlayableMinZ = -44.8f;
        const float PlayableMaxZ = 44.8f;
        const float EntranceMinZ = -49.5f;
        const float EntranceHalfX = 4.6f;
        const float PerimeterWallEps = 0.9f;

        readonly List<DynamicPlacementRecord> records = new List<DynamicPlacementRecord>();
        readonly List<LadderInteractable> dynamicLadders = new List<LadderInteractable>();
        readonly Collider[] overlapBuf = new Collider[24];
        readonly RaycastHit[] rayBuf = new RaycastHit[24];

        Transform placedContainer;
        GameObject previewRoot;
        AnchorKind previewKind = (AnchorKind)(-1);
        float previewBuiltSpan = -1f;
        Renderer[] previewRenderers;
        Material previewMaterial;
        MaterialPropertyBlock previewMpb;
        Material defaultRestoredMaterial;
        GameObject exitLockedBarrierRef;
        PhotoAnchorStation[] stationsRef;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public IReadOnlyList<DynamicPlacementRecord> Records => records;
        public IReadOnlyList<LadderInteractable> DynamicLadders => dynamicLadders;

        public void Initialize(PhotoAnchorStation[] stations, GameObject exitLockedBarrier)
        {
            stationsRef = stations;
            exitLockedBarrierRef = exitLockedBarrier;

            if (placedContainer == null)
            {
                Transform existing = transform.Find("DynamicPlacedStructures");
                if (existing != null) placedContainer = existing;
                else
                {
                    var go = new GameObject("DynamicPlacedStructures");
                    go.transform.SetParent(transform, false);
                    placedContainer = go.transform;
                }
            }

            if (defaultRestoredMaterial == null && stations != null)
            {
                for (int i = 0; i < stations.Length; i++)
                {
                    var st = stations[i];
                    if (st == null || st.restoredRoot == null) continue;
                    var r = st.restoredRoot.GetComponentInChildren<Renderer>(true);
                    if (r != null && r.sharedMaterial != null)
                    {
                        defaultRestoredMaterial = r.sharedMaterial;
                        break;
                    }
                }
            }

            if (previewMaterial == null)
                CreatePreviewMaterial(stations);

            previewMpb ??= new MaterialPropertyBlock();
        }

        void CreatePreviewMaterial(PhotoAnchorStation[] stations)
        {
            Material sourceGhost = null;
            if (stations != null)
            {
                for (int i = 0; i < stations.Length; i++)
                {
                    var st = stations[i];
                    if (st == null || st.ghostPreviewRoot == null) continue;
                    var r = st.ghostPreviewRoot.GetComponentInChildren<Renderer>(true);
                    if (r != null && r.sharedMaterial != null)
                    {
                        sourceGhost = r.sharedMaterial;
                        break;
                    }
                }
            }

            if (sourceGhost != null)
            {
                previewMaterial = new Material(sourceGhost);
            }
            else
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                previewMaterial = new Material(sh);
                previewMaterial.SetFloat("_Surface", 1f);
                previewMaterial.renderQueue = 3000;
            }
        }

        void OnDestroy()
        {
            if (previewMaterial != null) Destroy(previewMaterial);
            if (previewRoot != null) Destroy(previewRoot);
        }

        public bool ResolvePrintKind(PhotoPrintData print, out AnchorKind kind)
        {
            kind = AnchorKind.EntranceDoor;
            if (print == null || stationsRef == null) return false;
            for (int i = 0; i < stationsRef.Length; i++)
            {
                var st = stationsRef[i];
                if (st == null) continue;
                if (string.Equals(st.stageId, print.targetStageId, StringComparison.Ordinal))
                {
                    kind = st.anchorKind;
                    return true;
                }
            }
            return false;
        }

        public DynamicPlacementQuery Evaluate(
            Camera cam,
            PhotoPrintData print,
            float yawOffsetDeg,
            Vector3 playerFeet,
            float playerRadius,
            float playerHeight,
            bool allMandatorySolved)
        {
            var q = new DynamicPlacementQuery();
            if (cam == null || print == null) return q;

            q.PrintId = print.printId;
            q.TargetStageId = print.targetStageId;

            if (!ResolvePrintKind(print, out q.Kind))
            {
                q.Reason = "Unknown photograph type.";
                return q;
            }

            if (print.isDecoy)
            {
                q.Reason = !string.IsNullOrEmpty(print.decoyMismatchClue)
                    ? print.decoyMismatchClue
                    : "Detail mismatch in photograph.";
                return q;
            }

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            bool hitEnv = RaycastEnvironment(ray, maxPlacementDistance, out RaycastHit hit);

            switch (q.Kind)
            {
                case AnchorKind.EntranceDoor:
                case AnchorKind.NotchedGate:
                case AnchorKind.MirrorAlcove:
                    EvaluateDoorPlacement(ref q, hitEnv, hit, playerFeet, playerRadius, playerHeight, allMandatorySolved);
                    break;
                case AnchorKind.Stairs:
                    EvaluateStairsPlacement(ref q, cam, hitEnv, hit, yawOffsetDeg, playerFeet, playerRadius, playerHeight);
                    break;
                case AnchorKind.Ladder:
                    EvaluateLadderPlacement(ref q, hitEnv, hit, playerFeet, playerRadius, playerHeight);
                    break;
                case AnchorKind.Bridge:
                    EvaluateBridgePlacement(ref q, cam, hitEnv, hit, yawOffsetDeg, playerFeet, playerRadius, playerHeight);
                    break;
            }

            return q;
        }

        void EvaluateDoorPlacement(
            ref DynamicPlacementQuery q,
            bool hitEnv,
            RaycastHit hit,
            Vector3 playerFeet,
            float playerRadius,
            float playerHeight,
            bool allMandatorySolved)
        {
            q.Width = doorWidth;
            q.Height = doorHeight;
            q.OpeningWidth = doorWidth;
            q.OpeningHeight = doorHeight;

            if (!hitEnv)
            {
                q.Reason = "Aim at a suitable wall.";
                return;
            }

            if (Mathf.Abs(hit.normal.y) > 0.25f)
            {
                q.HasTarget = true;
                q.Position = hit.point;
                q.Rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
                q.Reason = "Door photographs require a vertical wall.";
                return;
            }

            BoxCollider wallCol = hit.collider as BoxCollider;
            q.HasTarget = true;
            q.SurfaceNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            q.Rotation = Quaternion.LookRotation(q.SurfaceNormal, Vector3.up);
            q.Position = hit.point;

            if (wallCol == null || wallCol.transform == null)
            {
                q.Reason = "Surface cannot hold a doorway.";
                return;
            }

            if (IsProtectedWall(wallCol.transform))
            {
                q.Reason = "This boundary cannot be opened.";
                return;
            }

            Bounds wb = wallCol.bounds;
            bool wallAlongX = wb.size.x >= wb.size.z;
            float wallThick = wallAlongX ? wb.size.z : wb.size.x;
            if (wallThick > 2.0f || wallThick < 0.08f)
            {
                q.Reason = "Wall thickness is unsuitable.";
                return;
            }

            float wallSpan = wallAlongX ? wb.size.x : wb.size.z;
            if (wallSpan < doorWidth + 0.05f && !IsGateBlocker(wallCol.transform))
            {
                q.Reason = "Wall is too narrow for a doorway.";
                return;
            }

            float actualWidth = Mathf.Min(doorWidth, Mathf.Max(1.6f, wallSpan - 0.1f));
            float minU = (wallAlongX ? wb.min.x : wb.min.z) + actualWidth * 0.5f + 0.08f;
            float maxU = (wallAlongX ? wb.max.x : wb.max.z) - actualWidth * 0.5f - 0.08f;
            float targetU = wallAlongX ? hit.point.x : hit.point.z;
            if (minU > maxU) targetU = wallAlongX ? wb.center.x : wb.center.z;
            else targetU = Mathf.Clamp(targetU, minU, maxU);

            float wallPlaneCoord = wallAlongX ? wb.center.z : wb.center.x;
            Vector3 frontProbe = wallAlongX
                ? new Vector3(targetU, hit.point.y, wallPlaneCoord) + q.SurfaceNormal * (wallThick * 0.5f + 0.65f)
                : new Vector3(wallPlaneCoord, hit.point.y, targetU) + q.SurfaceNormal * (wallThick * 0.5f + 0.65f);

            float floorY = SampleFloorY(frontProbe + Vector3.up * 1.2f, 4.5f, out bool foundFrontFloor);
            if (!foundFrontFloor) floorY = playerFeet.y;

            float openingBaseY = Mathf.Clamp(floorY, wb.min.y, wb.max.y - doorHeight - 0.05f);
            if (wb.max.y - openingBaseY < doorHeight)
            {
                q.Reason = "Wall is too short for a doorway.";
                return;
            }

            Vector3 openingCenter = wallAlongX
                ? new Vector3(targetU, openingBaseY + doorHeight * 0.5f, wallPlaneCoord)
                : new Vector3(wallPlaneCoord, openingBaseY + doorHeight * 0.5f, targetU);

            q.OpeningCenterWorld = openingCenter;
            q.OpeningWidth = actualWidth;
            q.OpeningHeight = doorHeight;
            q.Width = actualWidth;
            q.Position = new Vector3(openingCenter.x, openingBaseY, openingCenter.z);
            q.FloorBaseY = openingBaseY;
            q.TargetWallCollider = wallCol;
            q.TargetWallTransform = wallCol.transform;

            // Block opening outer perimeter walls (except A0 entrance opening into the maze).
            if (IsOuterPerimeterWall(wb, wallCol.transform))
            {
                q.Reason = "Cannot open outer maze perimeter.";
                return;
            }

            // Prevent opening directly into locked exit chamber before all 5 mandatory photos are placed.
            Vector3 farProbe = openingCenter - q.SurfaceNormal * (wallThick * 0.5f + 0.9f);
            Vector3 farLocal = transform.InverseTransformPoint(farProbe);
            if (!allMandatorySolved && farLocal.z > 44.6f && Mathf.Abs(farLocal.x) < 4.5f)
            {
                q.Reason = "Exit chamber remains sealed.";
                return;
            }

            if (!IsInsidePlayableInterior(farProbe, wallCol.transform))
            {
                q.Reason = "No playable space behind this wall.";
                return;
            }

            // Verify walkable floor immediately behind the wall and no wall blocking exit side.
            Vector3 backFloorProbeOrigin = new Vector3(farProbe.x, openingBaseY + 1.2f, farProbe.z);
            float backFloorY = SampleFloorY(backFloorProbeOrigin, 2.8f, out bool foundBackFloor);
            if (!foundBackFloor || Mathf.Abs(backFloorY - openingBaseY) > 1.2f)
            {
                q.Reason = "No walkable floor behind this wall.";
                return;
            }

            Vector3 backFeet = new Vector3(farProbe.x, backFloorY, farProbe.z);
            if (CheckPlayerCapsuleBlocked(backFeet, playerRadius * 0.85f, playerHeight, wallCol.transform))
            {
                q.Reason = "Space behind this wall is obstructed.";
                return;
            }

            if (WouldOverlapPlayer(openingCenter, q.Rotation, new Vector3(actualWidth * 0.5f, doorHeight * 0.5f, wallThick * 0.5f + 0.25f), playerFeet, playerRadius, playerHeight))
            {
                q.Reason = "Step back slightly to place the doorway.";
                return;
            }

            q.IsValid = true;
            q.Reason = "";
        }

        void EvaluateStairsPlacement(
            ref DynamicPlacementQuery q,
            Camera cam,
            bool hitEnv,
            RaycastHit hit,
            float yawOffsetDeg,
            Vector3 playerFeet,
            float playerRadius,
            float playerHeight)
        {
            q.Width = stairsWidth;
            q.Height = stairsRise;
            q.SpanLength = stairsRun;

            if (!hitEnv)
            {
                q.Reason = "Aim at a flat floor surface.";
                return;
            }

            q.HasTarget = true;
            q.Position = hit.point;
            q.FloorBaseY = hit.point.y;
            q.SurfaceNormal = hit.normal;

            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            q.Rotation = Quaternion.AngleAxis(yawOffsetDeg, Vector3.up) * Quaternion.LookRotation(fwd, Vector3.up);

            if (hit.normal.y < 0.78f)
            {
                q.Reason = "Staircase photographs require a floor.";
                return;
            }

            if (!IsInsidePlayableInterior(hit.point, null))
            {
                q.Reason = "Outside playable maze bounds.";
                return;
            }

            Vector3 dir = q.Rotation * Vector3.forward;
            Vector3 topEnd = hit.point + dir * stairsRun + Vector3.up * stairsRise;
            if (!IsInsidePlayableInterior(topEnd, null))
            {
                q.Reason = "Staircase extends outside maze bounds.";
                return;
            }

            // Check clearance along the stair volume above ground level.
            Vector3 midCenter = hit.point + dir * (stairsRun * 0.5f) + Vector3.up * (stairsRise * 0.5f + 0.55f);
            Vector3 halfExtents = new Vector3(stairsWidth * 0.44f, 0.85f, stairsRun * 0.44f);
            if (IsVolumeObstructed(midCenter, halfExtents, q.Rotation, null))
            {
                q.Reason = "Not enough clearance for stairs here.";
                return;
            }

            // Check top landing clearance.
            Vector3 topFeet = hit.point + dir * (stairsRun + 0.55f) + Vector3.up * stairsRise;
            if (CheckPlayerCapsuleBlocked(topFeet, playerRadius * 0.85f, playerHeight, null))
            {
                q.Reason = "Upper landing is obstructed.";
                return;
            }

            if (WouldOverlapPlayer(
                hit.point + dir * (stairsRun * 0.5f) + Vector3.up * (stairsRise * 0.5f),
                q.Rotation,
                new Vector3(stairsWidth * 0.5f, stairsRise * 0.5f, stairsRun * 0.5f),
                playerFeet,
                playerRadius,
                playerHeight))
            {
                q.Reason = "Step back slightly to place stairs.";
                return;
            }

            q.IsValid = true;
            q.Reason = "";
        }

        void EvaluateLadderPlacement(
            ref DynamicPlacementQuery q,
            bool hitEnv,
            RaycastHit hit,
            Vector3 playerFeet,
            float playerRadius,
            float playerHeight)
        {
            q.Width = ladderWidth;
            q.Height = ladderHeight;

            if (!hitEnv)
            {
                q.Reason = "Aim at a vertical wall or ledge.";
                return;
            }

            q.HasTarget = true;
            q.SurfaceNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
            if (q.SurfaceNormal.sqrMagnitude < 0.01f) q.SurfaceNormal = Vector3.forward;
            q.SurfaceNormal.Normalize();
            q.Rotation = Quaternion.LookRotation(q.SurfaceNormal, Vector3.up);
            q.Position = hit.point + q.SurfaceNormal * 0.22f;

            if (Mathf.Abs(hit.normal.y) > 0.25f)
            {
                q.Reason = "Ladder photographs require a vertical wall.";
                return;
            }

            if (hit.collider != null && IsProtectedWall(hit.collider.transform))
            {
                q.Reason = "Cannot attach a ladder to this surface.";
                return;
            }

            // Snap ladder base to floor on the player's side.
            Vector3 frontProbe = hit.point + q.SurfaceNormal * 0.65f;
            float baseY = SampleFloorY(frontProbe + Vector3.up * 1.0f, 5.0f, out bool foundBase);
            if (!foundBase)
            {
                q.Reason = "No solid floor under this ladder.";
                return;
            }

            Vector3 ladderBase = new Vector3(hit.point.x + q.SurfaceNormal.x * 0.22f, baseY, hit.point.z + q.SurfaceNormal.z * 0.22f);
            q.Position = ladderBase;
            q.FloorBaseY = baseY;

            // Check climbing shaft clearance.
            Vector3 shaftCenter = ladderBase + q.SurfaceNormal * 0.55f + Vector3.up * (ladderHeight * 0.5f + 0.1f);
            if (IsVolumeObstructed(shaftCenter, new Vector3(ladderWidth * 0.45f, ladderHeight * 0.44f, 0.35f), q.Rotation, null))
            {
                q.Reason = "Climbing path is obstructed.";
                return;
            }

            // Verify a safe upper landing behind the top edge.
            Vector3 overTopProbe = new Vector3(hit.point.x, baseY + ladderHeight + 1.0f, hit.point.z) - q.SurfaceNormal * 1.05f;
            float topFloorY = SampleFloorY(overTopProbe, 1.8f, out bool foundTopFloor);
            if (!foundTopFloor || topFloorY < baseY + 1.6f)
            {
                q.Reason = "No safe upper landing above this wall.";
                return;
            }

            if (!IsInsidePlayableInterior(new Vector3(overTopProbe.x, topFloorY, overTopProbe.z), null))
            {
                q.Reason = "Upper landing is outside the maze.";
                return;
            }

            Vector3 topFeet = new Vector3(overTopProbe.x, topFloorY, overTopProbe.z);
            if (CheckPlayerCapsuleBlocked(topFeet, playerRadius * 0.85f, playerHeight, null))
            {
                q.Reason = "Upper dismount space is blocked.";
                return;
            }

            q.IsValid = true;
            q.Reason = "";
        }

        void EvaluateBridgePlacement(
            ref DynamicPlacementQuery q,
            Camera cam,
            bool hitEnv,
            RaycastHit hit,
            float yawOffsetDeg,
            Vector3 playerFeet,
            float playerRadius,
            float playerHeight)
        {
            q.Width = bridgeWidth;

            Vector3 dir = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();
            dir = Quaternion.AngleAxis(yawOffsetDeg, Vector3.up) * dir;
            q.Rotation = Quaternion.LookRotation(dir, Vector3.up);

            Vector3 startSurface = playerFeet;
            bool hasNearSupport = false;
            if (hitEnv && hit.normal.y > 0.72f)
            {
                startSurface = hit.point;
                hasNearSupport = true;
            }
            else if (hitEnv)
            {
                // Snap back slightly onto the edge on the player's side.
                float ny = SampleFloorY(hit.point + Vector3.up * 0.9f - dir * 0.4f, 3.0f, out hasNearSupport);
                if (hasNearSupport) startSurface = new Vector3(hit.point.x - dir.x * 0.4f, ny, hit.point.z - dir.z * 0.4f);
            }
            else
            {
                float ny = SampleFloorY(playerFeet + dir * 1.1f + Vector3.up * 0.8f, 2.5f, out hasNearSupport);
                if (hasNearSupport) startSurface = new Vector3(playerFeet.x + dir.x * 1.1f, ny, playerFeet.z + dir.z * 1.1f);
            }

            q.HasTarget = hasNearSupport;
            q.Position = startSurface;
            q.SpanLength = 5.4f;
            q.BridgeStart = startSurface;
            q.BridgeEnd = startSurface + dir * q.SpanLength;

            if (!hasNearSupport)
            {
                q.Reason = "Aim near a gap edge to span a bridge.";
                return;
            }

            // Probe forward to locate the actual edge where near support ends and opposite support begins.
            bool foundGap = false;
            bool foundFar = false;
            Vector3 edgeStart = startSurface;
            Vector3 edgeEnd = startSurface;
            float baseY = startSurface.y;

            for (float d = 0.25f; d <= bridgeMaxSpan + 0.5f; d += 0.35f)
            {
                Vector3 sampleTop = new Vector3(startSurface.x + dir.x * d, baseY + 1.0f, startSurface.z + dir.z * d);
                float sy = SampleFloorY(sampleTop, 2.2f, out bool hasFloor);
                bool sameLevel = hasFloor && Mathf.Abs(sy - baseY) <= 0.65f;

                if (!foundGap)
                {
                    if (!sameLevel)
                    {
                        foundGap = true;
                        edgeStart = new Vector3(startSurface.x + dir.x * Mathf.Max(0f, d - 0.35f), baseY, startSurface.z + dir.z * Mathf.Max(0f, d - 0.35f));
                    }
                }
                else
                {
                    if (sameLevel)
                    {
                        foundFar = true;
                        edgeEnd = new Vector3(startSurface.x + dir.x * d, sy, startSurface.z + dir.z * d);
                        break;
                    }
                }
            }

            if (!foundGap)
            {
                q.Reason = "No gap detected ahead.";
                return;
            }
            if (!foundFar)
            {
                q.Reason = "No supporting surface across the gap.";
                return;
            }

            float span = Vector3.Distance(edgeStart, edgeEnd);
            if (span < bridgeMinSpan || span > bridgeMaxSpan)
            {
                q.Reason = span < bridgeMinSpan ? "Gap is too narrow for a bridge." : "Gap is too wide for this bridge.";
                return;
            }

            Vector3 mid = (edgeStart + edgeEnd) * 0.5f;
            q.BridgeStart = edgeStart - dir * 0.35f;
            q.BridgeEnd = edgeEnd + dir * 0.35f;
            q.SpanLength = Vector3.Distance(q.BridgeStart, q.BridgeEnd);
            q.Position = mid;

            if (!IsInsidePlayableInterior(edgeStart, null) || !IsInsidePlayableInterior(edgeEnd, null))
            {
                q.Reason = "Bridge endpoints must stay inside the maze.";
                return;
            }

            if (IsVolumeObstructed(mid + Vector3.up * 1.1f, new Vector3(bridgeWidth * 0.42f, 0.7f, span * 0.38f), q.Rotation, null))
            {
                q.Reason = "Bridge path is blocked by geometry.";
                return;
            }

            q.IsValid = true;
            q.Reason = "";
        }

        public void UpdatePreview(DynamicPlacementQuery q, bool show)
        {
            if (!show || !q.HasTarget)
            {
                if (previewRoot != null) previewRoot.SetActive(false);
                return;
            }

            bool rebuild = previewRoot == null || previewKind != q.Kind;
            if (q.Kind == AnchorKind.Bridge && Mathf.Abs(previewBuiltSpan - q.SpanLength) > 0.2f)
                rebuild = true;

            if (rebuild)
                RebuildPreview(q);

            previewRoot.SetActive(true);
            if (q.Kind == AnchorKind.Bridge)
            {
                previewRoot.transform.position = (q.BridgeStart + q.BridgeEnd) * 0.5f;
                previewRoot.transform.rotation = q.Rotation;
            }
            else if (q.Kind == AnchorKind.EntranceDoor || q.Kind == AnchorKind.NotchedGate || q.Kind == AnchorKind.MirrorAlcove)
            {
                previewRoot.transform.position = new Vector3(q.Position.x, q.Position.y + q.OpeningHeight * 0.5f, q.Position.z);
                previewRoot.transform.rotation = q.Rotation;
            }
            else
            {
                previewRoot.transform.position = q.Position;
                previewRoot.transform.rotation = q.Rotation;
            }

            Color col = q.IsValid
                ? new Color(0.22f, 0.92f, 0.50f, 0.38f)
                : new Color(0.95f, 0.34f, 0.28f, 0.32f);
            previewMpb.SetColor(BaseColorId, col);
            previewMpb.SetColor(ColorId, col);
            if (previewRenderers != null)
            {
                for (int i = 0; i < previewRenderers.Length; i++)
                    if (previewRenderers[i] != null) previewRenderers[i].SetPropertyBlock(previewMpb);
            }
        }

        public void HidePreview()
        {
            if (previewRoot != null) previewRoot.SetActive(false);
        }

        void RebuildPreview(DynamicPlacementQuery q)
        {
            if (previewRoot != null) Destroy(previewRoot);
            previewRoot = new GameObject("DynamicPlacementPreview");
            previewRoot.transform.SetParent(transform, false);
            previewKind = q.Kind;
            previewBuiltSpan = q.SpanLength;

            switch (q.Kind)
            {
                case AnchorKind.EntranceDoor:
                case AnchorKind.NotchedGate:
                case AnchorKind.MirrorAlcove:
                {
                    float w = Mathf.Max(1.6f, q.OpeningWidth);
                    float h = Mathf.Max(2.2f, q.OpeningHeight);
                    CreatePreviewBox(previewRoot.transform, Vector3.zero, new Vector3(w, h, 0.85f));
                    CreatePreviewBox(previewRoot.transform, new Vector3(-w * 0.5f - 0.08f, 0f, 0f), new Vector3(0.16f, h + 0.16f, 0.92f));
                    CreatePreviewBox(previewRoot.transform, new Vector3(w * 0.5f + 0.08f, 0f, 0f), new Vector3(0.16f, h + 0.16f, 0.92f));
                    CreatePreviewBox(previewRoot.transform, new Vector3(0f, h * 0.5f + 0.08f, 0f), new Vector3(w + 0.32f, 0.16f, 0.92f));
                    break;
                }
                case AnchorKind.Stairs:
                {
                    float stepH = stairsRise / stairsStepCount;
                    float stepD = stairsRun / stairsStepCount;
                    for (int i = 0; i < stairsStepCount; i++)
                    {
                        float h = stepH * (i + 1);
                        CreatePreviewBox(
                            previewRoot.transform,
                            new Vector3(0f, h * 0.5f, stepD * (i + 0.5f)),
                            new Vector3(stairsWidth, h, stepD + 0.02f));
                    }
                    break;
                }
                case AnchorKind.Ladder:
                {
                    CreatePreviewBox(previewRoot.transform, new Vector3(-ladderWidth * 0.45f, ladderHeight * 0.5f, 0f), new Vector3(0.10f, ladderHeight, 0.10f));
                    CreatePreviewBox(previewRoot.transform, new Vector3(ladderWidth * 0.45f, ladderHeight * 0.5f, 0f), new Vector3(0.10f, ladderHeight, 0.10f));
                    int rungs = 8;
                    for (int i = 1; i <= rungs; i++)
                    {
                        float y = ladderHeight * (i / (float)(rungs + 1));
                        CreatePreviewBox(previewRoot.transform, new Vector3(0f, y, 0f), new Vector3(ladderWidth, 0.07f, 0.07f));
                    }
                    break;
                }
                case AnchorKind.Bridge:
                {
                    float span = Mathf.Max(1.0f, q.SpanLength);
                    CreatePreviewBox(previewRoot.transform, new Vector3(0f, -0.15f, 0f), new Vector3(bridgeWidth, 0.30f, span));
                    CreatePreviewBox(previewRoot.transform, new Vector3(-bridgeWidth * 0.5f + 0.08f, 0.38f, 0f), new Vector3(0.12f, 0.75f, span));
                    CreatePreviewBox(previewRoot.transform, new Vector3(bridgeWidth * 0.5f - 0.08f, 0.38f, 0f), new Vector3(0.12f, 0.75f, span));
                    break;
                }
            }

            previewRenderers = previewRoot.GetComponentsInChildren<Renderer>(true);
        }

        void CreatePreviewBox(Transform parent, Vector3 localPos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = previewMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public DynamicPlacementRecord Place(DynamicPlacementQuery q, Vector3 playerFeet, Quaternion playerRot, bool animate = true)
        {
            var rec = new DynamicPlacementRecord
            {
                StageId = q.TargetStageId,
                PrintId = q.PrintId,
                Kind = q.Kind,
                PlacementPosition = q.Position,
                PlacementRotation = q.Rotation,
                BridgeStart = q.BridgeStart,
                BridgeEnd = q.BridgeEnd,
                Width = q.Width,
                Height = q.Height,
                SpanLength = q.SpanLength,
                SafeRecoveryPosition = playerFeet,
                SafeRecoveryRotation = playerRot
            };

            GameObject root = new GameObject($"Placed_{q.PrintId}_{records.Count}");
            root.transform.SetParent(placedContainer, true);
            rec.SpawnedRoot = root;

            if (q.Kind == AnchorKind.EntranceDoor || q.Kind == AnchorKind.NotchedGate || q.Kind == AnchorKind.MirrorAlcove)
            {
                BuildSplitDoorway(q, rec, root);
                if (animate && Application.isPlaying)
                    StartCoroutine(AnimateScaleIn(root.transform.Find("DoorFrame"), 0.35f));
            }
            else if (q.Kind == AnchorKind.Stairs)
            {
                BuildStairs(q, root, animate);
            }
            else if (q.Kind == AnchorKind.Ladder)
            {
                BuildLadder(q, rec, root, animate);
            }
            else if (q.Kind == AnchorKind.Bridge)
            {
                BuildBridge(q, root, animate);
            }

            records.Add(rec);
            Physics.SyncTransforms();
            return rec;
        }

        void BuildSplitDoorway(DynamicPlacementQuery q, DynamicPlacementRecord rec, GameObject root)
        {
            BoxCollider wallCol = q.TargetWallCollider;
            if (wallCol == null) return;

            Bounds wb = wallCol.bounds;
            var origRenderer = wallCol.GetComponent<Renderer>();
            Material wallMat = origRenderer != null && origRenderer.sharedMaterial != null
                ? origRenderer.sharedMaterial
                : defaultRestoredMaterial;
            int wallLayer = wallCol.gameObject.layer;

            bool wallAlongX = wb.size.x >= wb.size.z;
            float wallThick = wallAlongX ? wb.size.z : wb.size.x;
            float openMinY = q.OpeningCenterWorld.y - q.OpeningHeight * 0.5f;
            float openMaxY = q.OpeningCenterWorld.y + q.OpeningHeight * 0.5f;
            float openMinU = (wallAlongX ? q.OpeningCenterWorld.x : q.OpeningCenterWorld.z) - q.OpeningWidth * 0.5f;
            float openMaxU = (wallAlongX ? q.OpeningCenterWorld.x : q.OpeningCenterWorld.z) + q.OpeningWidth * 0.5f;
            float wMinU = wallAlongX ? wb.min.x : wb.min.z;
            float wMaxU = wallAlongX ? wb.max.x : wb.max.z;
            float fixedCoord = wallAlongX ? wb.center.z : wb.center.x;

            // Keep original intact so Undo / Checkpoint Restore reverses cleanly with zero data loss.
            rec.DisabledOriginalObject = wallCol.gameObject;
            wallCol.gameObject.SetActive(false);

            float wallHeight = wb.max.y - wb.min.y;
            float wallMidY = (wb.min.y + wb.max.y) * 0.5f;

            // Left segment
            float leftSpan = openMinU - wMinU;
            if (leftSpan > 0.05f)
            {
                float uCenter = wMinU + leftSpan * 0.5f;
                SpawnWallPiece(root.transform, "WallSeg_Left", wallAlongX, uCenter, wallMidY, fixedCoord, leftSpan, wallHeight, wallThick, wallMat, wallLayer);
            }

            // Right segment
            float rightSpan = wMaxU - openMaxU;
            if (rightSpan > 0.05f)
            {
                float uCenter = openMaxU + rightSpan * 0.5f;
                SpawnWallPiece(root.transform, "WallSeg_Right", wallAlongX, uCenter, wallMidY, fixedCoord, rightSpan, wallHeight, wallThick, wallMat, wallLayer);
            }

            // Top lintel segment
            float topH = wb.max.y - openMaxY;
            if (topH > 0.05f)
            {
                float uCenter = (openMinU + openMaxU) * 0.5f;
                SpawnWallPiece(root.transform, "WallSeg_Top", wallAlongX, uCenter, openMaxY + topH * 0.5f, fixedCoord, q.OpeningWidth, topH, wallThick, wallMat, wallLayer);
            }

            // Bottom sill segment (for upper-floor openings)
            float botH = openMinY - wb.min.y;
            if (botH > 0.05f)
            {
                float uCenter = (openMinU + openMaxU) * 0.5f;
                SpawnWallPiece(root.transform, "WallSeg_Bottom", wallAlongX, uCenter, wb.min.y + botH * 0.5f, fixedCoord, q.OpeningWidth, botH, wallThick, wallMat, wallLayer);
            }

            // Decorative frame around the localized doorway
            var frame = new GameObject("DoorFrame");
            frame.transform.SetParent(root.transform, false);
            frame.transform.position = q.OpeningCenterWorld;
            frame.transform.rotation = q.Rotation;

            float fw = q.OpeningWidth;
            float fh = q.OpeningHeight;
            float fDepth = wallThick + 0.14f;
            Material frameMat = GetStationMaterial(q.TargetStageId) ?? defaultRestoredMaterial;
            SpawnSolidBox(frame.transform, "Jamb_L", new Vector3(-fw * 0.5f - 0.06f, 0f, 0f), new Vector3(0.14f, fh + 0.14f, fDepth), frameMat, false);
            SpawnSolidBox(frame.transform, "Jamb_R", new Vector3(fw * 0.5f + 0.06f, 0f, 0f), new Vector3(0.14f, fh + 0.14f, fDepth), frameMat, false);
            SpawnSolidBox(frame.transform, "Header", new Vector3(0f, fh * 0.5f + 0.06f, 0f), new Vector3(fw + 0.28f, 0.16f, fDepth), frameMat, false);
        }

        void SpawnWallPiece(
            Transform parent, string name, bool alongX,
            float uCenter, float yCenter, float fixedCoord,
            float uSpan, float ySpan, float thick,
            Material mat, int layer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, true);
            go.transform.position = alongX
                ? new Vector3(uCenter, yCenter, fixedCoord)
                : new Vector3(fixedCoord, yCenter, uCenter);
            go.transform.localScale = alongX
                ? new Vector3(uSpan, ySpan, thick)
                : new Vector3(thick, ySpan, uSpan);
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        void BuildStairs(DynamicPlacementQuery q, GameObject root, bool animate)
        {
            root.transform.position = q.Position;
            root.transform.rotation = q.Rotation;

            Material mat = GetStationMaterial(q.TargetStageId) ?? defaultRestoredMaterial;
            float stepH = stairsRise / stairsStepCount;
            float stepD = stairsRun / stairsStepCount;
            var parts = new Transform[stairsStepCount];
            var targetScales = new Vector3[stairsStepCount];

            for (int i = 0; i < stairsStepCount; i++)
            {
                float h = stepH * (i + 1);
                var scale = new Vector3(stairsWidth, h, stepD + 0.02f);
                var go = SpawnSolidBox(root.transform, $"Step_{i + 1}", new Vector3(0f, h * 0.5f, stepD * (i + 0.5f)), scale, mat, true);
                parts[i] = go.transform;
                targetScales[i] = scale;
            }

            if (animate && Application.isPlaying)
                StartCoroutine(AnimateStepsRoutine(parts, targetScales));
        }

        void BuildBridge(DynamicPlacementQuery q, GameObject root, bool animate)
        {
            Vector3 mid = (q.BridgeStart + q.BridgeEnd) * 0.5f;
            float span = Mathf.Max(1.0f, Vector3.Distance(q.BridgeStart, q.BridgeEnd));
            root.transform.position = mid;
            root.transform.rotation = q.Rotation;

            Material mat = GetStationMaterial(q.TargetStageId) ?? defaultRestoredMaterial;
            SpawnSolidBox(root.transform, "Deck", new Vector3(0f, -0.15f, 0f), new Vector3(bridgeWidth, 0.30f, span), mat, true);
            SpawnSolidBox(root.transform, "Rail_L", new Vector3(-bridgeWidth * 0.5f + 0.08f, 0.38f, 0f), new Vector3(0.12f, 0.75f, span), mat, true);
            SpawnSolidBox(root.transform, "Rail_R", new Vector3(bridgeWidth * 0.5f - 0.08f, 0.38f, 0f), new Vector3(0.12f, 0.75f, span), mat, true);

            if (animate && Application.isPlaying)
                StartCoroutine(AnimateBridgeRoutine(root.transform, span));
        }

        void BuildLadder(DynamicPlacementQuery q, DynamicPlacementRecord rec, GameObject root, bool animate)
        {
            root.transform.position = q.Position;
            root.transform.rotation = q.Rotation;

            Material mat = GetStationMaterial(q.TargetStageId) ?? defaultRestoredMaterial;
            SpawnSolidBox(root.transform, "Rail_L", new Vector3(-ladderWidth * 0.45f, ladderHeight * 0.5f, 0f), new Vector3(0.10f, ladderHeight, 0.10f), mat, false);
            SpawnSolidBox(root.transform, "Rail_R", new Vector3(ladderWidth * 0.45f, ladderHeight * 0.5f, 0f), new Vector3(0.10f, ladderHeight, 0.10f), mat, false);

            int rungs = 8;
            for (int i = 1; i <= rungs; i++)
            {
                float y = ladderHeight * (i / (float)(rungs + 1));
                SpawnSolidBox(root.transform, $"Rung_{i}", new Vector3(0f, y, 0f), new Vector3(ladderWidth, 0.07f, 0.07f), mat, false);
            }

            Vector3 fwdOut = q.Rotation * Vector3.forward;
            float overTopY = SampleFloorY(q.Position + Vector3.up * (ladderHeight + 1.0f) - fwdOut * 1.25f, 2.2f, out bool foundTop);
            if (!foundTop) overTopY = q.Position.y + ladderHeight;

            var lad = root.AddComponent<LadderInteractable>();
            lad.bottomMountPoint = MakePoint(root.transform, "BottomMount", new Vector3(0f, 0.02f, 0.58f));
            lad.topMountPoint = MakePoint(root.transform, "TopMount", new Vector3(0f, overTopY - q.Position.y + 0.02f, 0.58f));
            lad.bottomDismountPoint = MakePoint(root.transform, "BottomDismount", new Vector3(0f, 0.02f, 0.95f));
            lad.topDismountPoint = MakePoint(root.transform, "TopDismount", new Vector3(0f, overTopY - q.Position.y + 0.05f, -1.25f));

            rec.SpawnedLadder = lad;
            dynamicLadders.Add(lad);

            if (animate && Application.isPlaying)
                StartCoroutine(AnimateScaleIn(root.transform, 0.35f));
        }

        static Transform MakePoint(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static GameObject SpawnSolidBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!keepCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        public bool HasRecordForPrint(string printId)
        {
            if (string.IsNullOrEmpty(printId)) return false;
            for (int i = 0; i < records.Count; i++)
                if (string.Equals(records[i].PrintId, printId, StringComparison.Ordinal)) return true;
            return false;
        }

        public bool CanSafeUndo(DynamicPlacementRecord rec, Vector3 playerFeet, float playerRadius, float playerHeight)
        {
            if (rec == null) return false;

            if (rec.SpawnedLadder != null && rec.SpawnedLadder.IsClimbing)
                return false;

            // Compute doorway occupancy from stored placement pose because disabled BoxCollider.bounds collapses to zero.
            if (rec.Kind == AnchorKind.EntranceDoor || rec.Kind == AnchorKind.NotchedGate || rec.Kind == AnchorKind.MirrorAlcove)
            {
                Vector3 doorCenter = rec.PlacementPosition + Vector3.up * (rec.Height * 0.5f);
                Vector3 half = new Vector3(rec.Width * 0.5f + 0.25f, rec.Height * 0.5f, 0.85f);
                if (WouldOverlapPlayer(doorCenter, rec.PlacementRotation, half, playerFeet, playerRadius, playerHeight))
                    return false;
            }

            if (rec.SpawnedRoot != null)
            {
                // Include a thin probe below player feet to catch standing on dynamic stairs or bridge deck.
                Vector3 p0 = playerFeet + Vector3.up * (playerRadius - 0.12f);
                Vector3 p1 = playerFeet + Vector3.up * Mathf.Max(playerRadius + 0.1f, playerHeight - playerRadius - 0.05f);
                int count = Physics.OverlapCapsuleNonAlloc(p0, p1, playerRadius + 0.05f, overlapBuf, environmentMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var c = overlapBuf[i];
                    if (c != null && c.transform.IsChildOf(rec.SpawnedRoot.transform))
                        return false;
                }
            }

            return true;
        }

        public void UndoRecord(DynamicPlacementRecord rec)
        {
            if (rec == null) return;
            if (rec.SpawnedLadder != null)
            {
                rec.SpawnedLadder.ForceCancel();
                dynamicLadders.Remove(rec.SpawnedLadder);
            }
            if (rec.DisabledOriginalObject != null)
                rec.DisabledOriginalObject.SetActive(true);
            if (rec.SpawnedRoot != null)
            {
                rec.SpawnedRoot.SetActive(false);
                Destroy(rec.SpawnedRoot);
            }
            records.Remove(rec);
            Physics.SyncTransforms();
        }

        public void ClearAll()
        {
            for (int i = records.Count - 1; i >= 0; i--)
                UndoRecord(records[i]);
            records.Clear();
            dynamicLadders.Clear();
            HidePreview();
        }

        public List<DynamicPlacementSnapshot> CaptureSnapshots()
        {
            var list = new List<DynamicPlacementSnapshot>(records.Count);
            for (int i = 0; i < records.Count; i++)
            {
                var r = records[i];
                list.Add(new DynamicPlacementSnapshot
                {
                    StageId = r.StageId,
                    PrintId = r.PrintId,
                    Kind = r.Kind,
                    Position = r.PlacementPosition,
                    Rotation = r.PlacementRotation,
                    BridgeStart = r.BridgeStart,
                    BridgeEnd = r.BridgeEnd,
                    Width = r.Width,
                    Height = r.Height,
                    SpanLength = r.SpanLength,
                    DisabledObjectPath = r.DisabledOriginalObject != null ? GetHierarchyPath(r.DisabledOriginalObject.transform) : "",
                    DisabledObjectRef = r.DisabledOriginalObject,
                    SafeRecoveryPosition = r.SafeRecoveryPosition,
                    SafeRecoveryRotation = r.SafeRecoveryRotation
                });
            }
            return list;
        }

        public void RestoreSnapshots(List<DynamicPlacementSnapshot> snapshots)
        {
            ClearAll();
            if (snapshots == null) return;
            for (int i = 0; i < snapshots.Count; i++)
            {
                var s = snapshots[i];
                BoxCollider targetCol = null;
                if (s.DisabledObjectRef != null)
                    targetCol = s.DisabledObjectRef.GetComponent<BoxCollider>();
                else if (!string.IsNullOrEmpty(s.DisabledObjectPath))
                {
                    var found = GameObject.Find(s.DisabledObjectPath);
                    if (found != null) targetCol = found.GetComponent<BoxCollider>();
                }
                var q = new DynamicPlacementQuery
                {
                    HasTarget = true,
                    IsValid = true,
                    Kind = s.Kind,
                    PrintId = s.PrintId,
                    TargetStageId = s.StageId,
                    Position = s.Position,
                    OpeningCenterWorld = new Vector3(s.Position.x, s.Position.y + s.Height * 0.5f, s.Position.z),
                    Rotation = s.Rotation,
                    BridgeStart = s.BridgeStart,
                    BridgeEnd = s.BridgeEnd,
                    Width = s.Width,
                    OpeningWidth = s.Width,
                    Height = s.Height,
                    OpeningHeight = s.Height,
                    SpanLength = s.SpanLength,
                    TargetWallCollider = targetCol
                };
                Place(q, s.SafeRecoveryPosition, s.SafeRecoveryRotation, false);
            }
        }

        public LadderInteractable FindNearestLadder(Vector3 playerFeet)
        {
            for (int i = 0; i < dynamicLadders.Count; i++)
            {
                var lad = dynamicLadders[i];
                if (lad != null && lad.CanInteract(playerFeet)) return lad;
            }
            return null;
        }

        Material GetStationMaterial(string stageId)
        {
            if (stationsRef == null) return null;
            for (int i = 0; i < stationsRef.Length; i++)
            {
                var st = stationsRef[i];
                if (st == null || !string.Equals(st.stageId, stageId, StringComparison.Ordinal)) continue;
                if (st.restoredRoot == null) continue;
                var r = st.restoredRoot.GetComponentInChildren<Renderer>(true);
                if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
            }
            return null;
        }

        bool RaycastEnvironment(Ray ray, float maxDist, out RaycastHit bestHit)
        {
            bestHit = default;
            int count = Physics.RaycastNonAlloc(ray, rayBuf, maxDist, environmentMask, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var c = rayBuf[i].collider;
                if (c == null || ShouldIgnoreCollider(c)) continue;
                if (rayBuf[i].distance < minPlacementDistance) continue;
                if (rayBuf[i].distance < bestD)
                {
                    bestD = rayBuf[i].distance;
                    bestHit = rayBuf[i];
                    found = true;
                }
            }
            return found;
        }

        float SampleFloorY(Vector3 origin, float maxDist, out bool found)
        {
            found = false;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, rayBuf, maxDist, environmentMask, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            float bestY = origin.y;
            for (int i = 0; i < count; i++)
            {
                var c = rayBuf[i].collider;
                if (c == null || ShouldIgnoreCollider(c)) continue;
                if (rayBuf[i].normal.y < 0.72f) continue;
                if (rayBuf[i].distance < bestD)
                {
                    bestD = rayBuf[i].distance;
                    bestY = rayBuf[i].point.y;
                    found = true;
                }
            }
            return bestY;
        }

        bool ShouldIgnoreCollider(Collider c)
        {
            if (previewRoot != null && c.transform.IsChildOf(previewRoot.transform)) return true;
            if (c.GetComponentInParent<FirstPersonController>() != null) return true;
            if (c.GetComponentInParent<CharacterController>() != null) return true;
            if (c.GetComponentInParent<PhotoPickup>() != null) return true;
            return false;
        }

        bool IsProtectedWall(Transform t)
        {
            if (t == null) return true;
            if (exitLockedBarrierRef != null && (t == exitLockedBarrierRef.transform || t.IsChildOf(exitLockedBarrierRef.transform)))
                return true;
            if (t.name.StartsWith("Guard_Exit", StringComparison.Ordinal))
                return true;
            if (t.name.StartsWith("Exit", StringComparison.Ordinal))
                return true;
            if (t.GetComponentInParent<PhotoAnchorStation>() != null && t.parent != null && t.parent.name == "RestoredRoot")
                return true;
            return false;
        }

        bool IsGateBlocker(Transform t)
        {
            return t != null && t.parent != null && t.parent.name == "BlockerRoot";
        }

        bool IsOuterPerimeterWall(Bounds wb, Transform t)
        {
            if (IsGateBlocker(t)) return false;
            Vector3 lMin = transform.InverseTransformPoint(wb.min);
            Vector3 lMax = transform.InverseTransformPoint(wb.max);
            float minX = Mathf.Min(lMin.x, lMax.x);
            float maxX = Mathf.Max(lMin.x, lMax.x);
            float minZ = Mathf.Min(lMin.z, lMax.z);
            float maxZ = Mathf.Max(lMin.z, lMax.z);
            if (minX <= -PlayableHalfX - PerimeterWallEps || maxX >= PlayableHalfX + PerimeterWallEps) return true;
            if (minZ <= PlayableMinZ - PerimeterWallEps || maxZ >= PlayableMaxZ + PerimeterWallEps) return true;
            return false;
        }

        bool IsInsidePlayableInterior(Vector3 p, Transform ignoreWall)
        {
            Vector3 lp = transform.InverseTransformPoint(p);
            if (Mathf.Abs(lp.x) <= PlayableHalfX && lp.z >= PlayableMinZ && lp.z <= PlayableMaxZ)
                return true;
            // Allow entrance vestibule when opening A0 entrance gate from outside or inside.
            if (Mathf.Abs(lp.x) <= EntranceHalfX && lp.z >= EntranceMinZ && lp.z <= PlayableMinZ + 0.5f)
                return true;
            return false;
        }

        bool IsVolumeObstructed(Vector3 center, Vector3 halfExtents, Quaternion rot, Transform ignore)
        {
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, overlapBuf, rot, environmentMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = overlapBuf[i];
                if (c == null || ShouldIgnoreCollider(c)) continue;
                if (ignore != null && c.transform == ignore) continue;
                return true;
            }
            return false;
        }

        bool CheckPlayerCapsuleBlocked(Vector3 feet, float radius, float height, Transform ignore)
        {
            Vector3 p0 = feet + Vector3.up * (radius + 0.12f);
            Vector3 p1 = feet + Vector3.up * Mathf.Max(radius + 0.18f, height - radius - 0.08f);
            int count = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, overlapBuf, environmentMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = overlapBuf[i];
                if (c == null || ShouldIgnoreCollider(c)) continue;
                if (ignore != null && c.transform == ignore) continue;
                return true;
            }
            return false;
        }

        static bool WouldOverlapPlayer(Vector3 boxCenter, Quaternion boxRot, Vector3 boxHalf, Vector3 playerFeet, float radius, float height)
        {
            Vector3 pCenter = playerFeet + Vector3.up * (height * 0.5f);
            Vector3 local = Quaternion.Inverse(boxRot) * (pCenter - boxCenter);
            return Mathf.Abs(local.x) < boxHalf.x + radius &&
                   Mathf.Abs(local.y) < boxHalf.y + height * 0.5f &&
                   Mathf.Abs(local.z) < boxHalf.z + radius;
        }

        static string GetHierarchyPath(Transform t)
        {
            if (t == null) return "";
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        IEnumerator AnimateScaleIn(Transform target, float duration)
        {
            if (target == null) yield break;
            Vector3 finalScale = target.localScale;
            float elapsed = 0f;
            while (elapsed < duration && target != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                target.localScale = Vector3.Lerp(finalScale * 0.65f, finalScale, t);
                yield return null;
            }
            if (target != null) target.localScale = finalScale;
        }

        IEnumerator AnimateStepsRoutine(Transform[] parts, Vector3[] targetScales)
        {
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != null) parts[i].localScale = new Vector3(targetScales[i].x, 0.02f, targetScales[i].z);

            float perStep = 0.035f;
            float total = 0.25f + parts.Length * perStep;
            float elapsed = 0f;
            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i] == null) continue;
                    float t = Mathf.Clamp01((elapsed - i * perStep) / 0.16f);
                    float ease = 1f - (1f - t) * (1f - t);
                    parts[i].localScale = new Vector3(targetScales[i].x, Mathf.Lerp(0.02f, targetScales[i].y, ease), targetScales[i].z);
                }
                yield return null;
            }
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != null) parts[i].localScale = targetScales[i];
        }

        IEnumerator AnimateBridgeRoutine(Transform root, float targetSpan)
        {
            float duration = 0.40f;
            float elapsed = 0f;
            while (elapsed < duration && root != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                root.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.08f, 1f, t));
                yield return null;
            }
            if (root != null) root.localScale = Vector3.one;
        }
    }
}
