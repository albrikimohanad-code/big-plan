using System;
using System.IO;
using Core.Data;
using Core.Presentation;
using Core.Simulation;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Core.Editor
{
    /// <summary>
    /// Generates Assets/_Project/Core/Scenes/Whitebox_Village01.unity and shared URP greybox materials
    /// under Assets/_Project/Core/Presentation/Materials/. Safe NewScene + SaveScene (never touches legacy scenes).
    /// </summary>
    public static class WhiteboxVillageBuilder
    {
        public const string ScenePath = "Assets/_Project/Core/Scenes/Whitebox_Village01.unity";
        public const string MaterialsDir = "Assets/_Project/Core/Presentation/Materials";
        public const string PalettePath = MaterialsDir + "/GreyboxMaterialPalette.asset";
        public const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        public const int TotalExpectedActiveNpcs = 48; // 1 Player + 2 Companions + 6 Guards + 39 Civilians (40..65)

        [MenuItem("Tools/Core/Build Whitebox Village 01")]
        public static void BuildMenu()
        {
            BuildScene(true);
        }

        public static bool BuildScene(bool verifyNodeGrid)
        {
            EnsureFolder("Assets/_Project/Core/Presentation/Materials");
            EnsureFolder("Assets/_Project/Core/Scenes");

            GreyboxMaterialPalette palette = BuildOrLoadMaterialPalette();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Lighting & Camera
            GameObject sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.72f;
            sun.color = new Color(0.84f, 0.88f, 1.0f, 1f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f, 1f);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 160f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 18f, -20f);
            camGo.transform.rotation = Quaternion.Euler(50f, 0f, 0f);

            // 2. Environment (SRP Batcher ON, Static Batching OFF => isStatic = false)
            GameObject envRoot = new GameObject("Environment");
            GameObject floor = CreatePrimitiveBox("VillageFloor", envRoot.transform, new Vector3(0f, -0.5f, 0f), new Vector3(64f, 1f, 64f), palette.Floor, true);
            NavMeshSurface surface = floor.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            GameObject wallsRoot = new GameObject("CutoutWalls");
            wallsRoot.transform.SetParent(envRoot.transform, false);

            // Perimeter walls (low outer curb + north gatehouse blocks)
            CreatePrimitiveBox("Wall_North_L", wallsRoot.transform, new Vector3(-18f, 2.2f, 28f), new Vector3(24f, 4.4f, 1.2f), palette.WallCutout, true);
            CreatePrimitiveBox("Wall_North_R", wallsRoot.transform, new Vector3(18f, 2.2f, 28f), new Vector3(24f, 4.4f, 1.2f), palette.WallCutout, true);
            CreatePrimitiveBox("Wall_South", wallsRoot.transform, new Vector3(0f, 1.4f, -28f), new Vector3(60f, 2.8f, 1.2f), palette.WallCutout, true);
            CreatePrimitiveBox("Wall_West", wallsRoot.transform, new Vector3(-28f, 2.2f, 0f), new Vector3(1.2f, 4.4f, 56f), palette.WallCutout, true);
            CreatePrimitiveBox("Wall_East", wallsRoot.transform, new Vector3(28f, 2.2f, 0f), new Vector3(1.2f, 4.4f, 56f), palette.WallCutout, true);

            // Interior cutout buildings (Forge, Manor, Market Hall, Watchhouse)
            CreatePrimitiveBox("Building_Forge_N", wallsRoot.transform, new Vector3(-16f, 2.2f, 8f), new Vector3(10f, 4.4f, 1.2f), palette.WallCutout, true);
            CreatePrimitiveBox("Building_Forge_S", wallsRoot.transform, new Vector3(-16f, 2.2f, -2f), new Vector3(10f, 4.4f, 1.2f), palette.WallCutout, true);
            CreatePrimitiveBox("Building_Forge_W", wallsRoot.transform, new Vector3(-21f, 2.2f, 3f), new Vector3(1.2f, 4.4f, 11.2f), palette.WallCutout, true);

            CreatePrimitiveBox("Building_Manor_S", wallsRoot.transform, new Vector3(0f, 2.6f, 16f), new Vector3(14f, 5.2f, 1.2f), palette.WallCutout, true);
            CreatePrimitiveBox("Building_Manor_W", wallsRoot.transform, new Vector3(-7f, 2.6f, 20f), new Vector3(1.2f, 5.2f, 8f), palette.WallCutout, true);
            CreatePrimitiveBox("Building_Manor_E", wallsRoot.transform, new Vector3(7f, 2.6f, 20f), new Vector3(1.2f, 5.2f, 8f), palette.WallCutout, true);

            CreatePrimitiveBox("Building_Market_N", wallsRoot.transform, new Vector3(16f, 2.2f, 9f), new Vector3(9f, 4.4f, 1.2f), palette.WallCutout, true);
            CreatePrimitiveBox("Building_Market_E", wallsRoot.transform, new Vector3(20.5f, 2.2f, 4f), new Vector3(1.2f, 4.4f, 10f), palette.WallCutout, true);

            CreatePrimitiveBox("Building_Watch_S", wallsRoot.transform, new Vector3(12f, 2.2f, -12f), new Vector3(8f, 4.4f, 1.2f), palette.WallCutout, true);
            CreatePrimitiveBox("Building_Watch_W", wallsRoot.transform, new Vector3(8f, 2.2f, -16f), new Vector3(1.2f, 4.4f, 8f), palette.WallCutout, true);

            // Low cover blocks
            GameObject coverRoot = new GameObject("CoverVolumes");
            coverRoot.transform.SetParent(envRoot.transform, false);
            Vector3[] coverPositions = new Vector3[]
            {
                new Vector3(-5f, 0.55f, -5f),
                new Vector3(5f, 0.55f, -4f),
                new Vector3(-4f, 0.55f, 10f),
                new Vector3(10f, 0.55f, -2f)
            };
            for (int i = 0; i < coverPositions.Length; i++)
            {
                GameObject cGo = CreatePrimitiveBox("Cover_" + i, coverRoot.transform, coverPositions[i], new Vector3(3.6f, 1.1f, 1.1f), palette.CoverVolume, true);
                CoverVolume cv = cGo.AddComponent<CoverVolume>();
                cv.HalfExtents = new Vector3(2.2f, 1.2f, 1.1f);
            }

            // 3. Stealth Volumes (6 LanternNodes, 4 ShadowVolumes, 2 NoiseMaskZones, 3 HidingSpots, 2 CrowdZones)
            GameObject stealthRoot = new GameObject("StealthVolumes");

            // 6 LanternNodes (hard invariant: LightShadows.None)
            Vector3[] lanternPositions = new Vector3[]
            {
                new Vector3(-8f, 0f, -6f),
                new Vector3(8f, 0f, -6f),
                new Vector3(-9f, 0f, 12f),
                new Vector3(9f, 0f, 12f),
                new Vector3(0f, 0f, 2f),
                new Vector3(0f, 0f, 22f)
            };
            for (int i = 0; i < lanternPositions.Length; i++)
            {
                GameObject lGo = new GameObject("LanternNode_" + i);
                lGo.transform.SetParent(stealthRoot.transform, false);
                lGo.transform.position = lanternPositions[i];

                GameObject post = CreatePrimitiveBox("Post", lGo.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.22f, 2.2f, 0.22f), palette.WallCutout, false);
                post.transform.localPosition = new Vector3(0f, 1.1f, 0f);

                GameObject bulb = CreatePrimitiveBox("Bulb", lGo.transform, new Vector3(0f, 2.35f, 0f), new Vector3(0.38f, 0.38f, 0.38f), palette.LanternOn, false);
                bulb.transform.localPosition = new Vector3(0f, 2.35f, 0f);

                GameObject lightGo = new GameObject("PointLight");
                lightGo.transform.SetParent(lGo.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 2.5f, 0f);
                Light pt = lightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.shadows = LightShadows.None;
                pt.range = LanternNode.DefaultRange;
                pt.intensity = 4.2f;
                pt.color = new Color(1.0f, 0.80f, 0.45f, 1f);

                ShadowVolume sv = lGo.AddComponent<ShadowVolume>();
                sv.UseBox = false;
                sv.Radius = LanternNode.DefaultRange;
                sv.IsActive = false;

                LanternNode node = lGo.AddComponent<LanternNode>();
                node.PointLight = pt;
                node.ShadowZone = sv;
                node.LightRange = LanternNode.DefaultRange;
                node.IsLit = true;
                node.ConfigureLightInvariant();
            }

            // 4 ShadowVolumes
            Vector3[] shadowPositions = new Vector3[]
            {
                new Vector3(-16f, 0.02f, -9f),
                new Vector3(-12f, 0.02f, 18f),
                new Vector3(16f, 0.02f, 16f),
                new Vector3(18f, 0.02f, -18f)
            };
            for (int i = 0; i < shadowPositions.Length; i++)
            {
                GameObject sGo = CreateFloorMarker("ShadowVolume_" + i, stealthRoot.transform, shadowPositions[i], new Vector3(7f, 0.04f, 6f), palette.ShadowZone);
                ShadowVolume sv = sGo.AddComponent<ShadowVolume>();
                sv.UseBox = true;
                sv.HalfExtents = new Vector3(3.5f, 2.0f, 3.0f);
                sv.IsActive = true;
            }

            // 2 NoiseMaskZones (Forge & Bell Tower)
            GameObject forgeMask = CreateFloorMarker("NoiseMask_Forge", stealthRoot.transform, new Vector3(-15f, 0.03f, 3f), new Vector3(10f, 0.04f, 10f), palette.NoiseMaskZone);
            NoiseMaskZone forgeZone = forgeMask.AddComponent<NoiseMaskZone>();
            forgeZone.ZoneLabel = "Forge";
            forgeZone.Radius = 7.5f;
            forgeZone.MaskFactor = 0.5f;

            GameObject bellMask = CreateFloorMarker("NoiseMask_BellTower", stealthRoot.transform, new Vector3(16f, 0.03f, 4f), new Vector3(9f, 0.04f, 9f), palette.NoiseMaskZone);
            NoiseMaskZone bellZone = bellMask.AddComponent<NoiseMaskZone>();
            bellZone.ZoneLabel = "Bell Tower";
            bellZone.Radius = 7.0f;
            bellZone.MaskFactor = 0.5f;

            // 3 HidingSpots
            Vector3[] hidingPositions = new Vector3[]
            {
                new Vector3(-11f, 0.7f, 4f),
                new Vector3(2f, 0.7f, 14f),
                new Vector3(13f, 0.7f, -9f)
            };
            for (int i = 0; i < hidingPositions.Length; i++)
            {
                GameObject hGo = CreatePrimitiveBox("HidingSpot_" + i, stealthRoot.transform, hidingPositions[i], new Vector3(1.4f, 1.4f, 1.4f), palette.HidingSpot, false);
                HidingSpot hs = hGo.AddComponent<HidingSpot>();
                hs.InteractRadius = 2.0f;
                hs.Capacity = 2;
            }

            // 2 CrowdZones
            Vector3[] crowdPositions = new Vector3[]
            {
                new Vector3(0f, 0.025f, -12f),
                new Vector3(14f, 0.025f, 1f)
            };
            for (int i = 0; i < crowdPositions.Length; i++)
            {
                GameObject czGo = CreateFloorMarker("CrowdZone_" + i, stealthRoot.transform, crowdPositions[i], new Vector3(9f, 0.04f, 9f), palette.CrowdZone);
                CrowdZone cz = czGo.AddComponent<CrowdZone>();
                cz.Radius = 5.0f;
                cz.MinCivilians = 3;
                cz.CivilianCheckRadius = 3.5f;
            }

            // 3b. Phase 3 Recovery Anchors (4) & Security Adaptation Slot Markers (6)
            GameObject p3Root = new GameObject("Phase3Anchors");
            GameObject anchorsRoot = new GameObject("RecoveryAnchors");
            anchorsRoot.transform.SetParent(p3Root.transform, false);

            RecoveryAnchor[] recoveryAnchors = new RecoveryAnchor[4];
            recoveryAnchors[0] = CreateRecoveryAnchor(anchorsRoot.transform, "Anchor_SafeHaven", RecoveryKind.SafeHaven, "Safe Haven", new Vector3(-23f, 0f, -23f), 45f, palette.Companion);
            recoveryAnchors[1] = CreateRecoveryAnchor(anchorsRoot.transform, "Anchor_Hospital", RecoveryKind.Hospital, "Village Clinic", new Vector3(23f, 0f, -23f), -45f, palette.Player);
            recoveryAnchors[2] = CreateRecoveryAnchor(anchorsRoot.transform, "Anchor_FriendHouse", RecoveryKind.FriendHouse, "Friendly House", new Vector3(-23f, 0f, 19f), 120f, palette.PreviewGreen);
            recoveryAnchors[3] = CreateRecoveryAnchor(anchorsRoot.transform, "Anchor_GangDetention", RecoveryKind.GangDetention, "Gang Detention", new Vector3(23f, 0f, 22f), -135f, palette.GuardLockdown);

            GameObject secRoot = new GameObject("SecuritySlots");
            secRoot.transform.SetParent(p3Root.transform, false);

            SecuritySlotMarker[] securityMarkers = new SecuritySlotMarker[6];
            securityMarkers[0] = CreateBarricadeSlot(secRoot.transform, "SecSlot_Barricade_WestLane", BreachKind.Night, 0, "West Lane Barricade", new Vector3(-11f, 0f, -15f), 0f, new Vector3(2.8f, 1.4f, 0.7f), palette.CoverVolume);
            securityMarkers[1] = CreateBarricadeSlot(secRoot.transform, "SecSlot_Barricade_NorthGate", BreachKind.Lockpick, 1, "North Gate Barricade", new Vector3(0f, 0f, 25f), 0f, new Vector3(3.0f, 1.4f, 0.7f), palette.CoverVolume);
            securityMarkers[2] = CreateBarricadeSlot(secRoot.transform, "SecSlot_Barricade_EastLane", BreachKind.Crowd, 2, "East Lane Barricade", new Vector3(18f, 0f, -5f), 90f, new Vector3(2.8f, 1.4f, 0.7f), palette.CoverVolume);
            securityMarkers[3] = CreateExtraLanternSlot(secRoot.transform, "SecSlot_Lantern_Sewer", BreachKind.Sewer, 0, "Sewer Extra Lantern", new Vector3(-18f, 0f, 12f), palette.WallCutout, palette.LanternOn);
            securityMarkers[4] = CreateExtraLanternSlot(secRoot.transform, "SecSlot_Lantern_Rooftop", BreachKind.Rooftop, 1, "Rooftop Extra Lantern", new Vector3(4f, 0f, 13.5f), palette.WallCutout, palette.LanternOn);
            securityMarkers[5] = CreateArmoredSlot(secRoot.transform, "SecSlot_Armored_Manor", BreachKind.Disguise, 0, "Manor Armored Post", new Vector3(-4f, 0f, 19f), palette.GuardArmored);

            // 4. Bake NavMesh BEFORE acquiring agents so Warp / sample checks succeed cleanly.
            //    Barricade NavMeshObstacles are disabled at rest & carve only when activated.
            surface.BuildNavMesh();

            // 5. CoreSystems singleton host (frozen Worker 1 + Worker 2 + Worker 3 components)
            GameObject systemsGo = new GameObject("CoreSystems");

            SimBridge bridge = systemsGo.AddComponent<SimBridge>();
            bridge.MaterialPalette = palette;

            InputRouter inputRouter = systemsGo.AddComponent<InputRouter>();
            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputAsset != null)
            {
                inputRouter.Asset = inputAsset;
            }
            else
            {
                Debug.LogWarning("[WhiteboxVillageBuilder] Missing InputActionAsset at " + InputActionsPath);
            }

            SoundField soundField = systemsGo.AddComponent<SoundField>();
            soundField.SetBridge(bridge);

            NavPathBudget pathBudget = systemsGo.AddComponent<NavPathBudget>();

            CharacterViewPool pool = systemsGo.AddComponent<CharacterViewPool>();
            pool.SetPalette(palette);
            pool.PrewarmIfNeeded();

            WallCutoutController cutout = systemsGo.AddComponent<WallCutoutController>();
            cutout.SetTargetCamera(cam);

            // Attach Phase 2/3 MonoBehaviours (W3 SocialWeb* wired by exact type name so W2/W3 compile independently).
            systemsGo.AddComponent<PlayerMotor>();
            PartyController party = systemsGo.AddComponent<PartyController>();
            systemsGo.AddComponent<UniversalActionExecutor>();
            systemsGo.AddComponent<TacticalPlanner>();
            systemsGo.AddComponent<TacticalPreviewRenderer>();
            systemsGo.AddComponent<GreyboxHud>();

            SaveLoadController saveLoad = systemsGo.AddComponent<SaveLoadController>();
            saveLoad.Bridge = bridge;

            VillageLiveSyncController liveSync = systemsGo.AddComponent<VillageLiveSyncController>();
            liveSync.Bridge = bridge;
            liveSync.Pool = pool;
            liveSync.PathBudget = pathBudget;
            liveSync.MainCam = cam;
            liveSync.Palette = palette;
            liveSync.TargetResidentCount = TotalExpectedActiveNpcs;

            SecurityAdaptationController secAdapt = systemsGo.AddComponent<SecurityAdaptationController>();
            secAdapt.Bridge = bridge;
            secAdapt.Slots = securityMarkers;

            PlayerDefeatController defeat = systemsGo.AddComponent<PlayerDefeatController>();
            defeat.Bridge = bridge;
            defeat.Party = party;
            defeat.Sound = soundField;
            defeat.SaveLoad = saveLoad;
            defeat.LiveSync = liveSync;
            defeat.SecurityAdaptation = secAdapt;
            defeat.Anchors = recoveryAnchors;

            TryAddComponentByName(systemsGo, "Core.Presentation.SocialWebPools, Core.Presentation");
            TryAddComponentByName(systemsGo, "Core.Presentation.SocialWebGraphView, Core.Presentation");
            TryAddComponentByName(systemsGo, "Core.Presentation.SocialWebInspectorPanel, Core.Presentation");
            TryAddComponentByName(systemsGo, "Core.Presentation.SocialWebController, Core.Presentation");

            // 6. Populate 48 pooled characters from the 96-slot pool (1 Player + 2 Companions + 6 Guards + 39 Civilians = 48)
            int nextCharIdx = 0;

            CharacterViewRig playerRig = pool.Acquire(CharacterRole.Player, nextCharIdx, 1000 + nextCharIdx, new Vector3(0f, 0f, -18f), Quaternion.identity, false, true);
            nextCharIdx++;
            if (playerRig != null)
            {
                cutout.SetPlayerTarget(playerRig.transform);
            }

            // 2 Companions flanking player
            pool.Acquire(CharacterRole.Companion, nextCharIdx, 1000 + nextCharIdx, new Vector3(-2.4f, 0f, -18.8f), Quaternion.identity, false, true);
            nextCharIdx++;
            pool.Acquire(CharacterRole.Companion, nextCharIdx, 1000 + nextCharIdx, new Vector3(2.4f, 0f, -18.8f), Quaternion.identity, false, true);
            nextCharIdx++;

            // 6 Guards (4 normal + 2 armored) with dual-depth VisionConeSensor + 4-state GuardAwarenessController
            Vector3[] guardSpawns = new Vector3[]
            {
                new Vector3(-8f, 0f, -1f),
                new Vector3(6f, 0f, 0f),
                new Vector3(-6f, 0f, 10f),
                new Vector3(11f, 0f, 12f),
                new Vector3(-2f, 0f, 12f), // Armored #1 (Manor approach)
                new Vector3(3f, 0f, 22f)   // Armored #2 (Inner gate)
            };
            bool[] guardArmored = new bool[] { false, false, false, false, true, true };
            int obstacleMask = LayerMask.GetMask("Default");

            for (int g = 0; g < guardSpawns.Length; g++)
            {
                Vector3 sp = guardSpawns[g];
                CharacterViewRig gRig = pool.Acquire(CharacterRole.Guard, nextCharIdx, 2000 + g, sp, Quaternion.Euler(0f, 180f, 0f), guardArmored[g], true);
                if (gRig != null)
                {
                    VisionConeSensor sensor = gRig.gameObject.AddComponent<VisionConeSensor>();
                    sensor.ObstacleMask = obstacleMask == 0 ? ~0 : obstacleMask;
                    sensor.SetMaterials(palette.ConeNear, palette.ConeFar);
                    sensor.EnsureMesh();

                    GuardAwarenessController ctrl = gRig.gameObject.AddComponent<GuardAwarenessController>();
                    Vector3[] wps = new Vector3[]
                    {
                        sp,
                        sp + new Vector3((g % 2 == 0) ? 5f : -5f, 0f, 0f),
                        sp + new Vector3((g % 2 == 0) ? 5f : -5f, 0f, 4f)
                    };
                    ctrl.Initialize(
                        gRig,
                        sensor,
                        bridge,
                        pathBudget,
                        soundField,
                        palette,
                        playerRig != null ? playerRig.transform : null,
                        nextCharIdx,
                        guardArmored[g],
                        wps);
                }
                nextCharIdx++;
            }

            // 39 Civilians (48 total active rigs in pool of 96), including clusters inside both CrowdZones
            // CrowdZone 0 center: (0, -12), CrowdZone 1 center: (14, 1)
            Vector3[] civSpawns = new Vector3[]
            {
                // CrowdZone 0 cluster (6)
                new Vector3(-1.5f, 0f, -12.0f), new Vector3(1.5f, 0f, -11.5f), new Vector3(0.0f, 0f, -10.5f),
                new Vector3(-2.2f, 0f, -13.2f), new Vector3(2.2f, 0f, -13.0f), new Vector3(0.5f, 0f, -13.8f),
                // CrowdZone 1 cluster (6)
                new Vector3(12.5f, 0f, 1.0f), new Vector3(15.0f, 0f, 0.5f), new Vector3(14.0f, 0f, 2.5f),
                new Vector3(13.0f, 0f, -0.5f), new Vector3(16.0f, 0f, 2.0f), new Vector3(12.0f, 0f, 2.2f),
                // Conversing pair for Eavesdrop (2)
                new Vector3(-11.5f, 0f, -6.0f), new Vector3(-10.2f, 0f, -6.0f),
                // Forge & West lane (6)
                new Vector3(-15.0f, 0f, 3.0f), new Vector3(-17.0f, 0f, 1.5f), new Vector3(-13.5f, 0f, 4.5f),
                new Vector3(-23.0f, 0f, -6.0f), new Vector3(-22.0f, 0f, -10.0f), new Vector3(-20.0f, 0f, -14.0f),
                // Central plaza & East lane (7)
                new Vector3(-4.0f, 0f, 2.0f), new Vector3(4.0f, 0f, 3.0f), new Vector3(0.0f, 0f, -2.0f),
                new Vector3(22.0f, 0f, -4.0f), new Vector3(23.0f, 0f, 6.0f), new Vector3(19.0f, 0f, -10.0f),
                new Vector3(11.0f, 0f, -19.0f),
                // North manor & outer yards (12)
                new Vector3(-13.0f, 0f, 16.0f), new Vector3(-11.0f, 0f, 21.0f), new Vector3(-15.0f, 0f, 23.0f),
                new Vector3(12.0f, 0f, 17.0f), new Vector3(16.0f, 0f, 21.0f), new Vector3(-4.0f, 0f, -22.0f),
                new Vector3(5.0f, 0f, -22.0f), new Vector3(-16.0f, 0f, -18.0f), new Vector3(15.0f, 0f, -18.0f),
                new Vector3(-24.0f, 0f, 11.0f), new Vector3(24.0f, 0f, 12.0f), new Vector3(2.0f, 0f, 7.0f)
            };

            for (int c = 0; c < civSpawns.Length; c++)
            {
                Vector3 pos = civSpawns[c];
                if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
                {
                    pos = hit.position;
                }
                CharacterViewRig cRig = pool.Acquire(CharacterRole.Civilian, nextCharIdx, 3000 + c, pos, Quaternion.identity, false, true);
                if (cRig != null && (c == 12 || c == 13))
                {
                    cRig.IsConversing = true;
                }
                nextCharIdx++;
            }

            liveSync.RebuildSlotMap();

            // 7. Save scene
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            bool parityOk = true;
            string parityReport = "skipped";
            if (verifyNodeGrid)
            {
                parityOk = NodeGridBaker.BakeAndVerify(
                    new Vector3(-32f, 0f, -32f),
                    NodeGridBaker.DefaultWidth,
                    NodeGridBaker.DefaultHeight,
                    NodeGridBaker.DefaultCellSize,
                    NodeGridBaker.DefaultAssetPath,
                    out parityReport);
            }

            Debug.Log("[WhiteboxVillageBuilder] saved=" + saved
                + ", path=" + ScenePath
                + ", poolCapacity=" + CharacterViewPool.Capacity
                + ", activeRigs=" + pool.ActiveCount
                + ", lanterns=" + lanternPositions.Length
                + ", guards=" + guardSpawns.Length
                + ", recoveryAnchors=" + recoveryAnchors.Length
                + ", securitySlots=" + securityMarkers.Length
                + ", nodeGridParity=" + (parityOk ? "PASS" : "FAIL")
                + " (" + parityReport + ")");

            return saved && parityOk;
        }

        private static GreyboxMaterialPalette BuildOrLoadMaterialPalette()
        {
            GreyboxMaterialPalette palette = AssetDatabase.LoadAssetAtPath<GreyboxMaterialPalette>(PalettePath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<GreyboxMaterialPalette>();
                AssetDatabase.CreateAsset(palette, PalettePath);
            }

            Shader cutoutShader = Shader.Find("Core/GreyboxWallCutout");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");

            if (cutoutShader == null)
            {
                Debug.LogError("[WhiteboxVillageBuilder] Shader 'Core/GreyboxWallCutout' not found! Falling back to URP/Lit.");
                cutoutShader = litShader;
            }
            if (unlitShader == null) unlitShader = litShader;

            palette.WallCutout = EnsureMaterial("Mat_WallCutout", cutoutShader, new Color(0.60f, 0.61f, 0.64f, 1f), false);
            palette.Floor = EnsureMaterial("Mat_Floor", litShader, new Color(0.28f, 0.30f, 0.32f, 1f), false);

            palette.Player = EnsureMaterial("Mat_Player", litShader, new Color(0.18f, 0.72f, 0.96f, 1f), false);
            palette.Companion = EnsureMaterial("Mat_Companion", litShader, new Color(0.22f, 0.82f, 0.56f, 1f), false);
            palette.GuardUnaware = EnsureMaterial("Mat_GuardUnaware", litShader, new Color(0.84f, 0.74f, 0.28f, 1f), false);
            palette.GuardSuspicious = EnsureMaterial("Mat_GuardSuspicious", litShader, new Color(0.96f, 0.56f, 0.14f, 1f), false);
            palette.GuardAlert = EnsureMaterial("Mat_GuardAlert", litShader, new Color(0.94f, 0.20f, 0.18f, 1f), false);
            palette.GuardLockdown = EnsureMaterial("Mat_GuardLockdown", litShader, new Color(0.55f, 0.08f, 0.12f, 1f), false);
            palette.GuardArmored = EnsureMaterial("Mat_GuardArmored", litShader, new Color(0.36f, 0.39f, 0.48f, 1f), false);
            palette.Civilian = EnsureMaterial("Mat_Civilian", litShader, new Color(0.66f, 0.64f, 0.60f, 1f), false);
            palette.Unconscious = EnsureMaterial("Mat_Unconscious", litShader, new Color(0.32f, 0.26f, 0.36f, 1f), false);

            palette.ConeNear = EnsureMaterial("Mat_ConeNear", unlitShader, new Color(0.95f, 0.22f, 0.18f, 0.42f), true);
            palette.ConeFar = EnsureMaterial("Mat_ConeFar", unlitShader, new Color(0.95f, 0.78f, 0.20f, 0.24f), true);
            palette.LanternOn = EnsureMaterial("Mat_LanternOn", unlitShader, new Color(1.0f, 0.84f, 0.36f, 1f), false);
            palette.LanternOff = EnsureMaterial("Mat_LanternOff", litShader, new Color(0.22f, 0.22f, 0.25f, 1f), false);
            palette.ShadowZone = EnsureMaterial("Mat_ShadowZone", unlitShader, new Color(0.08f, 0.10f, 0.18f, 0.48f), true);
            palette.NoiseMaskZone = EnsureMaterial("Mat_NoiseMaskZone", unlitShader, new Color(0.86f, 0.42f, 0.12f, 0.35f), true);
            palette.HidingSpot = EnsureMaterial("Mat_HidingSpot", litShader, new Color(0.38f, 0.28f, 0.18f, 1f), false);
            palette.CoverVolume = EnsureMaterial("Mat_CoverVolume", litShader, new Color(0.45f, 0.47f, 0.44f, 1f), false);
            palette.CrowdZone = EnsureMaterial("Mat_CrowdZone", unlitShader, new Color(0.24f, 0.65f, 0.52f, 0.30f), true);

            palette.PreviewGreen = EnsureMaterial("Mat_PreviewGreen", unlitShader, new Color(0.18f, 0.90f, 0.36f, 1f), false);
            palette.PreviewYellow = EnsureMaterial("Mat_PreviewYellow", unlitShader, new Color(0.98f, 0.82f, 0.16f, 1f), false);
            palette.PreviewRed = EnsureMaterial("Mat_PreviewRed", unlitShader, new Color(0.96f, 0.20f, 0.18f, 1f), false);

            EditorUtility.SetDirty(palette);
            return palette;
        }

        private static Material EnsureMaterial(string name, Shader shader, Color color, bool transparent)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            // Reset keywords cleanly so zero m_InvalidKeywords can linger.
            mat.shaderKeywords = System.Array.Empty<string>();

            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 1);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreatePrimitiveBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.isStatic = false; // SRP Batcher ON, Static Batching OFF.
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            if (!withCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }

            return go;
        }

        private static GameObject CreateFloorMarker(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = CreatePrimitiveBox(name, parent, pos, scale, mat, false);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.receiveShadows = false;
            }
            return go;
        }

        private static RecoveryAnchor CreateRecoveryAnchor(Transform parent, string name, RecoveryKind kind, string label, Vector3 pos, float yaw, Material markerMat)
        {
            GameObject go = new GameObject(name);
            go.isStatic = false;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            RecoveryAnchor anchor = go.AddComponent<RecoveryAnchor>();
            anchor.Kind = kind;
            anchor.Label = label;
            anchor.IsUnlocked = true;
            anchor.SpawnYaw = yaw;

            CreateFloorMarker("Pad", go.transform, pos + new Vector3(0f, 0.03f, 0f), new Vector3(3.2f, 0.04f, 3.2f), markerMat);
            return anchor;
        }

        private static SecuritySlotMarker CreateBarricadeSlot(Transform parent, string name, BreachKind breachKind, short zoneId, string label, Vector3 pos, float yaw, Vector3 size, Material mat)
        {
            GameObject go = new GameObject(name);
            go.isStatic = false;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject visual = CreatePrimitiveBox("BarricadeMesh", go.transform, Vector3.zero, size, mat, true);
            visual.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.SetActive(false);

            NavMeshObstacle obs = go.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, size.y * 0.5f, 0f);
            obs.size = size;
            obs.carving = true;
            obs.carveOnlyStationary = true;
            obs.enabled = false;

            SecuritySlotMarker marker = go.AddComponent<SecuritySlotMarker>();
            marker.BreachKind = breachKind;
            marker.ZoneId = zoneId;
            marker.SlotKind = SecuritySlotKind.Barricade;
            marker.Label = label;
            marker.VisualRoot = visual;
            marker.Obstacle = obs;
            marker.EnforceInvariants();
            return marker;
        }

        private static SecuritySlotMarker CreateExtraLanternSlot(Transform parent, string name, BreachKind breachKind, short zoneId, string label, Vector3 pos, Material postMat, Material bulbMat)
        {
            GameObject go = new GameObject(name);
            go.isStatic = false;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            GameObject visual = new GameObject("LanternVisual");
            visual.isStatic = false;
            visual.transform.SetParent(go.transform, false);

            GameObject post = CreatePrimitiveBox("Post", visual.transform, Vector3.zero, new Vector3(0.22f, 2.2f, 0.22f), postMat, false);
            post.transform.localPosition = new Vector3(0f, 1.1f, 0f);

            GameObject bulb = CreatePrimitiveBox("Bulb", visual.transform, Vector3.zero, new Vector3(0.36f, 0.36f, 0.36f), bulbMat, false);
            bulb.transform.localPosition = new Vector3(0f, 2.35f, 0f);

            GameObject lightGo = new GameObject("PointLight");
            lightGo.isStatic = false;
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            Light pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.shadows = LightShadows.None;
            pt.range = 8.5f;
            pt.intensity = 3.8f;
            pt.color = new Color(1.0f, 0.72f, 0.35f, 1f);
            pt.enabled = false;

            visual.SetActive(false);

            SecuritySlotMarker marker = go.AddComponent<SecuritySlotMarker>();
            marker.BreachKind = breachKind;
            marker.ZoneId = zoneId;
            marker.SlotKind = SecuritySlotKind.ExtraLantern;
            marker.Label = label;
            marker.VisualRoot = visual;
            marker.ExtraLight = pt;
            marker.EnforceInvariants();
            return marker;
        }

        private static SecuritySlotMarker CreateArmoredSlot(Transform parent, string name, BreachKind breachKind, short zoneId, string label, Vector3 pos, Material mat)
        {
            GameObject go = new GameObject(name);
            go.isStatic = false;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            GameObject visual = CreatePrimitiveBox("ArmoredPostMarker", go.transform, Vector3.zero, new Vector3(0.9f, 1.8f, 0.9f), mat, false);
            visual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            visual.SetActive(false);

            SecuritySlotMarker marker = go.AddComponent<SecuritySlotMarker>();
            marker.BreachKind = breachKind;
            marker.ZoneId = zoneId;
            marker.SlotKind = SecuritySlotKind.ArmoredReinforcement;
            marker.Label = label;
            marker.VisualRoot = visual;
            marker.EnforceInvariants();
            return marker;
        }

        private static void TryAddComponentByName(GameObject host, string assemblyQualifiedName)
        {
            Type t = Type.GetType(assemblyQualifiedName);
            if (t != null && host.GetComponent(t) == null)
            {
                host.AddComponent(t);
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string leaf = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
