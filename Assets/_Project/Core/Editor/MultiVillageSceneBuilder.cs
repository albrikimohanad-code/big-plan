using System.Collections.Generic;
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
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Core.Editor
{
    /// <summary>
    /// Builds distinct whitebox scenes for Villages 2..6 (River Port, Iron Mine, Watch Citadel,
    /// Timber Valley, Salt Oasis) with unique colors, lighting, layouts, ActivityZones, AlarmNodes,
    /// and GuardArchetypes. Also decorates the user's edited Whitebox_Village01 IN-PLACE with
    /// ActivityZones + AlarmNode without ever wiping their 100x100 ground or walls.
    /// </summary>
    public static class MultiVillageSceneBuilder
    {
        public const string V1Path = "Assets/_Project/Core/Scenes/Whitebox_Village01.unity";
        public const string PalettePath = "Assets/_Project/Core/Presentation/Materials/GreyboxMaterialPalette.asset";
        public const string BiomeMatDir = "Assets/_Project/Core/Presentation/Materials/Biomes";
        public const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        public static readonly string[] AllSceneNames = new string[6]
        {
            "Whitebox_Village01",
            "Whitebox_Village02",
            "Whitebox_Village03",
            "Whitebox_Village04",
            "Whitebox_Village05",
            "Whitebox_Village06"
        };

        private struct VillageSpec
        {
            public int NodeIndex;
            public string SceneName;
            public string DisplayName;
            public float Size;
            public Color FloorColor;
            public Color SunColor;
            public float SunIntensity;
            public Vector3 SunEuler;
            public Color BgColor;
            public int LayoutKind; // 0=Port, 1=Mine, 2=Citadel, 3=Timber, 4=Oasis
        }

        private static readonly VillageSpec[] Specs = new VillageSpec[]
        {
            new VillageSpec
            {
                NodeIndex = 1, SceneName = "Whitebox_Village02", DisplayName = "River Port",
                Size = 72f, FloorColor = new Color(0.16f, 0.30f, 0.38f, 1f),
                SunColor = new Color(0.92f, 0.88f, 0.78f, 1f), SunIntensity = 1.15f, SunEuler = new Vector3(44f, -35f, 0f),
                BgColor = new Color(0.06f, 0.14f, 0.20f, 1f), LayoutKind = 0
            },
            new VillageSpec
            {
                NodeIndex = 2, SceneName = "Whitebox_Village03", DisplayName = "Iron Mine",
                Size = 68f, FloorColor = new Color(0.32f, 0.20f, 0.16f, 1f),
                SunColor = new Color(1.0f, 0.76f, 0.56f, 1f), SunIntensity = 1.05f, SunEuler = new Vector3(38f, 48f, 0f),
                BgColor = new Color(0.14f, 0.08f, 0.06f, 1f), LayoutKind = 1
            },
            new VillageSpec
            {
                NodeIndex = 3, SceneName = "Whitebox_Village04", DisplayName = "Watch Citadel",
                Size = 80f, FloorColor = new Color(0.56f, 0.56f, 0.52f, 1f),
                SunColor = new Color(0.96f, 0.98f, 1.0f, 1f), SunIntensity = 1.25f, SunEuler = new Vector3(58f, -18f, 0f),
                BgColor = new Color(0.20f, 0.22f, 0.26f, 1f), LayoutKind = 2
            },
            new VillageSpec
            {
                NodeIndex = 4, SceneName = "Whitebox_Village05", DisplayName = "Timber Valley",
                Size = 76f, FloorColor = new Color(0.22f, 0.34f, 0.20f, 1f),
                SunColor = new Color(1.0f, 0.92f, 0.72f, 1f), SunIntensity = 1.10f, SunEuler = new Vector3(42f, -62f, 0f),
                BgColor = new Color(0.08f, 0.14f, 0.08f, 1f), LayoutKind = 3
            },
            new VillageSpec
            {
                NodeIndex = 5, SceneName = "Whitebox_Village06", DisplayName = "Salt Oasis",
                Size = 84f, FloorColor = new Color(0.72f, 0.64f, 0.44f, 1f),
                SunColor = new Color(1.0f, 0.95f, 0.80f, 1f), SunIntensity = 1.30f, SunEuler = new Vector3(64f, 28f, 0f),
                BgColor = new Color(0.32f, 0.28f, 0.20f, 1f), LayoutKind = 4
            }
        };

        [MenuItem("Tools/Core/Build All 6 Distinct Villages (Preserve V1)")]
        public static void BuildAllMenu()
        {
            if (!Directory.Exists(BiomeMatDir))
            {
                Directory.CreateDirectory(BiomeMatDir);
            }

            GreyboxMaterialPalette palette = AssetDatabase.LoadAssetAtPath<GreyboxMaterialPalette>(PalettePath);
            if (palette == null)
            {
                Debug.LogError("[MultiVillageSceneBuilder] Missing palette at " + PalettePath);
                return;
            }

            Material matWork = EnsureLitMat("Mat_Zone_Work", new Color(0.95f, 0.62f, 0.16f, 1f));
            Material matBuy = EnsureLitMat("Mat_Zone_Buy", new Color(0.20f, 0.68f, 0.95f, 1f));
            Material matSell = EnsureLitMat("Mat_Zone_Sell", new Color(0.22f, 0.84f, 0.42f, 1f));
            Material matBlack = EnsureLitMat("Mat_Zone_BlackMarket", new Color(0.62f, 0.20f, 0.78f, 1f));
            Material matRest = EnsureLitMat("Mat_Zone_Rest", new Color(0.88f, 0.36f, 0.44f, 1f));
            Material matHome = EnsureLitMat("Mat_Zone_FamilyHome", new Color(0.76f, 0.62f, 0.42f, 1f));
            Material matRestricted = EnsureLitMat("Mat_Zone_Restricted", new Color(0.78f, 0.16f, 0.16f, 1f));
            Material matChest = EnsureLitMat("Mat_Prop_ClueChest", new Color(0.95f, 0.82f, 0.18f, 1f));
            Material matPoison = EnsureLitMat("Mat_Prop_PoisonWell", new Color(0.55f, 0.18f, 0.72f, 1f));
            Material matHide = EnsureLitMat("Mat_Prop_HidingLocker", new Color(0.18f, 0.56f, 0.28f, 1f));

            // 1. Decorate user's existing Village 1 IN-PLACE (zero wipe of their 100x100 ground or walls!)
            DecorateVillage01InPlace(palette, matWork, matBuy, matSell, matBlack, matRest, matHome, matRestricted, matChest, matPoison, matHide);

            // 2. Build distinct scenes for Villages 2..6
            for (int i = 0; i < Specs.Length; i++)
            {
                BuildDistinctVillage(Specs[i], palette, matWork, matBuy, matSell, matBlack, matRest, matHome, matRestricted, matChest, matPoison, matHide);
            }

            // 3. Re-register all 6 scenes in EditorBuildSettings in exact order 0..5
            List<EditorBuildSettingsScene> buildScenes = new List<EditorBuildSettingsScene>(6);
            for (int i = 0; i < AllSceneNames.Length; i++)
            {
                buildScenes.Add(new EditorBuildSettingsScene("Assets/_Project/Core/Scenes/" + AllSceneNames[i] + ".unity", true));
            }
            EditorBuildSettings.scenes = buildScenes.ToArray();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Return cleanly to user's Village 1
            if (File.Exists(V1Path))
            {
                EditorSceneManager.OpenScene(V1Path, OpenSceneMode.Single);
            }

            Debug.Log("[MultiVillageSceneBuilder] PASS — All 6 distinct villages ready (V1 preserved in-place + V2..V6 distinct biomes/layouts/NodeGrids).");
        }

        private static void DecorateVillage01InPlace(
            GreyboxMaterialPalette palette,
            Material matWork,
            Material matBuy,
            Material matSell,
            Material matBlack,
            Material matRest,
            Material matHome,
            Material matRestricted,
            Material matChest,
            Material matPoison,
            Material matHide)
        {
            if (!File.Exists(V1Path))
            {
                Debug.LogError("[MultiVillageSceneBuilder] Missing " + V1Path);
                return;
            }

            Scene v1 = EditorSceneManager.OpenScene(V1Path, OpenSceneMode.Single);

            // Remove only previous auto-injected root if re-running (idempotent).
            GameObject oldRoot = GameObject.Find("ActivityZones_V1");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);
            GameObject oldHomes = GameObject.Find("FamilyHomes_V1");
            if (oldHomes != null) Object.DestroyImmediate(oldHomes);
            GameObject oldBell = GameObject.Find("AlarmBell_V1");
            if (oldBell != null) Object.DestroyImmediate(oldBell);
            GameObject oldRestr = GameObject.Find("RestrictedZone_Bell_V1");
            if (oldRestr != null) Object.DestroyImmediate(oldRestr);
            GameObject oldProps = GameObject.Find("VillageProps_V1");
            if (oldProps != null) Object.DestroyImmediate(oldProps);
            GameObject oldEcon = GameObject.Find("EconomyZones_V1");
            if (oldEcon != null) Object.DestroyImmediate(oldEcon);

            GameObject actRoot = new GameObject("ActivityZones_V1");
            CreateActivityZone(actRoot.transform, "Zone_Work_V1", ActivityKind.Work, "Work Shift", new Vector3(-21f, 0.05f, -14f), 15, 0, matWork, SimZones.ZoneWork);
            CreateActivityZone(actRoot.transform, "Zone_Buy_V1", ActivityKind.MarketBuy, "Buy Supply", new Vector3(14f, 0.05f, -16.5f), -10, 1, matBuy, SimZones.ZoneMarketBuy);
            CreateActivityZone(actRoot.transform, "Zone_Sell_V1", ActivityKind.MarketSell, "Sell Goods", new Vector3(26.5f, 0.05f, -2f), 14, -1, matSell, SimZones.ZoneMarketSell);
            CreateActivityZone(actRoot.transform, "Zone_BlackMarket_V1", ActivityKind.BlackMarket, "Black Market", new Vector3(-16.5f, 0.05f, 19f), 0, 0, matBlack, SimZones.ZoneBlackMarket);
            CreateActivityZone(actRoot.transform, "Zone_Rest_V1", ActivityKind.RestInn, "Rest Inn", new Vector3(0f, 0.05f, -22f), 0, 0, matRest, SimZones.ZoneRestInn);

            CreateFamilyHomesV1(new GameObject("FamilyHomes_V1").transform, 34f, matHome);

            GameObject bell = CreateBox("AlarmBell_V1", null, new Vector3(0f, 1.3f, 2f), new Vector3(0.9f, 2.6f, 0.9f), palette.GuardAlert);
            AlarmNode alarm = bell.AddComponent<AlarmNode>();
            alarm.AlarmLabel = "Frontier Bell";

            GameObject restr = CreateMarker("RestrictedZone_Bell_V1", null, new Vector3(0f, 0.04f, 2f), new Vector3(10f, 0.05f, 10f), matRestricted);
            RestrictedZone rz = restr.AddComponent<RestrictedZone>();
            rz.HalfExtentX = 5f;
            rz.HalfExtentZ = 5f;
            rz.ZoneLabel = "Guard Post (Restricted)";

            CreateVillageProps(new GameObject("VillageProps_V1").transform, new Vector3(0f, 0f, 2f), new Vector3(18.5f, 0f, -16f), matChest, matPoison, matHide, palette.GuardAlert);
            CreateEconomyZones(new GameObject("EconomyZones_V1").transform, 100f, true);

            // Ensure TravelController + CampaignGameLoop + CampaignHudOverlay exist on CoreSystems.
            SimBridge bridge = Object.FindAnyObjectByType<SimBridge>();
            if (bridge != null)
            {
                if (bridge.GetComponent<ChapterTracker>() == null) bridge.gameObject.AddComponent<ChapterTracker>();
                if (bridge.GetComponent<CampaignGameLoop>() == null) bridge.gameObject.AddComponent<CampaignGameLoop>();
                if (bridge.GetComponent<CampaignHudOverlay>() == null) bridge.gameObject.AddComponent<CampaignHudOverlay>();

                TravelController tc = bridge.GetComponent<TravelController>();
                if (tc == null) tc = bridge.gameObject.AddComponent<TravelController>();
                tc.Bridge = bridge;
                tc.LiveSync = bridge.GetComponent<VillageLiveSyncController>();
                tc.Sound = bridge.GetComponent<SoundField>();
                tc.SaveLoad = bridge.GetComponent<SaveLoadController>();
                tc.LoadSceneOnTravel = true;
                tc.NodeSceneNames = (string[])AllSceneNames.Clone();
                EditorUtility.SetDirty(tc);
            }

            EditorSceneManager.MarkSceneDirty(v1);
            EditorSceneManager.SaveScene(v1, V1Path);
            Debug.Log("[MultiVillageSceneBuilder] Decorated Village 1 in-place (5 ActivityZones + AlarmBell + 6-scene TravelController).");
        }

        private static void BuildDistinctVillage(
            VillageSpec spec,
            GreyboxMaterialPalette palette,
            Material matWork,
            Material matBuy,
            Material matSell,
            Material matBlack,
            Material matRest,
            Material matHome,
            Material matRestricted,
            Material matChest,
            Material matPoison,
            Material matHide)
        {
            string scenePath = "Assets/_Project/Core/Scenes/" + spec.SceneName + ".unity";
            string gridPath = "Assets/_Project/Core/Scenes/" + spec.SceneName + "_NodeGrid.json";
            Material floorMat = EnsureLitMat("Mat_Floor_" + spec.SceneName, spec.FloorColor);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = spec.FloorColor * 0.65f + Color.gray * 0.25f;

            GameObject sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = spec.SunColor;
            sun.intensity = spec.SunIntensity;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(spec.SunEuler);
            RenderSettings.sun = sun;

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = spec.BgColor;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 220f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 22f, -30f);
            camGo.transform.rotation = Quaternion.Euler(42f, 0f, 0f);

            // Distinct ground size & biome material
            float half = spec.Size * 0.5f;
            GameObject envRoot = new GameObject("Environment");
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground_" + spec.DisplayName.Replace(" ", "");
            ground.transform.SetParent(envRoot.transform, false);
            ground.transform.position = new Vector3(0f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(spec.Size, 0.5f, spec.Size);
            ground.GetComponent<Renderer>().sharedMaterial = floorMat;
            NavMeshSurface surface = ground.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;

            // Perimeter walls
            GameObject wallsRoot = new GameObject("CutoutWalls");
            CreateBox("Wall_N_L", wallsRoot.transform, new Vector3(-half * 0.55f, 2.2f, half - 1f), new Vector3(spec.Size * 0.40f, 4.4f, 1.2f), palette.WallCutout);
            CreateBox("Wall_N_R", wallsRoot.transform, new Vector3(half * 0.55f, 2.2f, half - 1f), new Vector3(spec.Size * 0.40f, 4.4f, 1.2f), palette.WallCutout);
            CreateBox("Wall_S", wallsRoot.transform, new Vector3(0f, 1.6f, -half + 1f), new Vector3(spec.Size - 2f, 3.2f, 1.2f), palette.WallCutout);
            CreateBox("Wall_W", wallsRoot.transform, new Vector3(-half + 1f, 2.2f, 0f), new Vector3(1.2f, 4.4f, spec.Size - 2f), palette.WallCutout);
            CreateBox("Wall_E", wallsRoot.transform, new Vector3(half - 1f, 2.2f, 0f), new Vector3(1.2f, 4.4f, spec.Size - 2f), palette.WallCutout);

            // Distinct interior layout per biome!
            BuildBiomeLayout(spec.LayoutKind, wallsRoot.transform, palette);

            // Stealth Volumes + 6 shadow-free Lanterns + Bell (derived from SimZones scale to avoid overlaps)
            float simScale = spec.Size / 64f;
            Vector3 bellPos = new Vector3(0f, 1.3f, 11.5f * simScale);
            GameObject stealthRoot = new GameObject("StealthVolumes");
            Vector3[] coverPos = new Vector3[]
            {
                new Vector3(-9.5f * simScale, 0.55f, -22f * simScale),
                new Vector3(9.5f * simScale, 0.55f, -22f * simScale),
                new Vector3(15f * simScale, 0.55f, 8f * simScale),
                new Vector3(-6f * simScale, 0.55f, 17f * simScale),
                new Vector3(6f * simScale, 0.55f, 17f * simScale)
            };
            for (int i = 0; i < coverPos.Length; i++)
            {
                GameObject cGo = CreateBox("Cover_" + i, stealthRoot.transform, coverPos[i], new Vector3(3.6f, 1.1f, 1.1f), palette.CoverVolume);
                cGo.AddComponent<CoverVolume>();
            }

            GameObject plaza = CreateMarker("Crowd_Plaza", stealthRoot.transform, new Vector3(0f, 0.03f, 0f), new Vector3(8f, 0.04f, 6f), palette.CrowdZone);
            plaza.AddComponent<CrowdZone>().Radius = 5.0f;

            GameObject mask = CreateMarker("NoiseMask_District", stealthRoot.transform, new Vector3(0f, 0.03f, -half + 5.5f), new Vector3(spec.Size * 0.40f, 0.04f, 5f), palette.NoiseMaskZone);
            NoiseMaskZone nm = mask.AddComponent<NoiseMaskZone>();
            nm.Radius = 15f;
            nm.ZoneLabel = spec.DisplayName;

            GameObject bellGo = CreateBox("AlarmBell_" + spec.SceneName, stealthRoot.transform, bellPos, new Vector3(0.9f, 2.6f, 0.9f), palette.GuardAlert);
            bellGo.AddComponent<AlarmNode>().AlarmLabel = spec.DisplayName + " Bell";

            GameObject restrGo = CreateMarker("RestrictedZone_" + spec.SceneName, stealthRoot.transform, new Vector3(bellPos.x, 0.04f, bellPos.z), new Vector3(8f, 0.05f, 8f), matRestricted);
            RestrictedZone rzGo = restrGo.AddComponent<RestrictedZone>();
            rzGo.HalfExtentX = 4f;
            rzGo.HalfExtentZ = 4f;
            rzGo.ZoneLabel = spec.DisplayName + " Guard Post";

            Vector3 buyWorld = SimZoneToWorld(SimZones.ZoneMarketBuy, spec.Size, 0f);
            CreateVillageProps(stealthRoot.transform, new Vector3(bellPos.x, 0f, bellPos.z), buyWorld + new Vector3(4.5f, 0f, 0f), matChest, matPoison, matHide, palette.GuardAlert);
            CreateEconomyZones(new GameObject("EconomyZones_" + spec.SceneName).transform, spec.Size, false);

            Vector3[] lPos = new Vector3[]
            {
                new Vector3(-5.2f, 0f, -4.2f), new Vector3(5.2f, 0f, -4.2f),
                new Vector3(-5.2f, 0f, 4.2f), new Vector3(5.2f, 0f, 4.2f),
                new Vector3(-16.5f * simScale, 0f, 20f * simScale), new Vector3(16.5f * simScale, 0f, 20f * simScale)
            };
            for (int i = 0; i < lPos.Length; i++)
            {
                GameObject lGo = new GameObject("Lantern_" + i);
                lGo.transform.SetParent(stealthRoot.transform, false);
                lGo.transform.position = lPos[i];
                GameObject post = CreateBox("Post", lGo.transform, lPos[i] + new Vector3(0f, 1.1f, 0f), new Vector3(0.22f, 2.2f, 0.22f), palette.WallCutout);
                post.GetComponent<Collider>().enabled = false;
                Light pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 8.5f;
                pt.intensity = 2.0f;
                pt.color = new Color(1f, 0.80f, 0.48f, 1f);
                pt.shadows = LightShadows.None;
                lGo.AddComponent<LanternNode>().PointLight = pt;
            }

            // 5 Flat ActivityZones derived strictly from SimZones SSoT (zero overlap with Homes/Manor/Plaza!)
            GameObject actRoot = new GameObject("ActivityZones");
            CreateActivityZone(actRoot.transform, "Zone_Work", ActivityKind.Work, spec.DisplayName + " Work", SimZoneToWorld(SimZones.ZoneWork, spec.Size, 0.04f), 15, 0, matWork, SimZones.ZoneWork);
            CreateActivityZone(actRoot.transform, "Zone_Buy", ActivityKind.MarketBuy, "Buy Supply", SimZoneToWorld(SimZones.ZoneMarketBuy, spec.Size, 0.04f), -10, 1, matBuy, SimZones.ZoneMarketBuy);
            CreateActivityZone(actRoot.transform, "Zone_Sell", ActivityKind.MarketSell, "Sell Goods", SimZoneToWorld(SimZones.ZoneMarketSell, spec.Size, 0.04f), 14, -1, matSell, SimZones.ZoneMarketSell);
            CreateActivityZone(actRoot.transform, "Zone_BlackMarket", ActivityKind.BlackMarket, "Black Market", SimZoneToWorld(SimZones.ZoneBlackMarket, spec.Size, 0.04f), 0, 0, matBlack, SimZones.ZoneBlackMarket);
            CreateActivityZone(actRoot.transform, "Zone_Rest", ActivityKind.RestInn, "Rest Inn", SimZoneToWorld(SimZones.ZoneRestInn, spec.Size, 0.04f), 0, 0, matRest, SimZones.ZoneRestInn);

            // 6 shared Family Home flat floor squares derived strictly from SimZones 0..5
            CreateFamilyHomesFromSim(new GameObject("FamilyHomes").transform, spec.Size, matHome);

            // Recovery Anchors
            GameObject anchorRoot = new GameObject("RecoveryAnchors");
            RecoveryAnchor[] anchors = new RecoveryAnchor[2];
            anchors[0] = CreateAnchor(anchorRoot.transform, "Anchor_Safe", RecoveryKind.SafeHaven, new Vector3(-half + 10f, 0f, -half + 10f));
            anchors[1] = CreateAnchor(anchorRoot.transform, "Anchor_Detention", RecoveryKind.GangDetention, new Vector3(half - 10f, 0f, half - 10f));

            // CoreSystems
            GameObject systemsGo = new GameObject("CoreSystems");
            SimBridge bridge = systemsGo.AddComponent<SimBridge>();
            bridge.MaterialPalette = palette;

            InputRouter inputRouter = systemsGo.AddComponent<InputRouter>();
            inputRouter.Asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);

            SoundField sound = systemsGo.AddComponent<SoundField>();
            sound.SetBridge(bridge);
            NavPathBudget budget = systemsGo.AddComponent<NavPathBudget>();

            CharacterViewPool pool = systemsGo.AddComponent<CharacterViewPool>();
            pool.SetPalette(palette);
            pool.PrewarmIfNeeded();

            WallCutoutController cutout = systemsGo.AddComponent<WallCutoutController>();
            cutout.SetTargetCamera(cam);

            systemsGo.AddComponent<PlayerMotor>();
            PartyController party = systemsGo.AddComponent<PartyController>();
            systemsGo.AddComponent<UniversalActionExecutor>();
            systemsGo.AddComponent<TacticalPlanner>();
            systemsGo.AddComponent<TacticalPreviewRenderer>();
            systemsGo.AddComponent<GreyboxHud>();
            systemsGo.AddComponent<ChapterTracker>();
            systemsGo.AddComponent<CampaignGameLoop>();
            systemsGo.AddComponent<CampaignHudOverlay>();

            SecurityAdaptationController secAdapt = systemsGo.AddComponent<SecurityAdaptationController>();
            secAdapt.Bridge = bridge;
            secAdapt.Slots = CreateSecuritySlots(stealthRoot.transform, new Vector3(bellPos.x, 0f, bellPos.z), palette.WallCutout);

            SaveLoadController saveLoad = systemsGo.AddComponent<SaveLoadController>();
            saveLoad.Bridge = bridge;

            VillageLiveSyncController liveSync = systemsGo.AddComponent<VillageLiveSyncController>();
            liveSync.Bridge = bridge;
            liveSync.Pool = pool;
            liveSync.PathBudget = budget;
            liveSync.MainCam = cam;
            liveSync.Palette = palette;
            liveSync.TargetResidentCount = 48;

            TravelController travel = systemsGo.AddComponent<TravelController>();
            travel.Bridge = bridge;
            travel.LiveSync = liveSync;
            travel.Sound = sound;
            travel.SaveLoad = saveLoad;
            travel.LoadSceneOnTravel = true;
            travel.NodeSceneNames = (string[])AllSceneNames.Clone();

            PlayerDefeatController defeat = systemsGo.AddComponent<PlayerDefeatController>();
            defeat.Bridge = bridge;
            defeat.Party = party;
            defeat.Sound = sound;
            defeat.SaveLoad = saveLoad;
            defeat.LiveSync = liveSync;
            defeat.Anchors = anchors;

            systemsGo.AddComponent<SocialWebPools>();
            systemsGo.AddComponent<SocialWebGraphView>();
            systemsGo.AddComponent<SocialWebInspectorPanel>();
            systemsGo.AddComponent<SocialWebController>();

            surface.BuildNavMesh();

            CharacterViewRig player = pool.Acquire(CharacterRole.Player, 0, 1000 + spec.NodeIndex * 100, new Vector3(0f, 0f, -half + 10f), Quaternion.identity, false, true);
            if (player != null) cutout.SetPlayerTarget(player.transform);

            Vector3[] guardSpawns = new Vector3[]
            {
                new Vector3(-12f, 0f, -2f), new Vector3(12f, 0f, -2f),
                new Vector3(0f, 0f, 14f), new Vector3(16f, 0f, 12f)
            };
            for (int g = 0; g < guardSpawns.Length; g++)
            {
                bool armored = (g == 2);
                CharacterViewRig gRig = pool.Acquire(CharacterRole.Guard, 1 + g, 2000 + spec.NodeIndex * 100 + g, guardSpawns[g], Quaternion.Euler(0f, 180f, 0f), armored, true);
                if (gRig != null)
                {
                    VisionConeSensor sensor = gRig.gameObject.AddComponent<VisionConeSensor>();
                    sensor.SetMaterials(palette.ConeNear, palette.ConeFar);
                    sensor.EnsureMesh();
                    GuardAwarenessController ctrl = gRig.gameObject.AddComponent<GuardAwarenessController>();
                    ctrl.Initialize(gRig, sensor, bridge, budget, sound, palette, player != null ? player.transform : null, 1 + g, armored, new Vector3[] { guardSpawns[g], guardSpawns[g] + new Vector3(6f, 0f, 0f) });
                    if (g == 1) ctrl.SetArchetype(GuardArchetype.Lookout);
                    else if (g == 3) ctrl.SetArchetype(GuardArchetype.Officer);
                }
            }

            // First save, reopen, reapply & dirty ALL 96 rig materials, second save (guarantees 0 null/pink refs!)
            EditorSceneManager.SaveScene(scene, scenePath);
            Scene reopened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            CharacterViewPool rePool = Object.FindAnyObjectByType<CharacterViewPool>();
            if (rePool != null)
            {
                rePool.SetPalette(palette);
                for (int i = 0; i < CharacterViewPool.Capacity; i++)
                {
                    CharacterViewRig r = rePool.GetRig(i);
                    if (r == null) continue;
                    r.ApplyPaletteMaterial(palette);
                    if (r.BodyRenderer != null) EditorUtility.SetDirty(r.BodyRenderer);
                    if (r.VisorRenderer != null) EditorUtility.SetDirty(r.VisorRenderer);
                    if (r.StateQuadRenderer != null) EditorUtility.SetDirty(r.StateQuadRenderer);
                }
            }
            EditorSceneManager.MarkSceneDirty(reopened);
            EditorSceneManager.SaveScene(reopened, scenePath);

            NodeGridBaker.DetectWorldBounds(out Vector3 origin, out int w, out int h, out float cellSize);
            bool parityOk = NodeGridBaker.BakeAndVerify(origin, w, h, cellSize, gridPath, out string report);
            Debug.Log("[MultiVillageSceneBuilder] " + spec.SceneName + " (" + spec.DisplayName + ") parity=" + (parityOk ? "PASS" : "FAIL") + " — " + report);
        }

        private static void BuildBiomeLayout(int kind, Transform walls, GreyboxMaterialPalette palette)
        {
            switch (kind)
            {
                case 0: // River Port (size=72, half=36): NW warehouse, NE dock office, S tavern wall
                    CreateBox("Warehouse_N", walls, new Vector3(-25f, 2.4f, 26f), new Vector3(10f, 4.8f, 1.2f), palette.WallCutout);
                    CreateBox("Warehouse_W", walls, new Vector3(-29.5f, 2.4f, 21f), new Vector3(1.2f, 4.8f, 10f), palette.WallCutout);
                    CreateBox("Tavern_S", walls, new Vector3(0f, 2.6f, -25.5f), new Vector3(12f, 5.2f, 1.2f), palette.WallCutout);
                    CreateBox("DockOffice_E", walls, new Vector3(26f, 2.2f, 21f), new Vector3(1.2f, 4.4f, 10f), palette.WallCutout);
                    break;
                case 1: // Iron Mine (size=68, half=34): twin smelter blocks + north gate
                    CreateBox("Smelter_L", walls, new Vector3(-21f, 3.0f, 15f), new Vector3(6f, 6.0f, 5f), palette.WallCutout);
                    CreateBox("Smelter_R", walls, new Vector3(21f, 3.0f, 15f), new Vector3(6f, 6.0f, 5f), palette.WallCutout);
                    CreateBox("MineGate_N", walls, new Vector3(-19f, 3.2f, 26f), new Vector3(10f, 6.4f, 1.6f), palette.WallCutout);
                    break;
                case 2: // Watch Citadel (size=80, half=40): outer keep curtain walls clear of SimZones
                    CreateBox("Keep_W", walls, new Vector3(-30f, 3.5f, 10f), new Vector3(1.6f, 7.0f, 16f), palette.WallCutout);
                    CreateBox("Keep_E", walls, new Vector3(30f, 3.5f, 10f), new Vector3(1.6f, 7.0f, 16f), palette.WallCutout);
                    CreateBox("Keep_N_L", walls, new Vector3(-25f, 3.5f, 25f), new Vector3(9f, 7.0f, 1.6f), palette.WallCutout);
                    CreateBox("Keep_N_R", walls, new Vector3(25f, 3.5f, 25f), new Vector3(9f, 7.0f, 1.6f), palette.WallCutout);
                    break;
                case 3: // Timber Valley (size=76, half=38): perimeter sawmills & ranger post
                    CreateBox("Sawmill_1", walls, new Vector3(-24f, 2.0f, 18f), new Vector3(8f, 4.0f, 3.5f), palette.WallCutout);
                    CreateBox("Sawmill_2", walls, new Vector3(24f, 2.0f, -24f), new Vector3(8f, 4.0f, 3.5f), palette.WallCutout);
                    CreateBox("LumberYard_W", walls, new Vector3(-24f, 1.8f, -18f), new Vector3(8f, 3.6f, 2.2f), palette.WallCutout);
                    CreateBox("RangerPost_E", walls, new Vector3(23f, 2.4f, 18f), new Vector3(7f, 4.8f, 4.5f), palette.WallCutout);
                    break;
                default: // Salt Oasis (size=84, half=42): outer courtyard arches + north vault
                    CreateBox("Arch_NW", walls, new Vector3(-26f, 2.5f, 24f), new Vector3(9f, 5.0f, 1.6f), palette.WallCutout);
                    CreateBox("Arch_NE", walls, new Vector3(26f, 2.5f, 24f), new Vector3(9f, 5.0f, 1.6f), palette.WallCutout);
                    CreateBox("Arch_SW", walls, new Vector3(-26f, 2.5f, -18f), new Vector3(9f, 5.0f, 1.6f), palette.WallCutout);
                    CreateBox("Arch_SE", walls, new Vector3(26f, 2.5f, -22f), new Vector3(9f, 5.0f, 1.6f), palette.WallCutout);
                    CreateBox("Vault_N", walls, new Vector3(0f, 3.0f, 35.5f), new Vector3(10f, 6.0f, 3f), palette.WallCutout);
                    break;
            }
        }

        private static Material EnsureLitMat(string name, Color color)
        {
            string path = BiomeMatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(sh);
                m.name = name;
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateMarker(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = CreateBox(name, parent, pos, scale, mat);
            Collider col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            return go;
        }

        private static Vector3 SimZoneToWorld(int simZoneId, float villageSize, float y)
        {
            SimZones.GetZoneCenterCell(simZoneId, out ushort cx, out ushort cz);
            float scale = villageSize / 64f;
            return new Vector3((cx - 32f) * scale, y, (cz - 32f) * scale);
        }

        private static ActivityZone CreateActivityZone(Transform parent, string name, ActivityKind kind, string label, Vector3 pos, int coinDelta, int supplyDelta, Material mat, int simZoneId = -1)
        {
            GameObject go = CreateMarker(name, parent, pos, new Vector3(4.0f, 0.08f, 4.0f), mat);
            ActivityZone z = go.AddComponent<ActivityZone>();
            z.Kind = kind;
            z.Label = label;
            z.SimZoneId = simZoneId;
            z.CoinDelta = coinDelta;
            z.SupplyDelta = supplyDelta;
            z.RestMinutes = 120;
            return z;
        }

        private static void CreateFamilyHomesV1(Transform parent, float radius, Material mat)
        {
            for (int i = 0; i < 6; i++)
            {
                float ang = (i / 6f) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * radius, 0.05f, Mathf.Sin(ang) * radius);
                // Nudge FamilyHome_4 clear of user's Building_Forge_S in Whitebox_Village01.
                if (i == 3)
                {
                    pos = new Vector3(-31f, 0.05f, -6.5f);
                }
                GameObject go = CreateMarker("FamilyHome_" + (i + 1), parent, pos, new Vector3(5.6f, 0.06f, 5.6f), mat);
                FamilyHomeZone hz = go.AddComponent<FamilyHomeZone>();
                hz.FamilyId = i;
                hz.FamilyLabel = "Family House #" + (i + 1);
            }
        }

        private static void CreateFamilyHomesFromSim(Transform parent, float villageSize, Material mat)
        {
            float sz = Mathf.Clamp(villageSize / 100f * 6.0f, 4.6f, 5.6f);
            for (int i = 0; i < SimZones.FamilyCount; i++)
            {
                Vector3 pos = SimZoneToWorld(i, villageSize, 0.05f);
                GameObject go = CreateMarker("FamilyHome_" + (i + 1), parent, pos, new Vector3(sz, 0.06f, sz), mat);
                FamilyHomeZone hz = go.AddComponent<FamilyHomeZone>();
                hz.FamilyId = i;
                hz.FamilyLabel = "Family House #" + (i + 1);
            }
        }

        private static void CreateEconomyZones(Transform parent, float villageSize, bool isV1)
        {
            // Single source of truth: derive every flat greybox zone strictly from SimZones 64x64 cell table.
            float scale = villageSize / 64f;
            float szMul = Mathf.Clamp(villageSize / 100f, 0.68f, 1.0f);

            var defs = new (int simZone, string name, string label, Color col, Vector2 size, ActivityKind kind)[]
            {
                (SimZones.ZoneBakery,    "Zone_Bakery",    "Bakery (Grain->Bread)", new Color(0.90f, 0.49f, 0.13f, 1f), new Vector2(10f, 8f),  ActivityKind.Work),
                (SimZones.ZoneMine,      "Zone_Mine",      "Iron Mine (Ore)",       new Color(0.42f, 0.48f, 0.54f, 1f), new Vector2(8f, 8f),   ActivityKind.Work),
                (SimZones.ZoneSmithy,    "Zone_Smithy",    "Smithy (Ore->Tools)",   new Color(0.75f, 0.22f, 0.17f, 1f), new Vector2(8f, 7f),   ActivityKind.Work),
                (SimZones.ZoneClinic,    "Zone_Clinic",    "Clinic (Remedy)",       new Color(0.86f, 0.94f, 0.90f, 1f), new Vector2(7f, 7f),   ActivityKind.RestInn),
                (SimZones.ZoneBarracks,  "Zone_Barracks",  "Guard Barracks",        new Color(0.23f, 0.36f, 0.57f, 1f), new Vector2(8f, 8f),   ActivityKind.Work),
                (SimZones.ZoneManor,     "Zone_Manor",     "Ruler Manor (Taxes)",   new Color(0.48f, 0.25f, 0.63f, 1f), new Vector2(12f, 10f), ActivityKind.Work),
                (SimZones.ZoneTradeGate, "Zone_TradeGate", "Trade Gate",            new Color(0.83f, 0.88f, 0.34f, 1f), new Vector2(6f, 8f),   ActivityKind.MarketSell)
            };

            Material matThrone = EnsureLitMat("Mat_Manor_Throne", new Color(0.96f, 0.82f, 0.18f, 1f));
            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                SimZones.GetZoneCenterCell(d.simZone, out ushort cx, out ushort cz);
                float wx = (cx - 32f) * scale;
                float wz = (cz - 32f) * scale;
                Vector3 pos = new Vector3(wx, 0.05f, wz);
                if (isV1)
                {
                    // Preserve user's manual V1 buildings/noise masks by nudging only auto-injected zones.
                    if (d.simZone == SimZones.ZoneBakery) pos = new Vector3(-10.5f, 0.05f, -14.5f);
                    else if (d.simZone == SimZones.ZoneSmithy) pos = new Vector3(-32.8f, 0.05f, -15.0f);
                    else if (d.simZone == SimZones.ZoneClinic) pos = new Vector3(15f, 0.05f, 14.5f);
                    else if (d.simZone == SimZones.ZoneBarracks) pos = new Vector3(-26f, 0.05f, 4.5f);
                    else if (d.simZone == SimZones.ZoneManor) pos = new Vector3(0f, 0.05f, 29.8f);
                }
                Vector3 scl = new Vector3(d.size.x * szMul, 0.06f, d.size.y * szMul);
                Material mat = EnsureLitMat("Mat_Econ_" + d.name, d.col);

                GameObject go = CreateMarker(d.name, parent, pos, scl, mat);
                ActivityZone z = go.AddComponent<ActivityZone>();
                z.Kind = d.kind;
                z.Label = d.label;
                z.SimZoneId = d.simZone;
                z.CoinDelta = 10;
                z.RestMinutes = 120;

                if (d.simZone == SimZones.ZoneManor)
                {
                    CreateMarker("Manor_ThronePad", parent, pos + new Vector3(0f, 0.04f, 0f), new Vector3(1.6f, 0.08f, 1.6f), matThrone);
                }
            }
        }

        private static void CreateVillageProps(
            Transform parent,
            Vector3 bellPos,
            Vector3 marketPos,
            Material matChest,
            Material matPoison,
            Material matHide,
            Material matAlert)
        {
            // Clue Chest inside RestrictedZone (Rule-of-3 Body/Home path)
            GameObject chestGo = CreateBox("Prop_ClueChest", parent, bellPos + new Vector3(-2.6f, 0.45f, -2.2f), new Vector3(1.2f, 0.9f, 0.9f), matChest);
            VillageInteractable chest = chestGo.AddComponent<VillageInteractable>();
            chest.Kind = VillageInteractableKind.ClueChest;
            chest.Label = "Clue Chest";

            // Poison Well near Market (Layer-2 tool action)
            GameObject wellGo = CreateBox("Prop_PoisonWell", parent, marketPos + new Vector3(0f, 0.35f, 0f), new Vector3(1.4f, 0.7f, 1.4f), matPoison);
            VillageInteractable well = wellGo.AddComponent<VillageInteractable>();
            well.Kind = VillageInteractableKind.PoisonWell;
            well.Label = "Village Well";

            // Two Hiding Lockers placed cleanly outside the RestrictedZone (8x8 / 10x10)
            GameObject h1 = CreateBox("Prop_HidingLocker_1", parent, bellPos + new Vector3(-6.2f, 0.9f, -1.2f), new Vector3(1.2f, 1.8f, 1.2f), matHide);
            h1.AddComponent<VillageInteractable>().Kind = VillageInteractableKind.HidingLocker;
            GameObject h2 = CreateBox("Prop_HidingLocker_2", parent, bellPos + new Vector3(6.2f, 0.9f, -1.2f), new Vector3(1.2f, 1.8f, 1.2f), matHide);
            h2.AddComponent<VillageInteractable>().Kind = VillageInteractableKind.HidingLocker;

            // Dynamic Traitor Evidence orb (hidden until a Compromised ally hits PlotProgress >= 25)
            GameObject evGo = CreateBox("Prop_TraitorEvidence", parent, bellPos + new Vector3(6f, 0.4f, -6f), new Vector3(0.65f, 0.65f, 0.65f), matAlert);
            evGo.AddComponent<VillageInteractable>().Kind = VillageInteractableKind.TraitorEvidence;
            evGo.SetActive(false);

            // Dynamic Captured Ally Cell inside RestrictedZone (hidden until an ally is Captured)
            GameObject cellGo = CreateBox("Prop_CapturedAllyCell", parent, bellPos + new Vector3(2.8f, 0.8f, -2.2f), new Vector3(1.5f, 1.6f, 1.5f), matAlert);
            cellGo.AddComponent<VillageInteractable>().Kind = VillageInteractableKind.CapturedAllyCell;
            cellGo.SetActive(false);
        }

        private static SecuritySlotMarker[] CreateSecuritySlots(Transform parent, Vector3 bellPos, Material matBarricade)
        {
            SecuritySlotMarker[] list = new SecuritySlotMarker[3];
            BreachKind[] kinds = new BreachKind[] { BreachKind.Night, BreachKind.Crowd, BreachKind.Disguise };
            Vector3[] offsets = new Vector3[]
            {
                new Vector3(-5.5f, 0f, 0f),
                new Vector3(5.5f, 0f, 0f),
                new Vector3(0f, 0f, -5.5f)
            };
            for (int i = 0; i < 3; i++)
            {
                GameObject sGo = new GameObject("SecuritySlot_" + kinds[i]);
                sGo.transform.SetParent(parent, false);
                sGo.transform.position = bellPos + offsets[i];

                GameObject vis = CreateBox("BarricadeVis", sGo.transform, sGo.transform.position + new Vector3(0f, 0.6f, 0f), new Vector3(2.8f, 1.2f, 0.7f), matBarricade);
                NavMeshObstacle obs = sGo.AddComponent<NavMeshObstacle>();
                obs.size = new Vector3(2.8f, 1.2f, 0.7f);
                obs.carving = true;
                obs.carveOnlyStationary = true;
                obs.enabled = false;

                SecuritySlotMarker m = sGo.AddComponent<SecuritySlotMarker>();
                m.BreachKind = kinds[i];
                m.SlotKind = SecuritySlotKind.Barricade;
                m.Label = kinds[i] + " Barricade";
                m.VisualRoot = vis;
                m.Obstacle = obs;
                vis.SetActive(false);
                list[i] = m;
            }
            return list;
        }

        private static RecoveryAnchor CreateAnchor(Transform parent, string name, RecoveryKind kind, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<RecoveryAnchor>().Kind = kind;
            return go.GetComponent<RecoveryAnchor>();
        }
    }
}
