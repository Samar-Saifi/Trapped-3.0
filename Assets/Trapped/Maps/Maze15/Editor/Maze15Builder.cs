using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Trapped.Gameplay.Editor
{
    public static class Maze15Builder
    {
        const string RootFolder = "Assets/Trapped/Maps/Maze15";
        const string PrefabsFolder = "Assets/Trapped/Prefabs";
        const string PrefabPath = PrefabsFolder + "/TrappedGame.prefab";
        const string DataPath = RootFolder + "/Data/Maze15_MVP.json";
        const string ScenePath = RootFolder + "/SC_Trapped_Maze15_MVP.unity";
        const string MatsFolder = RootFolder + "/Materials";
        const string PrintsFolder = RootFolder + "/Prints";
        const string TexturesFolder = RootFolder + "/Textures";
        const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";

        static Material mWall, mFloor, mUpper, mPhotoGeo, mGhost, mLandmark, mExit, mSecret, mBlocker, mDanger, mNotch;

        [MenuItem("Tools/Trapped/Build TrappedGame Prefab and Demo Scene")]
        public static void BuildAll()
        {
            if (!File.Exists(DataPath))
            {
                Debug.LogError("[Trapped] Missing JSON at " + DataPath);
                return;
            }

            Maze15MapData data = JsonUtility.FromJson<Maze15MapData>(File.ReadAllText(DataPath));
            if (data == null) return;

            EnsureFolders();
            EnsureMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Root Prefab Hierarchy matching Section 8
            var root = new GameObject("TrappedGame");
            var env = CreateChild(root.transform, "Environment");
            var envFloor = CreateChild(env, "Floors");
            var envWalls = CreateChild(env, "MazeWalls");
            var envEntrance = CreateChild(env, "Entrance");
            var envElevated = CreateChild(env, "Platforms");
            var envExit = CreateChild(env, "Exit");

            var playerInt = CreateChild(root.transform, "PlayerIntegration");
            var spawnPoint = CreateChild(playerInt, "SpawnPoint");
            spawnPoint.localPosition = new Vector3(0f, 0.05f, -48f);
            var playerBindingGo = CreateChild(playerInt, "PlayerBinding").gameObject;

            var photography = CreateChild(root.transform, "Photography");
            var photoPickups = CreateChild(photography, "PhotoPickups");
            var vfHolder = CreateChild(photography, "Viewfinder");
            var anchorsRoot = CreateChild(photography, "Anchors");

            var puzzlesRoot = CreateChild(root.transform, "Puzzles");
            var gameplayRoot = CreateChild(root.transform, "Gameplay");
            var progressionGo = CreateChild(gameplayRoot, "Progression").gameObject;
            var checkpointsRoot = CreateChild(gameplayRoot, "Checkpoints");
            var fallRecoveryRoot = CreateChild(gameplayRoot, "FallRecovery");
            var exitTriggerRoot = CreateChild(gameplayRoot, "ExitTrigger");

            var uiRoot = CreateChild(root.transform, "Interface");
            var photoDisplayRoot = CreateChild(uiRoot, "PhotographDisplay");
            var pauseControlsRoot = CreateChild(uiRoot, "PauseControls");
            var lightingRoot = CreateChild(root.transform, "Lighting");

            // Environment geometry with Z-fighting free seams
            BuildLighting(lightingRoot, out Light dirLight);
            BuildWalls(data, envWalls);
            BuildFloors(data, envFloor);
            BuildPerimeterGuards(envEntrance, envExit, envWalls);
            BuildArchitecturalLandmarks(envEntrance, envElevated);

            // Controllers
            var ctrl = root.AddComponent<TrappedGameplayController>();
            var binder = playerBindingGo.AddComponent<PlayerBinder>();
            var inv = progressionGo.AddComponent<PhotoInventory>();
            var hint = progressionGo.AddComponent<HintController>();
            var sfx = progressionGo.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;

            binder.spawnPoint = spawnPoint;
            binder.fallbackPlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            binder.optionalPrefabDirectionalLight = dirLight;

            var vf = vfHolder.gameObject.AddComponent<ViewfinderController>();
            vf.baseHeightFraction = 0.62f;
            var pauseOverlay = pauseControlsRoot.gameObject.AddComponent<PauseControlsOverlay>();

            BuildInterface(photoDisplayRoot, pauseControlsRoot, ctrl, vf, pauseOverlay);

            // Prints, Anchors, and Puzzle structures (kept cleanly split under PlacementAnchors & Puzzles)
            var printMap = CreateOrLoadAllPrintAssets();
            var stations = new PhotoAnchorStation[6];
            stations[0] = BuildStationA0(anchorsRoot, CreateChild(puzzlesRoot, "EntranceGate"));
            stations[1] = BuildStationA1(anchorsRoot, CreateChild(puzzlesRoot, "PassageGate"));
            stations[2] = BuildStationA2(anchorsRoot, CreateChild(puzzlesRoot, "Staircase"));
            stations[3] = BuildStationA3(anchorsRoot, CreateChild(puzzlesRoot, "Bridge"));
            stations[4] = BuildStationA4(anchorsRoot, CreateChild(puzzlesRoot, "Ladder"), out LadderInteractable ladder);
            stations[5] = BuildStationA5(anchorsRoot, CreateChild(puzzlesRoot, "MirrorRoom"), out SecretCollectible secret);

            BuildGameplayTriggers(checkpointsRoot, fallRecoveryRoot, exitTriggerRoot, envExit, stations, ctrl, secret,
                out GameObject exitUnlocked, out GameObject exitLocked, out Renderer exitBeacon);

            var pickups = BuildAllPickups(data, photoPickups, printMap);

            // Wire everything cleanly inside prefab (zero runtime Find needed for scene links)
            ctrl.playerBinder = binder;
            ctrl.inventory = inv;
            ctrl.viewfinder = vf;
            ctrl.hintController = hint;
            ctrl.pauseOverlay = pauseOverlay;
            ctrl.sfxSource = sfx;
            ctrl.anchorStations = stations;
            ctrl.pickups = pickups;
            ctrl.ladderInteractable = ladder;
            ctrl.secretCollectible = secret;
            ctrl.exitUnlockedIndicator = exitUnlocked;
            ctrl.exitLockedBarrier = exitLocked;
            ctrl.exitBeaconRenderer = exitBeacon;
            ctrl.allPrints = new[]
            {
                printMap["P0"], printMap["P1"], printMap["P2"], printMap["P3"], printMap["P4"],
                printMap["P5"], printMap["D1"], printMap["D2"], printMap["D3"], printMap["D4"]
            };

            // Bake all 10 primitive-rendered prints without Player blocking camera
            float liveFov = 60f;
            if (binder.fallbackPlayerPrefab != null)
            {
                var cam = binder.fallbackPlayerPrefab.GetComponentInChildren<Camera>(true);
                if (cam != null) liveFov = cam.fieldOfView;
            }
            BakeAll10Prints(stations, printMap, liveFov, vf.baseHeightFraction);

            for (int i = 0; i < stations.Length; i++)
            {
                stations[i].CacheReferences();
                stations[i].SetSolvedState(false, false);
            }

            // Save as reusable connected TrappedGame.prefab + demo scene containing it
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Trapped] Built reusable prefab at " + PrefabPath + " and demo scene at " + ScenePath);
        }

        static void EnsureFolders()
        {
            CreateFolderIfMissing("Assets/Trapped", "Prefabs");
            CreateFolderIfMissing(RootFolder, "Materials");
            CreateFolderIfMissing(RootFolder, "Prints");
            CreateFolderIfMissing(RootFolder, "Textures");
        }

        static void CreateFolderIfMissing(string parent, string child)
        {
            string full = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, child);
        }

        static void EnsureMaterials()
        {
            mWall = GetOrCreateMat("M_MazeWall", new Color32(142, 148, 156, 255), false);
            mFloor = GetOrCreateMat("M_MazeFloor", new Color32(68, 74, 84, 255), false);
            mUpper = GetOrCreateMat("M_UpperFloor", new Color32(106, 114, 126, 255), false);
            mPhotoGeo = GetOrCreateMat("M_RestoredIvory", new Color32(232, 226, 206, 255), false);
            mLandmark = GetOrCreateMat("M_LandmarkGreen", new Color32(72, 134, 98, 255), false);
            mExit = GetOrCreateMat("M_ExitGold", new Color32(212, 168, 68, 255), false);
            mSecret = GetOrCreateMat("M_SecretPlum", new Color32(138, 102, 168, 255), false);
            mBlocker = GetOrCreateMat("M_GateBlocker", new Color32(95, 76, 68, 255), false);
            mDanger = GetOrCreateMat("M_DangerCrimson", new Color32(180, 62, 54, 255), false);
            mNotch = GetOrCreateMat("M_LandmarkAmber", new Color32(224, 160, 52, 255), false);
            mGhost = GetOrCreateMat("M_GhostOutline", new Color32(240, 190, 64, 85), true);
        }

        static Material GetOrCreateMat(string matName, Color col, bool transparent)
        {
            string path = $"{MatsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void BuildLighting(Transform parent, out Light dirLight)
        {
            var sunGo = new GameObject("DirectionalLight");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            dirLight = sunGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            dirLight.color = new Color(1.0f, 0.98f, 0.94f, 1f);
        }

        static void BuildWalls(Maze15MapData data, Transform parent)
        {
            for (int i = 0; i < data.walls.Length; i++)
            {
                WallBoxData w = data.walls[i];
                bool isVertical = w.id.StartsWith("V");
                // Slight inset on V walls prevents coplanar corner flicker with H walls
                float h = isVertical ? 16.04f : 16.06f;
                float cy = isVertical ? 7.98f : 7.99f;
                float sx = isVertical ? w.size[0] - 0.004f : w.size[0];
                float sz = isVertical ? w.size[2] - 0.004f : w.size[2];
                CreateBox(w.id, parent, new Vector3(w.center[0], cy, w.center[2]), new Vector3(sx, h, sz), mWall, true);
            }
        }

        static void BuildFloors(Maze15MapData data, Transform parent)
        {
            for (int i = 0; i < data.floorPlan.Length; i++)
            {
                FloorCellData f = data.floorPlan[i];
                if (f.kind == "stairVoid") continue;

                if (f.kind == "bridgeWestLip")
                {
                    CreateBox("Floor_11_7_WestLip", parent, new Vector3(22.7f, 2.8f, 0f), new Vector3(3.4f, 0.4f, 5.996f), mUpper, true);
                    continue;
                }
                if (f.kind == "bridgeEastLip")
                {
                    CreateBox("Floor_12_7_EastLip", parent, new Vector3(31.3f, 2.8f, 0f), new Vector3(3.4f, 0.4f, 5.996f), mUpper, true);
                    continue;
                }

                Material mat = f.topY >= 5.5f ? mExit : (f.topY >= 2.5f ? mUpper : mFloor);
                if (f.kind == "spawnPad") mat = mFloor;
                CreateBox($"Floor_{f.c}_{f.r}", parent, new Vector3(f.x, f.topY - 0.2f, f.z), new Vector3(5.998f, 0.4f, 5.998f), mat, true);
            }

            CreateBox("A4_CliffWall_3m", parent, new Vector3(30f, 4.5f, 33.15f), new Vector3(5.2f, 3.0f, 0.5f), mWall, true);
        }

        static void BuildPerimeterGuards(Transform entranceRoot, Transform exitRoot, Transform wallsRoot)
        {
            CreateBox("Guard_Spawn_W", entranceRoot, new Vector3(-3.2f, 4f, -48f), new Vector3(0.4f, 8.04f, 6f), mWall, true);
            CreateBox("Guard_Spawn_E", entranceRoot, new Vector3(3.2f, 4f, -48f), new Vector3(0.4f, 8.04f, 6f), mWall, true);
            CreateBox("Guard_Spawn_S", entranceRoot, new Vector3(0f, 4f, -51.2f), new Vector3(6.8f, 8.04f, 0.4f), mWall, true);

            CreateBox("Guard_Exit_W", exitRoot, new Vector3(-3.2f, 9f, 48f), new Vector3(0.4f, 6f, 6f), mWall, true);
            CreateBox("Guard_Exit_E", exitRoot, new Vector3(3.2f, 9f, 48f), new Vector3(0.4f, 6f, 6f), mWall, true);
            CreateBox("Guard_Exit_N", exitRoot, new Vector3(0f, 9f, 51.2f), new Vector3(6.8f, 6f, 0.4f), mWall, true);
        }

        static void BuildArchitecturalLandmarks(Transform entranceRoot, Transform elevatedRoot)
        {
            // Repeated notch motif leading west toward P1
            var branchNotch = CreateChild(entranceRoot, "BranchMotif_Notch");
            CreateBox("Lintel", branchNotch, new Vector3(-2.8f, 3.4f, -42f), new Vector3(0.4f, 0.5f, 5.2f), mLandmark, false);
            CreateBox("Notch", branchNotch, new Vector3(-2.8f, 2.9f, -43.5f), new Vector3(0.4f, 0.8f, 1.2f), mNotch, false);

            // Paired central landing pillars
            CreateBox("UpperPillar_W", elevatedRoot, new Vector3(10.2f, 4.5f, -24.2f), new Vector3(0.55f, 3.0f, 0.55f), mLandmark, true);
            CreateBox("UpperPillar_E", elevatedRoot, new Vector3(13.8f, 4.5f, -24.2f), new Vector3(0.55f, 3.0f, 0.55f), mLandmark, true);

            // Overlook frame
            CreateBox("NorthOverlookArch", elevatedRoot, new Vector3(24f, 6.2f, 12f), new Vector3(5.0f, 0.5f, 0.5f), mLandmark, false);

            // Physical relief comparing D1's mirrored notch
            var relief = CreateChild(entranceRoot, "DecoyRelief_D1");
            relief.localPosition = new Vector3(-12f, 2.1f, -27.4f);
            CreateBox("Back", relief, Vector3.zero, new Vector3(1.4f, 1.2f, 0.1f), mWall, false);
            CreateBox("MirroredNotch", relief, new Vector3(0.35f, 0.35f, -0.07f), new Vector3(0.45f, 0.35f, 0.08f), mNotch, false);
        }

        static PhotoAnchorStation BuildStationA0(Transform anchorsRoot, Transform puzzleRoot)
        {
            var st = CreateStation(anchorsRoot, puzzleRoot, "A0", "P0", "Entrance Gate", AnchorKind.EntranceDoor, true,
                new Vector3(0f, 0f, -45f), new Vector3(0f, 1.5f, -49.2f), Quaternion.identity,
                new Vector3(0f, 1.8f, -3.2f), new Vector3(5.6f, 4.0f, 6.2f), Vector3.back,
                new Vector3(0f, 0.05f, -46.8f), new Vector3(0f, 0.05f, -42.5f),
                0.040f, 0.070f);

            CreateBox("DoorPanel", st.blockerRoot.transform, new Vector3(0f, 1.7f, -45.0f), new Vector3(4.2f, 3.4f, 0.35f), mBlocker, true);
            CreateBox("UpperSeal", st.blockerRoot.transform, new Vector3(0f, 9.7f, -45.0f), new Vector3(5.2f, 12.6f, 0.5f), mWall, true);

            Transform lmL = CreateLandmark(st.transform, "LM_LeftJamb", new Vector3(-2.1f, 0.4f, -45.28f), new Vector3(0.45f, 0.8f, 0.3f), mNotch);
            Transform lmR = CreateLandmark(st.transform, "LM_RightJamb", new Vector3(2.1f, 0.4f, -45.28f), new Vector3(0.45f, 0.8f, 0.3f), mNotch);
            Transform lmTop = CreateLandmark(st.transform, "LM_Keystone", new Vector3(0f, 3.45f, -45.28f), new Vector3(0.9f, 0.45f, 0.3f), mNotch);
            Transform lmFloor = CreateLandmark(st.transform, "LM_Threshold", new Vector3(0f, 0.04f, -45.6f), new Vector3(4.0f, 0.08f, 0.25f), mNotch);
            st.landmarkTransforms = new[] { lmL, lmR, lmTop, lmFloor };
            st.clueHighlights = new[] { lmL.gameObject, lmR.gameObject, lmTop.gameObject, lmFloor.gameObject };

            var archL = CreateBox("Arch_L", st.restoredRoot.transform, new Vector3(-2.25f, 1.8f, -45f), new Vector3(0.7f, 3.6f, 0.8f), mPhotoGeo, true);
            var archR = CreateBox("Arch_R", st.restoredRoot.transform, new Vector3(2.25f, 1.8f, -45f), new Vector3(0.7f, 3.6f, 0.8f), mPhotoGeo, true);
            var archTop = CreateBox("Arch_Top", st.restoredRoot.transform, new Vector3(0f, 3.65f, -45f), new Vector3(5.2f, 0.7f, 0.8f), mPhotoGeo, true);
            st.animatedParts = new[] { archL.transform, archR.transform, archTop.transform };

            CreateBox("Ghost", st.ghostPreviewRoot.transform, new Vector3(0f, 1.8f, -45.1f), new Vector3(4.15f, 3.35f, 0.14f), mGhost, false);
            return st;
        }

        static PhotoAnchorStation BuildStationA1(Transform anchorsRoot, Transform puzzleRoot)
        {
            var st = CreateStation(anchorsRoot, puzzleRoot, "A1", "P1", "Passage Gate", AnchorKind.NotchedGate, true,
                new Vector3(9f, 0f, -42f), new Vector3(4.8f, 1.5f, -42f), Quaternion.Euler(0f, 90f, 0f),
                new Vector3(-3.4f, 1.8f, 0f), new Vector3(6.2f, 4.0f, 5.4f), Vector3.left,
                new Vector3(6.2f, 0.05f, -42f), new Vector3(11.8f, 0.05f, -42f),
                0.025f, 0.045f);

            CreateBox("Shutter", st.blockerRoot.transform, new Vector3(9f, 1.8f, -42f), new Vector3(0.35f, 3.6f, 4.8f), mBlocker, true);
            CreateBox("UpperWall", st.blockerRoot.transform, new Vector3(9f, 9.8f, -42f), new Vector3(0.5f, 12.4f, 5.2f), mWall, true);

            Transform lmNotchL = CreateLandmark(st.transform, "LM_UpperLeftNotch", new Vector3(8.65f, 3.15f, -40.25f), new Vector3(0.35f, 0.7f, 1.1f), mNotch);
            Transform lmJambL = CreateLandmark(st.transform, "LM_LeftJamb", new Vector3(8.65f, 1.2f, -39.9f), new Vector3(0.35f, 2.4f, 0.4f), mLandmark);
            Transform lmJambR = CreateLandmark(st.transform, "LM_RightJamb", new Vector3(8.65f, 1.2f, -43.9f), new Vector3(0.35f, 2.4f, 0.4f), mLandmark);
            Transform lmSill = CreateLandmark(st.transform, "LM_Threshold", new Vector3(8.65f, 0.06f, -42.0f), new Vector3(0.35f, 0.12f, 3.6f), mNotch);
            st.landmarkTransforms = new[] { lmNotchL, lmJambL, lmJambR, lmSill };
            st.clueHighlights = new[] { lmNotchL.gameObject, lmJambL.gameObject, lmJambR.gameObject, lmSill.gameObject };

            var aN = CreateBox("Arch_N", st.restoredRoot.transform, new Vector3(9f, 1.8f, -39.8f), new Vector3(0.75f, 3.6f, 0.6f), mPhotoGeo, true);
            var aS = CreateBox("Arch_S", st.restoredRoot.transform, new Vector3(9f, 1.8f, -44.2f), new Vector3(0.75f, 3.6f, 0.6f), mPhotoGeo, true);
            var aT = CreateBox("Arch_Top", st.restoredRoot.transform, new Vector3(9f, 3.7f, -42f), new Vector3(0.75f, 0.6f, 5.2f), mPhotoGeo, true);
            st.animatedParts = new[] { aN.transform, aS.transform, aT.transform };

            CreateBox("Ghost", st.ghostPreviewRoot.transform, new Vector3(8.85f, 1.8f, -42f), new Vector3(0.14f, 3.35f, 4.35f), mGhost, false);
            return st;
        }

        static PhotoAnchorStation BuildStationA2(Transform anchorsRoot, Transform puzzleRoot)
        {
            var st = CreateStation(anchorsRoot, puzzleRoot, "A2", "P2", "Staircase", AnchorKind.Stairs, true,
                new Vector3(6f, 0f, -33f), new Vector3(6f, 1.5f, -36.8f), Quaternion.identity,
                new Vector3(0f, 1.8f, -3.0f), new Vector3(5.2f, 4.0f, 5.6f), Vector3.back,
                new Vector3(6f, 0.05f, -35.8f), new Vector3(6f, 3.05f, -24.5f),
                0.025f, 0.045f);

            CreateBox("SafetyBarrier", st.blockerRoot.transform, new Vector3(6f, 1.6f, -33.0f), new Vector3(5.2f, 3.2f, 0.35f), mBlocker, true);

            Transform lmPL = CreateLandmark(st.transform, "LM_PlinthW", new Vector3(4.15f, 0.7f, -33.3f), new Vector3(0.6f, 1.4f, 0.6f), mNotch);
            Transform lmPR = CreateLandmark(st.transform, "LM_PlinthE", new Vector3(7.85f, 0.7f, -33.3f), new Vector3(0.6f, 1.4f, 0.6f), mNotch);
            Transform lmHL = CreateLandmark(st.transform, "LM_LandingW", new Vector3(4.15f, 3.85f, -27.2f), new Vector3(0.55f, 1.7f, 0.55f), mLandmark);
            Transform lmHR = CreateLandmark(st.transform, "LM_LandingE", new Vector3(7.85f, 3.85f, -27.2f), new Vector3(0.55f, 1.7f, 0.55f), mLandmark);
            st.landmarkTransforms = new[] { lmPL, lmPR, lmHL, lmHR };
            st.clueHighlights = new[] { lmPL.gameObject, lmPR.gameObject, lmHL.gameObject, lmHR.gameObject };

            int steps = 16;
            float run = 6.0f;
            float rise = 3.0f;
            var animList = new Transform[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps;
                float sz = -33f + t * run;
                float h = (i + 1) * (rise / steps);
                var step = CreateBox($"Step_{i:00}", st.restoredRoot.transform, new Vector3(6f, h * 0.5f, sz), new Vector3(3.4f, h, run / steps + 0.02f), mPhotoGeo, false);
                animList[i] = step.transform;
            }
            st.animatedParts = animList;

            float slopeDeg = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float diagLen = Mathf.Sqrt(run * run + rise * rise);
            Quaternion slopeRot = Quaternion.Euler(-slopeDeg, 0f, 0f);
            Vector3 slopeNormal = slopeRot * Vector3.up;
            var rampGo = new GameObject("SmoothCollisionRamp");
            rampGo.transform.SetParent(st.restoredRoot.transform, false);
            rampGo.transform.position = new Vector3(6f, rise * 0.5f, -30f) - slopeNormal * 0.125f;
            rampGo.transform.rotation = slopeRot;
            var rc = rampGo.AddComponent<BoxCollider>();
            rc.size = new Vector3(3.6f, 0.25f, diagLen);

            CreateBox("Ghost", st.ghostPreviewRoot.transform, new Vector3(6f, 1.6f, -30f), new Vector3(3.45f, 2.95f, 5.75f), mGhost, false);
            return st;
        }

        static PhotoAnchorStation BuildStationA3(Transform anchorsRoot, Transform puzzleRoot)
        {
            var st = CreateStation(anchorsRoot, puzzleRoot, "A3", "P3", "Bridge", AnchorKind.Bridge, true,
                new Vector3(27f, 3f, 0f), new Vector3(21.4f, 4.5f, 0f), Quaternion.Euler(0f, 90f, 0f),
                new Vector3(-4.6f, 1.8f, 0f), new Vector3(3.8f, 4.0f, 5.4f), Vector3.left,
                new Vector3(22.2f, 3.05f, 0f), new Vector3(31.4f, 3.05f, 0f),
                0.025f, 0.045f);

            CreateBox("SafetyGlass", st.blockerRoot.transform, new Vector3(24.25f, 4.6f, 0f), new Vector3(0.25f, 3.2f, 2.6f), mGhost, true);

            Transform lmWN = CreateLandmark(st.transform, "LM_WestN", new Vector3(24.05f, 3.9f, 1.45f), new Vector3(0.4f, 1.8f, 0.35f), mNotch);
            Transform lmWS = CreateLandmark(st.transform, "LM_WestS", new Vector3(24.05f, 3.9f, -1.45f), new Vector3(0.4f, 1.8f, 0.35f), mNotch);
            Transform lmEN = CreateLandmark(st.transform, "LM_EastN", new Vector3(29.95f, 3.9f, 1.45f), new Vector3(0.4f, 1.8f, 0.35f), mLandmark);
            Transform lmES = CreateLandmark(st.transform, "LM_EastS", new Vector3(29.95f, 3.9f, -1.45f), new Vector3(0.4f, 1.8f, 0.35f), mLandmark);
            st.landmarkTransforms = new[] { lmWN, lmWS, lmEN, lmES };
            st.clueHighlights = new[] { lmWN.gameObject, lmWS.gameObject, lmEN.gameObject, lmES.gameObject };

            var deck = CreateBox("BridgeDeck", st.restoredRoot.transform, new Vector3(27f, 2.8f, 0f), new Vector3(5.4f, 0.4f, 3.2f), mPhotoGeo, true);
            var rN = CreateBox("BridgeRail_N", st.restoredRoot.transform, new Vector3(27f, 3.55f, 1.55f), new Vector3(5.4f, 1.1f, 0.16f), mPhotoGeo, true);
            var rS = CreateBox("BridgeRail_S", st.restoredRoot.transform, new Vector3(27f, 3.55f, -1.55f), new Vector3(5.4f, 1.1f, 0.16f), mPhotoGeo, true);
            st.animatedParts = new[] { deck.transform, rN.transform, rS.transform };

            CreateBox("Ghost", st.ghostPreviewRoot.transform, new Vector3(27f, 3.3f, 0f), new Vector3(5.15f, 0.95f, 3.15f), mGhost, false);
            return st;
        }

        static PhotoAnchorStation BuildStationA4(Transform anchorsRoot, Transform puzzleRoot, out LadderInteractable ladderOut)
        {
            var st = CreateStation(anchorsRoot, puzzleRoot, "A4", "P4", "Ladder", AnchorKind.Ladder, true,
                new Vector3(30f, 3f, 33f), new Vector3(30f, 4.5f, 27.6f), Quaternion.Euler(-6f, 0f, 0f),
                new Vector3(0f, 1.8f, -3.6f), new Vector3(5.2f, 4.0f, 5.8f), Vector3.back,
                new Vector3(30f, 3.05f, 29.8f), new Vector3(30f, 6.05f, 35.0f),
                0.025f, 0.045f);

            CreateBox("UpperSafetyShutter", st.blockerRoot.transform, new Vector3(30f, 7.3f, 33.0f), new Vector3(5.2f, 2.6f, 0.3f), mBlocker, true);

            Transform lmBL = CreateLandmark(st.transform, "LM_BaseW", new Vector3(29.1f, 3.25f, 32.8f), new Vector3(0.3f, 0.5f, 0.25f), mNotch);
            Transform lmBR = CreateLandmark(st.transform, "LM_BaseE", new Vector3(30.9f, 3.25f, 32.8f), new Vector3(0.3f, 0.5f, 0.25f), mNotch);
            Transform lmBW = CreateLandmark(st.transform, "LM_CrossbarW", new Vector3(28.45f, 6.45f, 32.85f), new Vector3(0.8f, 0.32f, 0.3f), mNotch);
            Transform lmBE = CreateLandmark(st.transform, "LM_CrossbarE", new Vector3(30.85f, 6.45f, 32.85f), new Vector3(0.4f, 0.32f, 0.3f), mLandmark);
            st.landmarkTransforms = new[] { lmBL, lmBR, lmBW, lmBE };
            st.clueHighlights = new[] { lmBL.gameObject, lmBR.gameObject, lmBW.gameObject, lmBE.gameObject };

            var animParts = new List<Transform>();
            animParts.Add(CreateBox("Rail_W", st.restoredRoot.transform, new Vector3(29.35f, 4.65f, 32.65f), new Vector3(0.14f, 3.3f, 0.14f), mPhotoGeo, false).transform);
            animParts.Add(CreateBox("Rail_E", st.restoredRoot.transform, new Vector3(30.65f, 4.65f, 32.65f), new Vector3(0.14f, 3.3f, 0.14f), mPhotoGeo, false).transform);
            for (int r = 0; r < 8; r++)
                animParts.Add(CreateBox($"Rung_{r:00}", st.restoredRoot.transform, new Vector3(30f, 3.3f + r * 0.38f, 32.65f), new Vector3(1.25f, 0.1f, 0.12f), mPhotoGeo, false).transform);
            st.animatedParts = animParts.ToArray();

            var ladderCol = CreateBox("LadderCollider", st.restoredRoot.transform, new Vector3(30f, 4.6f, 32.55f), new Vector3(1.6f, 3.4f, 0.8f), mGhost, true);
            ladderCol.GetComponent<Renderer>().enabled = false;

            ladderOut = st.restoredRoot.AddComponent<LadderInteractable>();
            ladderOut.bottomMountPoint = CreateEmptyAt(st.restoredRoot.transform, "BottomMount", new Vector3(30f, 3.05f, 32.1f));
            ladderOut.topMountPoint = CreateEmptyAt(st.restoredRoot.transform, "TopMount", new Vector3(30f, 6.08f, 32.2f));
            ladderOut.bottomDismountPoint = CreateEmptyAt(st.restoredRoot.transform, "BottomDismount", new Vector3(30f, 3.05f, 31.3f));
            ladderOut.topDismountPoint = CreateEmptyAt(st.restoredRoot.transform, "TopDismount", new Vector3(30f, 6.05f, 34.4f));

            CreateBox("Ghost", st.ghostPreviewRoot.transform, new Vector3(30f, 4.65f, 32.6f), new Vector3(1.45f, 3.25f, 0.25f), mGhost, false);
            return st;
        }

        static PhotoAnchorStation BuildStationA5(Transform anchorsRoot, Transform puzzleRoot, out SecretCollectible collectibleOut)
        {
            var st = CreateStation(anchorsRoot, puzzleRoot, "A5", "P5", "Mirror Room", AnchorKind.MirrorAlcove, false,
                new Vector3(-9f, 6f, 42f), new Vector3(-5.2f, 7.5f, 42f), Quaternion.Euler(0f, -90f, 0f),
                new Vector3(3.2f, 1.8f, 0f), new Vector3(5.6f, 4.0f, 5.4f), Vector3.right,
                new Vector3(-6.4f, 6.05f, 42f), new Vector3(-11.8f, 6.05f, 42f),
                0.028f, 0.050f);

            CreateBox("MirrorShutter", st.blockerRoot.transform, new Vector3(-9f, 7.8f, 42f), new Vector3(0.35f, 3.6f, 4.8f), mSecret, true);
            CreateBox("UpperWall", st.blockerRoot.transform, new Vector3(-9f, 12.8f, 42f), new Vector3(0.5f, 6.4f, 5.2f), mWall, true);

            Transform lmUN = CreateLandmark(st.transform, "LM_UpperN", new Vector3(-8.7f, 9.25f, 43.9f), new Vector3(0.3f, 0.45f, 0.45f), mSecret);
            Transform lmUS = CreateLandmark(st.transform, "LM_UpperS", new Vector3(-8.7f, 9.25f, 40.1f), new Vector3(0.3f, 0.45f, 0.45f), mNotch);
            Transform lmLN = CreateLandmark(st.transform, "LM_LowerN", new Vector3(-8.7f, 6.25f, 43.9f), new Vector3(0.3f, 0.45f, 0.45f), mSecret);
            Transform lmLS = CreateLandmark(st.transform, "LM_LowerS", new Vector3(-8.7f, 6.25f, 40.1f), new Vector3(0.3f, 0.45f, 0.45f), mNotch);
            st.landmarkTransforms = new[] { lmUN, lmUS, lmLN, lmLS };
            st.clueHighlights = new[] { lmUN.gameObject, lmUS.gameObject, lmLN.gameObject, lmLS.gameObject };

            var aN = CreateBox("MirrorArch_N", st.restoredRoot.transform, new Vector3(-9f, 7.8f, 44.3f), new Vector3(0.7f, 3.6f, 0.5f), mSecret, true);
            var aS = CreateBox("MirrorArch_S", st.restoredRoot.transform, new Vector3(-9f, 7.8f, 39.7f), new Vector3(0.7f, 3.6f, 0.5f), mSecret, true);
            var aT = CreateBox("MirrorArch_Top", st.restoredRoot.transform, new Vector3(-9f, 9.7f, 42f), new Vector3(0.7f, 0.5f, 5.2f), mSecret, true);
            st.animatedParts = new[] { aN.transform, aS.transform, aT.transform };

            var colGo = new GameObject("MirrorCollectible");
            colGo.transform.SetParent(st.restoredRoot.transform, false);
            colGo.transform.position = new Vector3(-12.2f, 7.2f, 42f);
            var sp = colGo.AddComponent<SphereCollider>();
            sp.isTrigger = true;
            sp.radius = 1.0f;
            collectibleOut = colGo.AddComponent<SecretCollectible>();
            var gem = CreateBox("Gem", colGo.transform, new Vector3(-12.2f, 7.2f, 42f), new Vector3(0.55f, 0.55f, 0.55f), mSecret, false);
            gem.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            collectibleOut.visualRoot = gem;

            CreateBox("Ghost", st.ghostPreviewRoot.transform, new Vector3(-8.8f, 7.8f, 42f), new Vector3(0.14f, 3.35f, 4.35f), mGhost, false);
            return st;
        }

        static PhotoAnchorStation CreateStation(
            Transform anchorsRoot, Transform puzzleRoot, string stageId, string printId, string title, AnchorKind kind, bool req,
            Vector3 anchorPos, Vector3 refCamPos, Quaternion refCamRot,
            Vector3 localViewCenter, Vector3 viewSize, Vector3 localNormal, Vector3 nearPos, Vector3 destPos,
            float rmsTol, float maxTol)
        {
            var anchorGo = new GameObject($"Anchor_{stageId}");
            anchorGo.transform.SetParent(anchorsRoot, false);
            anchorGo.transform.position = anchorPos;

            var st = anchorGo.AddComponent<PhotoAnchorStation>();
            st.stageId = stageId;
            st.validPrintId = printId;
            st.stageTitle = title;
            st.anchorKind = kind;
            st.required = req;
            st.localViewingCenter = localViewCenter;
            st.localViewingSize = viewSize;
            st.localApproachNormal = localNormal;
            st.rmsTolerance = rmsTol;
            st.maxPointTolerance = maxTol;

            st.authoredReferencePose = CreateEmptyAt(anchorGo.transform, "ReferencePose", refCamPos);
            st.authoredReferencePose.rotation = refCamRot;
            st.safeRecoveryPoint = CreateEmptyAt(anchorGo.transform, "SafeNearPoint", nearPos);
            st.safeRecoveryPoint.rotation = refCamRot;
            st.destinationLandingPoint = CreateEmptyAt(anchorGo.transform, "DestinationPoint", destPos);
            st.destinationLandingPoint.rotation = refCamRot;

            st.blockerRoot = CreateChild(puzzleRoot, "BlockerRoot").gameObject;
            st.restoredRoot = CreateChild(puzzleRoot, "RestoredRoot").gameObject;
            st.ghostPreviewRoot = CreateChild(puzzleRoot, "GhostPreviewRoot").gameObject;

            var ring = CreateBox("RegionHintRing", anchorGo.transform,
                new Vector3(refCamPos.x, nearPos.y - 0.02f, refCamPos.z), new Vector3(1.5f, 0.04f, 1.5f), mNotch, false);
            ring.SetActive(false);
            st.regionHintRing = ring;
            return st;
        }

        static Transform CreateLandmark(Transform parent, string name, Vector3 worldPos, Vector3 size, Material mat)
        {
            var go = CreateBox(name, parent, worldPos, size, mat, true);
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            return go.transform;
        }

        static void BuildGameplayTriggers(
            Transform checkpointsRoot, Transform fallRoot, Transform exitTriggerRoot, Transform envExit,
            PhotoAnchorStation[] stations, TrappedGameplayController ctrl, SecretCollectible secret,
            out GameObject exitUnlocked, out GameObject exitLocked, out Renderer exitBeacon)
        {
            CreateFallTrigger(fallRoot, "FallNet_Global", new Vector3(0f, -2.5f, 0f), new Vector3(140f, 2.0f, 140f), ctrl);
            CreateFallTrigger(fallRoot, "FallNet_BridgeTrench", new Vector3(27f, 1.1f, 0f), new Vector3(5.0f, 2.2f, 5.8f), ctrl);

            CreateCheckpointTrigger(checkpointsRoot, "Checkpoint_A2_Upper", new Vector3(6f, 3.8f, -24.2f), new Vector3(4.5f, 2f, 3.5f), "A2", stations[2].destinationLandingPoint, ctrl);
            CreateCheckpointTrigger(checkpointsRoot, "Checkpoint_A3_East", new Vector3(31.5f, 3.8f, 0f), new Vector3(3.2f, 2f, 4.5f), "A3", stations[3].destinationLandingPoint, ctrl);
            CreateCheckpointTrigger(checkpointsRoot, "Checkpoint_A4_Top", new Vector3(30f, 6.8f, 35.5f), new Vector3(4.5f, 2f, 3.5f), "A4", stations[4].destinationLandingPoint, ctrl);

            if (secret != null) secret.controller = ctrl;

            var exitGo = new GameObject("ExitTriggerZone");
            exitGo.transform.SetParent(exitTriggerRoot, false);
            exitGo.transform.position = new Vector3(0f, 7.2f, 48.2f);
            var col = exitGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(4.6f, 3.0f, 4.0f);
            var trig = exitGo.AddComponent<GameplayExitTrigger>();
            trig.controller = ctrl;

            exitUnlocked = CreateBox("ExitArch_Unlocked", envExit, new Vector3(0f, 7.8f, 46.2f), new Vector3(4.4f, 0.45f, 0.45f), mExit, false);
            exitLocked = CreateBox("ExitGate_Locked", envExit, new Vector3(0f, 7.6f, 45.2f), new Vector3(5.0f, 3.2f, 0.35f), mDanger, true);
            exitBeacon = exitUnlocked.GetComponent<Renderer>();
        }

        static void CreateFallTrigger(Transform parent, string name, Vector3 pos, Vector3 size, TrappedGameplayController ctrl)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
            go.AddComponent<FallRecoveryVolume>().controller = ctrl;
        }

        static void CreateCheckpointTrigger(Transform parent, string name, Vector3 pos, Vector3 size, string stageId, Transform pt, TrappedGameplayController ctrl)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
            var sc = go.AddComponent<SafeCheckpointVolume>();
            sc.requiredSolvedStageId = stageId;
            sc.safePoint = pt;
            sc.controller = ctrl;
        }

        static PhotoPickup[] BuildAllPickups(Maze15MapData data, Transform parent, Dictionary<string, PhotoPrintData> prints)
        {
            var elevLookup = new Dictionary<(int, int), float>();
            foreach (var f in data.floorPlan) elevLookup[(f.c, f.r)] = f.topY;

            var list = new List<PhotoPickup>();
            foreach (var m in data.markers)
            {
                float baseY = elevLookup.TryGetValue((m.c, m.r), out float ty) ? ty : 0f;
                Vector3 pos = Maze15MapHelper.CellToLocal(m.c, m.r, baseY);
                if (m.id == "P0") pos += new Vector3(1.8f, 0f, 0.2f);
                if (m.id == "P3") pos += new Vector3(0f, 0f, 1.5f);

                var go = new GameObject($"Pickup_{m.id}");
                go.transform.SetParent(parent, false);
                go.transform.position = pos;

                CreateBox("Pedestal", go.transform, pos + new Vector3(0f, 0.55f, 0f), new Vector3(0.75f, 1.1f, 0.75f), mWall, true);
                var accent = CreateBox("Accent", go.transform, pos + new Vector3(0f, 1.12f, 0f), new Vector3(0.8f, 0.06f, 0.8f), mNotch, false);
                var card = CreateBox("CardMesh", go.transform, pos + new Vector3(0f, 1.32f, 0f), new Vector3(0.55f, 0.42f, 0.04f), mPhotoGeo, false);
                card.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);

                var pk = go.AddComponent<PhotoPickup>();
                pk.printData = prints[m.id];
                pk.cardVisual = card.transform;
                pk.accentRenderer = accent.GetComponent<Renderer>();
                list.Add(pk);
            }
            return list.ToArray();
        }

        static Dictionary<string, PhotoPrintData> CreateOrLoadAllPrintAssets()
        {
            var specs = new (string id, string title, string target, bool req, bool decoy, string clue)[]
            {
                ("P0", "Entrance Gate", "A0", true, false, ""),
                ("P1", "Passage Gate", "A1", true, false, ""),
                ("P2", "Staircase", "A2", true, false, ""),
                ("P3", "Bridge", "A3", true, false, ""),
                ("P4", "Ladder", "A4", true, false, ""),
                ("P5", "Mirror Room", "A5", false, false, ""),
                ("D1", "Archive Gate", "A1", false, true, "Check the upper notch side."),
                ("D2", "Lower Steps", "A2", false, true, "Count the low stone plinths."),
                ("D3", "Broken Span", "A3", false, true, "Check both bridge railings."),
                ("D4", "Upper Shaft", "A4", false, true, "Check the high crossbar offset side.")
            };

            var dict = new Dictionary<string, PhotoPrintData>();
            foreach (var s in specs)
            {
                string path = $"{PrintsFolder}/PhotoPrint_{s.id}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<PhotoPrintData>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<PhotoPrintData>();
                    AssetDatabase.CreateAsset(asset, path);
                }
                asset.printId = s.id;
                asset.displayTitle = s.title;
                asset.targetStageId = s.target;
                asset.isRequired = s.req;
                asset.isDecoy = s.decoy;
                asset.decoyMismatchClue = s.clue;
                EditorUtility.SetDirty(asset);
                dict[s.id] = asset;
            }
            return dict;
        }

        static void BakeAll10Prints(PhotoAnchorStation[] stations, Dictionary<string, PhotoPrintData> prints, float fov, float uiFrac)
        {
            for (int i = 0; i < stations.Length; i++)
            {
                stations[i].SetSolvedState(true, false);
                Maze15PrintBaker.BakeStationPrint(stations[i], prints[stations[i].validPrintId], fov, uiFrac, TexturesFolder, false);
                stations[i].SetSolvedState(false, false);
            }

            // D1: mirrored right notch
            stations[1].SetSolvedState(true, false);
            stations[1].landmarkTransforms[0].gameObject.SetActive(false);
            var d1 = CreateBox("TempD1", stations[1].transform, new Vector3(8.65f, 3.15f, -43.75f), new Vector3(0.35f, 0.7f, 1.1f), mNotch, false);
            Maze15PrintBaker.BakeStationPrint(stations[1], prints["D1"], fov, uiFrac, TexturesFolder, true);
            Object.DestroyImmediate(d1);
            stations[1].landmarkTransforms[0].gameObject.SetActive(true);
            stations[1].SetSolvedState(false, false);

            // D2: extra center plinth
            stations[2].SetSolvedState(true, false);
            var d2 = CreateBox("TempD2", stations[2].transform, new Vector3(6.0f, 0.7f, -33.3f), new Vector3(0.6f, 1.4f, 0.6f), mNotch, false);
            Maze15PrintBaker.BakeStationPrint(stations[2], prints["D2"], fov, uiFrac, TexturesFolder, true);
            Object.DestroyImmediate(d2);
            stations[2].SetSolvedState(false, false);

            // D3: missing north rail
            stations[3].SetSolvedState(true, false);
            var rN = stations[3].restoredRoot.transform.Find("BridgeRail_N");
            if (rN != null) rN.gameObject.SetActive(false);
            var d3 = CreateBox("TempD3", stations[3].transform, new Vector3(27f, 4.05f, -1.55f), new Vector3(5.4f, 0.35f, 0.25f), mDanger, false);
            Maze15PrintBaker.BakeStationPrint(stations[3], prints["D3"], fov, uiFrac, TexturesFolder, true);
            Object.DestroyImmediate(d3);
            if (rN != null) rN.gameObject.SetActive(true);
            stations[3].SetSolvedState(false, false);

            // D4: opposite east crossbar
            stations[4].SetSolvedState(true, false);
            stations[4].landmarkTransforms[2].gameObject.SetActive(false);
            var d4 = CreateBox("TempD4", stations[4].transform, new Vector3(31.55f, 6.45f, 32.85f), new Vector3(0.8f, 0.32f, 0.3f), mNotch, false);
            Maze15PrintBaker.BakeStationPrint(stations[4], prints["D4"], fov, uiFrac, TexturesFolder, true);
            Object.DestroyImmediate(d4);
            stations[4].landmarkTransforms[2].gameObject.SetActive(true);
            stations[4].SetSolvedState(false, false);
        }

        static void BuildInterface(
            Transform photoDisplayRoot, Transform pauseControlsRoot,
            TrappedGameplayController ctrl, ViewfinderController vf, PauseControlsOverlay pause)
        {
            // Viewfinder + minimal reticle/card Canvas (zero buttons, zero EventSystem needed)
            var canvasGo = new GameObject("GameplayCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(photoDisplayRoot, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Crosshair
            var ch = CreatePanel("Crosshair", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(1f, 1f, 1f, 0.65f));
            ch.GetComponent<RectTransform>().sizeDelta = new Vector2(6f, 6f);
            vf.crosshairImage = ch.GetComponent<Image>();

            // Handheld translucent viewfinder container
            var vfRoot = CreatePanel("ViewfinderRoot", canvasGo.transform, Vector2.zero, Vector2.one, Color.clear);
            vfRoot.SetActive(false);
            vf.viewfinderRoot = vfRoot;

            var borderGo = CreatePanel("PhotoFrame", vfRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.92f, 0.92f, 0.94f, 0.65f));
            borderGo.GetComponent<RectTransform>().sizeDelta = new Vector2(890f, 670f);
            vf.photoBorderImage = borderGo.GetComponent<Image>();
            vf.photoRect = borderGo.GetComponent<RectTransform>();

            var rawGo = new GameObject("PhotoRaw", typeof(RectTransform), typeof(RawImage));
            rawGo.transform.SetParent(borderGo.transform, false);
            var rawRt = rawGo.GetComponent<RectTransform>();
            rawRt.anchorMin = Vector2.zero;
            rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = new Vector2(6f, 6f);
            rawRt.offsetMax = new Vector2(-6f, -6f);
            vf.photoImage = rawGo.GetComponent<RawImage>();
            vf.photoImage.color = new Color(1f, 1f, 1f, 0.56f);

            // Thin subtle hairline bar under photo frame
            var lineGo = CreatePanel("AlignmentHairline", borderGo.transform, new Vector2(0.15f, -0.025f), new Vector2(0.85f, -0.012f), new Color(1f, 1f, 1f, 0.85f));
            var lineImg = lineGo.GetComponent<Image>();
            lineImg.type = Image.Type.Filled;
            lineImg.fillMethod = Image.FillMethod.Horizontal;
            vf.alignmentLineFill = lineImg;

            // Whisper text (auto-hidden when empty)
            var whisperGo = new GameObject("WhisperText", typeof(RectTransform), typeof(TextMeshProUGUI));
            whisperGo.transform.SetParent(canvasGo.transform, false);
            var wRt = whisperGo.GetComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0.28f, 0.13f);
            wRt.anchorMax = new Vector2(0.72f, 0.18f);
            wRt.offsetMin = Vector2.zero;
            wRt.offsetMax = Vector2.zero;
            var wTmp = whisperGo.GetComponent<TextMeshProUGUI>();
            wTmp.fontSize = 20f;
            wTmp.alignment = TextAlignmentOptions.Center;
            wTmp.color = new Color(0.95f, 0.95f, 0.92f, 0.92f);
            whisperGo.SetActive(false);
            vf.whisperText = wTmp;

            // Mini held card thumbnail (bottom-right, visible only when holding an active print)
            var miniBox = CreatePanel("HeldPhotoThumb", canvasGo.transform, new Vector2(0.87f, 0.03f), new Vector2(0.97f, 0.16f), new Color(0.92f, 0.92f, 0.94f, 0.72f));
            var miniRawGo = new GameObject("Image", typeof(RectTransform), typeof(RawImage));
            miniRawGo.transform.SetParent(miniBox.transform, false);
            var mRt = miniRawGo.GetComponent<RectTransform>();
            mRt.anchorMin = Vector2.zero;
            mRt.anchorMax = Vector2.one;
            mRt.offsetMin = new Vector2(4f, 4f);
            mRt.offsetMax = new Vector2(-4f, -4f);
            miniBox.SetActive(false);
            ctrl.miniCardContainer = miniBox;
            ctrl.miniCardImage = miniRawGo.GetComponent<RawImage>();

            // Subtle interaction prompt ("E  Take" / "E  Climb")
            var prGo = new GameObject("InteractPrompt", typeof(RectTransform), typeof(TextMeshProUGUI));
            prGo.transform.SetParent(canvasGo.transform, false);
            var prRt = prGo.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(0.36f, 0.06f);
            prRt.anchorMax = new Vector2(0.64f, 0.11f);
            prRt.offsetMin = Vector2.zero;
            prRt.offsetMax = Vector2.zero;
            var prTmp = prGo.GetComponent<TextMeshProUGUI>();
            prTmp.fontSize = 20f;
            prTmp.alignment = TextAlignmentOptions.Center;
            prTmp.color = new Color(1f, 1f, 1f, 0.88f);
            prGo.SetActive(false);
            ctrl.interactPromptText = prTmp;

            // Minimal Esc Pause Canvas (dimmer + ONLY CONTROLS, zero buttons)
            var pauseCanvasGo = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler));
            pauseCanvasGo.transform.SetParent(pauseControlsRoot, false);
            var pCanvas = pauseCanvasGo.GetComponent<Canvas>();
            pCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            pCanvas.sortingOrder = 100;
            var pScaler = pauseCanvasGo.GetComponent<CanvasScaler>();
            pScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            pScaler.referenceResolution = new Vector2(1920f, 1080f);
            pScaler.matchWidthOrHeight = 0.5f;

            var dimmer = CreatePanel("DimOverlay", pauseCanvasGo.transform, Vector2.zero, Vector2.one, new Color(0.03f, 0.04f, 0.06f, 0.68f));
            var txtGo = new GameObject("ControlsList", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(dimmer.transform, false);
            var tRt = txtGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.30f, 0.20f);
            tRt.anchorMax = new Vector2(0.70f, 0.80f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            var cTmp = txtGo.GetComponent<TextMeshProUGUI>();
            cTmp.fontSize = 24f;
            cTmp.alignment = TextAlignmentOptions.Center;
            cTmp.color = new Color(0.94f, 0.95f, 0.96f, 1f);
            dimmer.SetActive(false);
            pause.overlayRoot = dimmer;
            pause.controlsText = cTmp;
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject CreateBox(string name, Transform parent, Vector3 worldPos, Vector3 size, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            return go;
        }

        static Transform CreateEmptyAt(Transform parent, string name, Vector3 worldPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            return go.transform;
        }

        static GameObject CreatePanel(string name, Transform parent, Vector2 minA, Vector2 maxA, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = minA;
            rt.anchorMax = maxA;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = col;
            return go;
        }
    }
}
