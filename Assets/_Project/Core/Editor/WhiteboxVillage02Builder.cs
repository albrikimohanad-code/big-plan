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
    /// Builds the Phase 4 second playable greybox scene: Whitebox_Village02 (River Port).
    /// NEVER modifies Whitebox_Village01.unity; preserves user's manual Village 1 edits.
    /// </summary>
    public static class WhiteboxVillage02Builder
    {
        public const string ScenePath = "Assets/_Project/Core/Scenes/Whitebox_Village02.unity";
        public const string Village01ScenePath = "Assets/_Project/Core/Scenes/Whitebox_Village01.unity";
        public const string NodeGridPath = "Assets/_Project/Core/Scenes/Whitebox_Village02_NodeGrid.json";
        public const string Village02AssetPath = "Assets/_Project/Core/Data/Village02_RiverPort.asset";
        public const string PaletteAssetPath = "Assets/_Project/Core/Presentation/Materials/GreyboxMaterialPalette.asset";
        public const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const int ActiveResidentCount = 48;

        [MenuItem("Tools/Core/Build Whitebox Village 02 (River Port)")]
        public static void BuildMenu()
        {
            BuildScene(true);
        }

        public static bool BuildScene(bool verifyNodeGrid)
        {
            // Keep currently open scene safe; save only if it is Village 02 itself.
            Scene current = SceneManager.GetActiveScene();
            bool returnToV1 = current.path == Village01ScenePath;
            if (current.isDirty && current.path == Village01ScenePath)
            {
                Debug.LogWarning("[WhiteboxVillage02Builder] Saving active Village 01 before building Village 02.");
                EditorSceneManager.SaveScene(current);
            }

            GreyboxMaterialPalette palette = AssetDatabase.LoadAssetAtPath<GreyboxMaterialPalette>(PaletteAssetPath);
            if (palette == null)
            {
                Debug.LogError("[WhiteboxVillage02Builder] Missing GreyboxMaterialPalette at " + PaletteAssetPath);
                return false;
            }

            VillageWhiteboxAsset v2Asset = EnsureVillage02Asset();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.28f, 0.32f, 0.38f, 1f);

            // Directional Sun Light
            GameObject sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.96f, 0.90f, 0.78f, 1f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, -35f, 0f);
            RenderSettings.sun = sun;

            // Isometric Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.12f, 0.16f, 1f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 22f, -30f);
            camGo.transform.rotation = Quaternion.Euler(42f, 0f, 0f);

            // Ground (72x72 River Port district)
            GameObject envRoot = new GameObject("Environment");
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground_RiverPort";
            ground.transform.SetParent(envRoot.transform, false);
            ground.transform.position = new Vector3(0f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(72f, 0.5f, 72f);
            if (palette.Floor != null) ground.GetComponent<Renderer>().sharedMaterial = palette.Floor;
            NavMeshSurface surface = ground.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;

            // Distinct Harbor Cutout Walls (Piers, Tavern, Warehouse, Watch Office)
            GameObject wallsRoot = new GameObject("CutoutWalls");
            CreateBox("Wall_North_L", wallsRoot.transform, new Vector3(-20f, 2.2f, 34f), new Vector3(28f, 4.4f, 1.2f), palette.WallCutout);
            CreateBox("Wall_North_R", wallsRoot.transform, new Vector3(20f, 2.2f, 34f), new Vector3(28f, 4.4f, 1.2f), palette.WallCutout);
            CreateBox("Wall_South", wallsRoot.transform, new Vector3(0f, 1.6f, -34f), new Vector3(70f, 3.2f, 1.2f), palette.WallCutout);
            CreateBox("Wall_West", wallsRoot.transform, new Vector3(-34f, 2.2f, 0f), new Vector3(1.2f, 4.4f, 68f), palette.WallCutout);
            CreateBox("Wall_East", wallsRoot.transform, new Vector3(34f, 2.2f, 0f), new Vector3(1.2f, 4.4f, 68f), palette.WallCutout);

            // Warehouse (West)
            CreateBox("Warehouse_N", wallsRoot.transform, new Vector3(-18f, 2.4f, 10f), new Vector3(12f, 4.8f, 1.2f), palette.WallCutout);
            CreateBox("Warehouse_S", wallsRoot.transform, new Vector3(-18f, 2.4f, -2f), new Vector3(12f, 4.8f, 1.2f), palette.WallCutout);
            CreateBox("Warehouse_W", wallsRoot.transform, new Vector3(-24f, 2.4f, 4f), new Vector3(1.2f, 4.8f, 13.2f), palette.WallCutout);

            // Tavern & Rumor Hub (Center-North)
            CreateBox("Tavern_S", wallsRoot.transform, new Vector3(0f, 2.6f, 18f), new Vector3(16f, 5.2f, 1.2f), palette.WallCutout);
            CreateBox("Tavern_W", wallsRoot.transform, new Vector3(-8f, 2.6f, 23f), new Vector3(1.2f, 5.2f, 10f), palette.WallCutout);
            CreateBox("Tavern_E", wallsRoot.transform, new Vector3(8f, 2.6f, 23f), new Vector3(1.2f, 5.2f, 10f), palette.WallCutout);

            // Dockmaster Office (East)
            CreateBox("DockOffice_N", wallsRoot.transform, new Vector3(20f, 2.2f, 8f), new Vector3(10f, 4.4f, 1.2f), palette.WallCutout);
            CreateBox("DockOffice_E", wallsRoot.transform, new Vector3(25f, 2.2f, 2f), new Vector3(1.2f, 4.4f, 12f), palette.WallCutout);

            // Cover blocks
            GameObject stealthRoot = new GameObject("StealthVolumes");
            Vector3[] coverPos = new Vector3[]
            {
                new Vector3(-10f, 0.55f, -14f),
                new Vector3(10f, 0.55f, -14f),
                new Vector3(0f, 0.55f, 4f),
                new Vector3(-12f, 0.55f, 16f),
                new Vector3(14f, 0.55f, 16f)
            };
            for (int i = 0; i < coverPos.Length; i++)
            {
                GameObject cGo = CreateBox("Cover_" + i, stealthRoot.transform, coverPos[i], new Vector3(3.6f, 1.1f, 1.1f), palette.CoverVolume);
                cGo.AddComponent<CoverVolume>();
            }

            // Harbor Crowd & River Rapids Noise Mask
            GameObject plaza = CreateMarker("Crowd_HarborPlaza", stealthRoot.transform, new Vector3(2f, 0.03f, -4f), new Vector3(16f, 0.04f, 12f), palette.CrowdZone);
            CrowdZone cz = plaza.AddComponent<CrowdZone>();
            cz.Radius = 7.0f;

            // Physical AlarmNode bell in Harbor Plaza (sabotageable via [F], sought by lone alerted guards).
            GameObject bellGo = CreateBox("AlarmBell_HarborPlaza", stealthRoot.transform, new Vector3(2f, 1.3f, 2f), new Vector3(0.9f, 2.6f, 0.9f), palette.GuardAlert);
            AlarmNode bell = bellGo.AddComponent<AlarmNode>();
            bell.AlarmLabel = "Harbor Bell";

            // Greybox ActivityZones (Work, Buy, Sell, Rest)
            GameObject actRoot = new GameObject("ActivityZones");
            CreateActivityZone(actRoot.transform, "Zone_Work_Dock", ActivityKind.Work, "Dock Labor", new Vector3(-16f, 0.04f, -18f), 15, 0, palette.CoverVolume);
            CreateActivityZone(actRoot.transform, "Zone_Buy_Provisions", ActivityKind.MarketBuy, "Provisions Stall", new Vector3(14f, 0.04f, -18f), -10, 1, palette.LanternOn);
            CreateActivityZone(actRoot.transform, "Zone_Sell_Cargo", ActivityKind.MarketSell, "Cargo Trader", new Vector3(20f, 0.04f, -6f), 14, -1, palette.Companion);
            CreateActivityZone(actRoot.transform, "Zone_Rest_Tavern", ActivityKind.RestInn, "Harbor Tavern", new Vector3(0f, 0.04f, 22f), 0, 0, palette.HidingSpot);

            GameObject rapids = CreateMarker("NoiseMask_RiverRapids", stealthRoot.transform, new Vector3(0f, 0.03f, -26f), new Vector3(48f, 0.04f, 8f), palette.NoiseMaskZone);
            NoiseMaskZone nm = rapids.AddComponent<NoiseMaskZone>();
            nm.Radius = 16.0f;
            nm.ZoneLabel = "River Rapids";

            // 6 Shadow-free Lanterns
            Vector3[] lanternPositions = new Vector3[]
            {
                new Vector3(-14f, 0f, -10f),
                new Vector3(14f, 0f, -10f),
                new Vector3(0f, 0f, 10f),
                new Vector3(-14f, 0f, 18f),
                new Vector3(16f, 0f, 18f),
                new Vector3(0f, 0f, -20f)
            };
            for (int i = 0; i < lanternPositions.Length; i++)
            {
                GameObject lGo = new GameObject("Lantern_" + i);
                lGo.transform.SetParent(stealthRoot.transform, false);
                lGo.transform.position = lanternPositions[i];
                GameObject post = CreateBox("Post", lGo.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.22f, 2.2f, 0.22f), palette.WallCutout);
                post.GetComponent<Collider>().enabled = false;
                Light pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 8.5f;
                pt.intensity = 2.0f;
                pt.color = new Color(1f, 0.80f, 0.48f, 1f);
                pt.shadows = LightShadows.None;
                LanternNode ln = lGo.AddComponent<LanternNode>();
                ln.PointLight = pt;
            }

            // Recovery Anchors
            GameObject anchorRoot = new GameObject("RecoveryAnchors");
            RecoveryAnchor[] anchors = new RecoveryAnchor[2];
            anchors[0] = CreateAnchor(anchorRoot.transform, "Anchor_PierHaven", RecoveryKind.SafeHaven, new Vector3(-24f, 0f, -22f));
            anchors[1] = CreateAnchor(anchorRoot.transform, "Anchor_Detention", RecoveryKind.GangDetention, new Vector3(24f, 0f, 22f));

            // Core Systems
            GameObject systemsGo = new GameObject("CoreSystems");
            SimBridge bridge = systemsGo.AddComponent<SimBridge>();
            bridge.VillageData = v2Asset;
            bridge.MaterialPalette = palette;

            InputRouter inputRouter = systemsGo.AddComponent<InputRouter>();
            inputRouter.Asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);

            SoundField sound = systemsGo.AddComponent<SoundField>();
            sound.SetBridge(bridge);
            NavPathBudget budget = systemsGo.AddComponent<NavPathBudget>();

            CharacterViewPool pool = systemsGo.AddComponent<CharacterViewPool>();
            pool.SetPalette(palette);
            pool.PrewarmIfNeeded();
            pool.ReapplyPaletteToAll();

            WallCutoutController cutout = systemsGo.AddComponent<WallCutoutController>();
            cutout.SetTargetCamera(cam);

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
            liveSync.PathBudget = budget;
            liveSync.MainCam = cam;
            liveSync.Palette = palette;
            liveSync.TargetResidentCount = ActiveResidentCount;

            TravelController travel = systemsGo.AddComponent<TravelController>();
            travel.Bridge = bridge;
            travel.LiveSync = liveSync;
            travel.Sound = sound;
            travel.SaveLoad = saveLoad;
            travel.LoadSceneOnTravel = true;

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

            // Bake NavMesh
            surface.BuildNavMesh();

            // Populate initial player & 4 guards
            CharacterViewRig player = pool.Acquire(CharacterRole.Player, 0, 1100, new Vector3(0f, 0f, -22f), Quaternion.identity, false, true);
            if (player != null) cutout.SetPlayerTarget(player.transform);

            Vector3[] guardSpawns = new Vector3[]
            {
                new Vector3(-12f, 0f, -4f),
                new Vector3(12f, 0f, -4f),
                new Vector3(0f, 0f, 14f),
                new Vector3(18f, 0f, 12f)
            };
            for (int g = 0; g < guardSpawns.Length; g++)
            {
                bool armored = (g == 2);
                CharacterViewRig gRig = pool.Acquire(CharacterRole.Guard, 1 + g, 2100 + g, guardSpawns[g], Quaternion.Euler(0f, 180f, 0f), armored, true);
                if (gRig != null)
                {
                    VisionConeSensor sensor = gRig.gameObject.AddComponent<VisionConeSensor>();
                    sensor.SetMaterials(palette.ConeNear, palette.ConeFar);
                    sensor.EnsureMesh();
                    GuardAwarenessController ctrl = gRig.gameObject.AddComponent<GuardAwarenessController>();
                    Vector3[] wps = new Vector3[] { guardSpawns[g], guardSpawns[g] + new Vector3(6f, 0f, 0f) };
                    ctrl.Initialize(gRig, sensor, bridge, budget, sound, palette, player != null ? player.transform : null, 1 + g, armored, wps);
                    if (g == 1) ctrl.SetArchetype(GuardArchetype.Lookout);
                    else if (g == 3) ctrl.SetArchetype(GuardArchetype.Officer);
                }
            }

            // Mark all pooled rig renderers dirty so Unity persists their sharedMaterial references.
            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                CharacterViewRig r = pool.GetRig(i);
                if (r == null) continue;
                r.ApplyPaletteMaterial(palette);
                if (r.BodyRenderer != null) EditorUtility.SetDirty(r.BodyRenderer);
                if (r.VisorRenderer != null) EditorUtility.SetDirty(r.VisorRenderer);
                if (r.StateQuadRenderer != null) EditorUtility.SetDirty(r.StateQuadRenderer);
            }

            // Save scene & register in EditorBuildSettings
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);

            bool parityOk = true;
            string report = "skipped";
            if (verifyNodeGrid)
            {
                NodeGridBaker.DetectWorldBounds(out Vector3 origin, out int w, out int h, out float cellSize);
                parityOk = NodeGridBaker.BakeAndVerify(origin, w, h, cellSize, NodeGridPath, out report);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[WhiteboxVillage02Builder] saved=" + saved + ", nodeGridParity=" + (parityOk ? "PASS" : "FAIL") + " — " + report);

            if (returnToV1 && File.Exists(Village01ScenePath))
            {
                EditorSceneManager.OpenScene(Village01ScenePath, OpenSceneMode.Single);
            }

            return saved && parityOk;
        }

        private static VillageWhiteboxAsset EnsureVillage02Asset()
        {
            VillageWhiteboxAsset asset = AssetDatabase.LoadAssetAtPath<VillageWhiteboxAsset>(Village02AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<VillageWhiteboxAsset>();
                asset.PersistentNodeId = 2;
                asset.EraId = 0;
                asset.WorldSeed = 1337UL;
                asset.ResidentCount = 48;
                asset.MapX = 24f;
                asset.MapY = 14f;
                asset.P0Governance = 55f;
                asset.P1Security = 50f;
                asset.P2Supply = 75f;
                asset.P3Health = 60f;
                asset.P4Information = 80f;
                asset.P5Underworld = 65f;
                AssetDatabase.CreateAsset(asset, Village02AssetPath);
            }
            return asset;
        }

        private static void RegisterSceneInBuildSettings(string path)
        {
            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].path == path) return;
            }
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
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

        private static RecoveryAnchor CreateAnchor(Transform parent, string name, RecoveryKind kind, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            RecoveryAnchor a = go.AddComponent<RecoveryAnchor>();
            a.Kind = kind;
            return a;
        }

        private static ActivityZone CreateActivityZone(Transform parent, string name, ActivityKind kind, string label, Vector3 pos, int coinDelta, int supplyDelta, Material mat)
        {
            GameObject go = CreateMarker(name, parent, pos, new Vector3(3.4f, 0.08f, 3.4f), mat);
            ActivityZone z = go.AddComponent<ActivityZone>();
            z.Kind = kind;
            z.Label = label;
            z.CoinDelta = coinDelta;
            z.SupplyDelta = supplyDelta;
            z.RestMinutes = 120;
            return z;
        }
    }
}
