using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WorldFoundation.Editor
{
    [InitializeOnLoad]
    public static class SandyanLevelBuilderInitializer
    {
        static SandyanLevelBuilderInitializer()
        {
            EditorApplication.delayCall += TriggerOnce;
        }

        static void TriggerOnce()
        {
            if (EditorPrefs.GetBool("Sandyan_Scale_Fix_Done_v2", false)) return;
            EditorPrefs.SetBool("Sandyan_Scale_Fix_Done_v2", true);
            Debug.Log("[SandyanLevelBuilderInitializer] Auto-triggering BuildMasterLevel...");
            SandyanLevelBuilder.BuildMasterLevel();
        }
    }

    /// <summary>
    /// Master Level Builder for Sandyan Village.
    /// Sculptures realistic terrain, paints 6-layer normalized splatmap,
    /// places civic, residential, agricultural, and nature assets with zero floating,
    /// trunk-only tree colliders, and full Kernel authoring integration.
    /// </summary>
    public static class SandyanLevelBuilder
    {
        const string ScenePath = "Assets/_Project/Foundation/Villages/Sandyan.unity";
        const string TerrainDataPath = "Assets/New Terrain.asset";
        const string MaterialPath = "Assets/_Project/Art/MedievalVillage/Materials/M_Medieval_Shared.mat";
        const string PrefabFolder = "Assets/_Project/Prefabs/Authoring";

        [MenuItem("World Foundation/Build Sandyan Master Level")]
        public static void BuildMasterLevel()
        {
            Debug.Log("[SandyanLevelBuilder] Starting Sandyan Master Level Generation...");

            // 1. Ensure authoring prefabs exist
            AuthoringPrefabGenerator.GeneratePrefabs();

            // 2. Open or get Scene
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Failed to open scene at {ScenePath}");
            }

            // 3. Setup Shared Material
            var sharedMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (sharedMat == null)
            {
                throw new InvalidOperationException($"Shared Material missing at {MaterialPath}");
            }

            // 4. Setup Village Environment Root
            var env = UnityEngine.Object.FindAnyObjectByType<VillageEnvironment>();
            if (env == null)
            {
                var envGo = new GameObject("Village_Environment");
                env = envGo.AddComponent<VillageEnvironment>();
            }
            var def = AssetDatabase.LoadAssetAtPath<VillageSceneDefinition>("Assets/_Project/Foundation/Villages/Sandyan.asset");
            env.Definition = def;
            env.PlayableBounds = new Bounds(Vector3.zero, new Vector3(300f, 30f, 300f));
            env.CameraAngles = new Vector3(55f, 0f, 0f);
            env.CameraDistance = 95f;
            env.CameraFieldOfView = 60f;

            // 5. Setup Terrain & Sculpting
            var terrain = SetupTerrain();

            // 6. Purge Legacy Objects under Village_Environment & Scene Roots
            PurgeOldEntities(env, scene);

            // 7. Build Civic Plaza (Well, Warehouse, Market, Props)
            BuildCivicPlaza(env, terrain, sharedMat, def);

            // 8. Build Residential District (6 Houses + 4 Tents)
            BuildResidentialDistrict(env, terrain, sharedMat);

            // 9. Build Agricultural Zone (2 Wheat Fields + 1 Vegetable Plot + 8 Fruit Trees)
            BuildAgriculturalZone(env, terrain, sharedMat, def);

            // 10. Build Nature Perimeter (Trees + Rocks on Ridges)
            BuildNaturePerimeter(env, terrain, sharedMat);

            // 11. Build Dual-Lane Highway Gates
            BuildHighwayGates(env, terrain);

            // 12. Setup Modular Player & NPC Characters
            CharacterSetupBuilder.SetupPlayerAndNPC();

            // 13. Save Scene and Assets
            EditorUtility.SetDirty(terrain.terrainData);
            EditorUtility.SetDirty(env);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[SandyanLevelBuilder] Sandyan Master Level Successfully Built and Saved! 🌲🏛️🌾✨");
        }

        static Terrain SetupTerrain()
        {
            var terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
            TerrainData tData = null;
            if (terrain != null && terrain.terrainData != null)
            {
                tData = terrain.terrainData;
            }
            else
            {
                tData = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            }

            if (tData == null)
            {
                tData = new TerrainData();
                AssetDatabase.CreateAsset(tData, TerrainDataPath);
            }

            // Set size and placement
            tData.size = new Vector3(300f, 30f, 300f);

            GameObject terrainGo;
            if (terrain == null)
            {
                terrainGo = Terrain.CreateTerrainGameObject(tData);
                terrainGo.name = "Terrain";
                terrain = terrainGo.GetComponent<Terrain>();
            }
            else
            {
                terrainGo = terrain.gameObject;
                terrain.terrainData = tData;
                var col = terrainGo.GetComponent<TerrainCollider>();
                if (col != null) col.terrainData = tData;
            }

            terrainGo.transform.position = new Vector3(-150f, 0f, -150f);

            // Setup 6 PBR Layers
            string[] layerPaths = new string[]
            {
                "Assets/_Project/Art/TerrainLayers/Layer_LushGrass.terrainlayer",
                "Assets/_Project/Art/TerrainLayers/Layer_WildMeadow.terrainlayer",
                "Assets/_Project/Art/TerrainLayers/Layer_FertileSoil.terrainlayer",
                "Assets/_Project/Art/TerrainLayers/Layer_GravelPath.terrainlayer",
                "Assets/_Project/Art/TerrainLayers/Layer_MountainRock.terrainlayer",
                "Assets/_Project/Art/TerrainLayers/Layer_RiverSand.terrainlayer"
            };

            var layers = new TerrainLayer[6];
            for (int i = 0; i < 6; i++)
            {
                layers[i] = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPaths[i]);
                if (layers[i] == null)
                {
                    Debug.LogWarning($"TerrainLayer missing at {layerPaths[i]}, creating fallback layer.");
                    layers[i] = new TerrainLayer();
                    layers[i].name = Path.GetFileNameWithoutExtension(layerPaths[i]);
                    AssetDatabase.CreateAsset(layers[i], layerPaths[i]);
                }
            }
            tData.terrainLayers = layers;

            // Sculpt Heightmap
            int hRes = tData.heightmapResolution;
            float[,] heights = new float[hRes, hRes];
            for (int z = 0; z < hRes; z++)
            {
                float wz = -150f + (z / (float)(hRes - 1)) * 300f;
                for (int x = 0; x < hRes; x++)
                {
                    float wx = -150f + (x / (float)(hRes - 1)) * 300f;
                    float r = Mathf.Sqrt(wx * wx + wz * wz);
                    float h = 0f;

                    if (r > 48f)
                    {
                        // Outer perimeter ridges (r = 48 to 140m)
                        float t = Mathf.Clamp01((r - 48f) / 80f);
                        float smoothT = t * t * (3f - 2f * t); // Smoothstep curve
                        h = smoothT * 12.0f;
                        // Add gentle ridge undulations
                        h += Mathf.Sin(wx * 0.05f) * Mathf.Cos(wz * 0.05f) * 2.0f * smoothT;
                    }
                    else
                    {
                        // Flat gentle village center (0.0m - 0.4m), slope < 2 deg
                        h = Mathf.PerlinNoise(wx * 0.02f + 10f, wz * 0.02f + 10f) * 0.35f;
                    }

                    // Water depression in east (wx in [45, 75], wz in [-25, 25])
                    if (wx > 40f && wx < 80f && wz > -30f && wz < 30f)
                    {
                        float depT = Mathf.Clamp01(1f - Mathf.Abs(wx - 60f) / 20f) * Mathf.Clamp01(1f - Mathf.Abs(wz) / 30f);
                        h = Mathf.Max(0f, h - depT * 1.5f);
                    }

                    heights[z, x] = Mathf.Clamp01(h / 30f);
                }
            }
            tData.SetHeights(0, 0, heights);

            // Paint Splatmap (Alphamap) strictly normalized to 1.0 per pixel
            int aRes = tData.alphamapResolution;
            float[,,] alphas = new float[aRes, aRes, 6];
            for (int z = 0; z < aRes; z++)
            {
                float wz = -150f + (z / (float)(aRes - 1)) * 300f;
                for (int x = 0; x < aRes; x++)
                {
                    float wx = -150f + (x / (float)(aRes - 1)) * 300f;
                    float r = Mathf.Sqrt(wx * wx + wz * wz);

                    float wGrass = 0f, wMeadow = 0f, wSoil = 0f, wPath = 0f, wRock = 0f, wSand = 0f;

                    // Streets & Plaza
                    bool inPlaza = (Mathf.Abs(wx) <= 16f && Mathf.Abs(wz) <= 12f);
                    bool inAvenue = (wx >= -36f && wx <= -16f && wz >= -18f && wz <= 28f);
                    bool inGateRoad = (wx >= -50f && wx <= 0f && wz >= -32f && wz <= -20f);

                    if (inPlaza || inAvenue || inGateRoad)
                    {
                        wPath = 0.85f;
                        wGrass = 0.15f;
                    }
                    // Agricultural Zone
                    else if (wx >= 12f && wx <= 42f && wz >= -36f && wz <= 18f)
                    {
                        wSoil = 0.90f;
                        wGrass = 0.10f;
                    }
                    // East Water Depression
                    else if (wx >= 42f && wx <= 78f && Mathf.Abs(wz) <= 26f)
                    {
                        wSand = 0.80f;
                        wMeadow = 0.20f;
                    }
                    // Perimeter High Ridges
                    else if (r > 70f)
                    {
                        float hillT = Mathf.Clamp01((r - 70f) / 50f);
                        wRock = 0.65f * hillT;
                        wMeadow = 0.35f * hillT + (1f - hillT) * 0.5f;
                        wGrass = (1f - hillT) * 0.5f;
                    }
                    // Transition Mid-Ground
                    else if (r > 45f)
                    {
                        wMeadow = 0.60f;
                        wGrass = 0.40f;
                    }
                    else
                    {
                        // Village Lawn Default
                        wGrass = 0.85f;
                        wMeadow = 0.15f;
                    }

                    // Strict normalization sum == 1.0
                    float sum = wGrass + wMeadow + wSoil + wPath + wRock + wSand;
                    if (sum <= 0.0001f) { wGrass = 1f; sum = 1f; }
                    alphas[z, x, 0] = wGrass / sum;
                    alphas[z, x, 1] = wMeadow / sum;
                    alphas[z, x, 2] = wSoil / sum;
                    alphas[z, x, 3] = wPath / sum;
                    alphas[z, x, 4] = wRock / sum;
                    alphas[z, x, 5] = wSand / sum;
                }
            }
            tData.SetAlphamaps(0, 0, alphas);

            return terrain;
        }

        static void PurgeOldEntities(VillageEnvironment env, Scene scene)
        {
            var toDestroy = new List<GameObject>();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name.StartsWith("tree") || go.name == "Resource" || go.name.StartsWith("Temp_") ||
                    go.name == "Player_Knight" || go.name == "NPC_Villager_Alden")
                {
                    toDestroy.Add(go);
                }
            }

            for (int i = 0; i < env.transform.childCount; i++)
            {
                var child = env.transform.GetChild(i).gameObject;
                if (child.name == "[Civic_Plaza]" || child.name == "[Residential_District]" ||
                    child.name == "[Agricultural_Zone]" || child.name == "[Nature_Perimeter]" ||
                    child.name == "[Gates]")
                {
                    toDestroy.Add(child);
                }
            }

            foreach (var d in toDestroy)
            {
                if (d != null) UnityEngine.Object.DestroyImmediate(d);
            }
        }

        static void BuildCivicPlaza(VillageEnvironment env, Terrain terrain, Material mat, VillageSceneDefinition def)
        {
            var root = new GameObject("[Civic_Plaza]");
            root.transform.SetParent(env.transform, false);

            // 1. Fresh Water Well at (0, y, 0)
            Vector3 wellPos = new Vector3(0f, 0f, 0f);
            wellPos.y = terrain.SampleHeight(wellPos);
            var wellPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Prefab_WaterWell.prefab");
            var well = (GameObject)PrefabUtility.InstantiatePrefab(wellPrefab, root.transform);
            well.name = "Civic_WaterWell";
            well.transform.position = wellPos;
            var wellSite = well.GetComponent<ResourceSiteAuthoring>();
            if (wellSite != null)
            {
                wellSite.Village = def;
                wellSite.Definition = new ResourceSiteDefinition
                {
                    Id = "well_fresh_01",
                    Kind = ResourceKind.Water,
                    X = 0f,
                    Z = 0f,
                    Capacity = 2000.0,
                    Initial = 1500.0,
                    RenewalPerDay = 500.0,
                    DetectionMetres = 30.0
                };
            }

            // 2. Communal Granary at (-12, y, 8)
            Vector3 whPos = new Vector3(-12f, 0f, 8f);
            whPos.y = terrain.SampleHeight(whPos);
            var whPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Prefab_CommunalWarehouse.prefab");
            var wh = (GameObject)PrefabUtility.InstantiatePrefab(whPrefab, root.transform);
            wh.name = "Communal_Warehouse";
            wh.transform.position = whPos;
            var whBld = wh.GetComponent<BuildingAuthoring>();
            if (whBld != null)
            {
                whBld.Kind = BuildingKind.CommunalWarehouse;
                whBld.BuildingName = "Communal Granary";
                whBld.FoodStorageCapacity = 5000f;
                whBld.WaterStorageCapacity = 5000f;
            }

            // 3. Market Bazaar at (10, y, -6)
            Vector3 mktPos = new Vector3(10f, 0f, -6f);
            mktPos.y = terrain.SampleHeight(mktPos);
            var mktPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Prefab_MarketBazaar.prefab");
            var mkt = (GameObject)PrefabUtility.InstantiatePrefab(mktPrefab, root.transform);
            mkt.name = "Market_Bazaar";
            mkt.transform.position = mktPos;
            var mktBld = mkt.GetComponent<BuildingAuthoring>();
            if (mktBld != null)
            {
                mktBld.Kind = BuildingKind.MarketBazaar;
                mktBld.BuildingName = "Market Bazaar";
                mktBld.IsMarketStall = true;
                mktBld.StoredCoins = 250f;
            }

            // 4. Civic Props (Barrels, Crates, Wheelbarrow) - scaled 2.5x to realistic waist/chest height
            Vector3 propScale = new Vector3(2.5f, 2.5f, 2.5f);
            SpawnProp("Assets/_Project/Art/MedievalVillage/Props/barrel.obj", new Vector3(-10f, 0f, 10f), root.transform, terrain, mat, propScale);
            SpawnProp("Assets/_Project/Art/MedievalVillage/Props/barrel.obj", new Vector3(-14f, 0f, 6f), root.transform, terrain, mat, propScale);
            SpawnProp("Assets/_Project/Art/MedievalVillage/Props/crate_A_big.obj", new Vector3(-13f, 0f, 11f), root.transform, terrain, mat, propScale);
            SpawnProp("Assets/_Project/Art/MedievalVillage/Props/crate_A_big.obj", new Vector3(8f, 0f, -8f), root.transform, terrain, mat, propScale);
            SpawnProp("Assets/_Project/Art/MedievalVillage/Props/wheelbarrow.obj", new Vector3(-9f, 0f, 7f), root.transform, terrain, mat, propScale);
        }

        static void BuildResidentialDistrict(VillageEnvironment env, Terrain terrain, Material mat)
        {
            var root = new GameObject("[Residential_District]");
            root.transform.SetParent(env.transform, false);

            var housePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Prefab_House.prefab");
            var tentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Prefab_CampTent.prefab");

            // 6 Houses (Eastern row X=-20, Western row X=-32)
            Vector2[] houseCoords = new Vector2[]
            {
                new Vector2(-20f, 14f), new Vector2(-20f, 2f), new Vector2(-20f, -10f),
                new Vector2(-32f, 14f), new Vector2(-32f, 2f), new Vector2(-32f, -10f)
            };

            for (int i = 0; i < houseCoords.Length; i++)
            {
                Vector3 pos = new Vector3(houseCoords[i].x, 0f, houseCoords[i].y);
                pos.y = terrain.SampleHeight(pos);
                var h = (GameObject)PrefabUtility.InstantiatePrefab(housePrefab, root.transform);
                h.name = $"House_{i + 1:D2}";
                h.transform.position = pos;
                var b = h.GetComponent<BuildingAuthoring>();
                if (b != null)
                {
                    b.Kind = BuildingKind.House;
                    b.BuildingName = $"Cottage {i + 1}";
                    b.ColdInsulation = 1.6f;
                    b.HeatShade = 0.9f;
                    b.ComfortBonus = 25f;
                    b.FoodStorageCapacity = 60f;
                    b.WaterStorageCapacity = 60f;
                }
            }

            // 4 Shelter Tents
            Vector2[] tentCoords = new Vector2[]
            {
                new Vector2(-14f, 24f), new Vector2(-26f, 26f),
                new Vector2(-14f, -20f), new Vector2(-26f, -20f)
            };

            for (int i = 0; i < tentCoords.Length; i++)
            {
                Vector3 pos = new Vector3(tentCoords[i].x, 0f, tentCoords[i].y);
                pos.y = terrain.SampleHeight(pos);
                var t = (GameObject)PrefabUtility.InstantiatePrefab(tentPrefab, root.transform);
                t.name = $"CampTent_{i + 1:D2}";
                t.transform.position = pos;
                var b = t.GetComponent<BuildingAuthoring>();
                if (b != null)
                {
                    b.Kind = BuildingKind.Camp;
                    b.BuildingName = $"Shelter Tent {i + 1}";
                    b.ColdInsulation = 0.7f;
                    b.HeatShade = 0.6f;
                    b.ComfortBonus = 10f;
                    b.FoodStorageCapacity = 15f;
                    b.WaterStorageCapacity = 15f;
                }
            }
        }

        static void BuildAgriculturalZone(VillageEnvironment env, Terrain terrain, Material mat, VillageSceneDefinition def)
        {
            var root = new GameObject("[Agricultural_Zone]");
            root.transform.SetParent(env.transform, false);

            // 1. North Wheat Field at (28, y, 10)
            Vector3 nwPos = new Vector3(28f, 0f, 10f);
            nwPos.y = terrain.SampleHeight(nwPos);
            var nwField = new GameObject("WheatField_North");
            nwField.transform.SetParent(root.transform, false);
            nwField.transform.position = nwPos;
            var nwSite = nwField.AddComponent<ResourceSiteAuthoring>();
            nwSite.Village = def;
            nwSite.Definition = new ResourceSiteDefinition
            {
                Id = "wheat_field_north",
                Kind = ResourceKind.Food,
                X = 28f,
                Z = 10f,
                Capacity = 1200.0,
                Initial = 600.0,
                RenewalPerDay = 200.0,
                DetectionMetres = 30.0
            };
            SpawnCropVisuals(nwField, "Assets/_Project/Art/NatureKit/Crops/crops-wheatstagea.obj", 4, 3, 2.0f, terrain, mat);

            // 2. South Wheat Field at (28, y, -4)
            Vector3 swPos = new Vector3(28f, 0f, -4f);
            swPos.y = terrain.SampleHeight(swPos);
            var swField = new GameObject("WheatField_South");
            swField.transform.SetParent(root.transform, false);
            swField.transform.position = swPos;
            var swSite = swField.AddComponent<ResourceSiteAuthoring>();
            swSite.Village = def;
            swSite.Definition = new ResourceSiteDefinition
            {
                Id = "wheat_field_south",
                Kind = ResourceKind.Food,
                X = 28f,
                Z = -4f,
                Capacity = 1200.0,
                Initial = 600.0,
                RenewalPerDay = 200.0,
                DetectionMetres = 30.0
            };
            SpawnCropVisuals(swField, "Assets/_Project/Art/NatureKit/Crops/crops-wheatstagea.obj", 4, 3, 2.0f, terrain, mat);

            // 3. Vegetable Plot at (20, y, -18)
            Vector3 vegPos = new Vector3(20f, 0f, -18f);
            vegPos.y = terrain.SampleHeight(vegPos);
            var vegPlot = new GameObject("VegetablePlot_01");
            vegPlot.transform.SetParent(root.transform, false);
            vegPlot.transform.position = vegPos;
            var vegSite = vegPlot.AddComponent<ResourceSiteAuthoring>();
            vegSite.Village = def;
            vegSite.Definition = new ResourceSiteDefinition
            {
                Id = "vegetable_plot_01",
                Kind = ResourceKind.Food,
                X = 20f,
                Z = -18f,
                Capacity = 600.0,
                Initial = 300.0,
                RenewalPerDay = 80.0,
                DetectionMetres = 25.0
            };
            SpawnCropVisuals(vegPlot, "Assets/_Project/Art/NatureKit/Crops/crop-pumpkin.obj", 3, 2, 2.5f, terrain, mat);

            // 4. Fruit Orchard: 8 Fruit Trees
            var treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Prefab_FruitTree.prefab");
            Vector2[] orchardCoords = new Vector2[]
            {
                new Vector2(16f, -26f), new Vector2(22f, -26f), new Vector2(28f, -26f), new Vector2(34f, -26f),
                new Vector2(16f, -32f), new Vector2(22f, -32f), new Vector2(28f, -32f), new Vector2(34f, -32f)
            };

            for (int i = 0; i < orchardCoords.Length; i++)
            {
                Vector3 pos = new Vector3(orchardCoords[i].x, 0f, orchardCoords[i].y);
                pos.y = terrain.SampleHeight(pos);
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab, root.transform);
                tree.name = $"FruitTree_{i + 1:D2}";
                tree.transform.position = pos;
                var site = tree.GetComponent<ResourceSiteAuthoring>();
                if (site != null)
                {
                    site.Village = def;
                    site.Definition = new ResourceSiteDefinition
                    {
                        Id = $"orchard_tree_{i + 1:D2}",
                        Kind = ResourceKind.Food,
                        X = pos.x,
                        Z = pos.z,
                        Capacity = 500.0,
                        Initial = 250.0,
                        RenewalPerDay = 60.0,
                        DetectionMetres = 20.0
                    };
                }
            }
        }

        static void BuildNaturePerimeter(VillageEnvironment env, Terrain terrain, Material mat)
        {
            var root = new GameObject("[Nature_Perimeter]");
            root.transform.SetParent(env.transform, false);

            string[] treeModels = new string[]
            {
                "Assets/_Project/Art/MedievalVillage/Nature/tree_single_A.obj",
                "Assets/_Project/Art/MedievalVillage/Nature/tree_single_B.obj"
            };

            string[] rockModels = new string[]
            {
                "Assets/_Project/Art/MedievalVillage/Nature/rock_single_A.obj",
                "Assets/_Project/Art/MedievalVillage/Nature/rock_single_B.obj"
            };

            // Spawn 36 perimeter trees on outer ridge slopes (r = 55m to 125m)
            int treeCount = 36;
            for (int i = 0; i < treeCount; i++)
            {
                float angle = (i / (float)treeCount) * Mathf.PI * 2f;
                float r = 58f + Mathf.Sin(i * 3.7f) * 22f; // Varied radius 55m - 80m
                float wx = Mathf.Cos(angle) * r;
                float wz = Mathf.Sin(angle) * r;

                // Skip gate corridor (wx in [-50, -35], wz in [-35, -18])
                if (wx < -35f && wz > -38f && wz < -18f) continue;

                Vector3 pos = new Vector3(wx, 0f, wz);
                pos.y = terrain.SampleHeight(pos);

                string mPath = treeModels[i % treeModels.Length];
                var mObj = AssetDatabase.LoadAssetAtPath<GameObject>(mPath);
                if (mObj == null) continue;

                var treeGo = new GameObject($"PerimeterTree_{i + 1:D2}");
                treeGo.transform.SetParent(root.transform, false);
                treeGo.transform.position = pos;
                treeGo.transform.rotation = Quaternion.Euler(0f, (i * 47f) % 360f, 0f);

                // Trunk CapsuleCollider ONLY (R=0.5m, H=5.0m, uncollided canopy)
                var col = treeGo.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 2.5f, 0f);
                col.radius = 0.5f;
                col.height = 5.0f;

                float treeScale = 3.5f + (i % 3) * 0.5f;
                AttachModelVisual(treeGo, mObj, mat, Vector3.one * treeScale);
            }

            // Spawn 16 perimeter rock formations on ridge crests
            int rockCount = 16;
            for (int i = 0; i < rockCount; i++)
            {
                float angle = (i / (float)rockCount) * Mathf.PI * 2f + 0.15f;
                float r = 75f + Mathf.Cos(i * 2.3f) * 20f;
                float wx = Mathf.Cos(angle) * r;
                float wz = Mathf.Sin(angle) * r;

                Vector3 pos = new Vector3(wx, 0f, wz);
                pos.y = terrain.SampleHeight(pos);

                string mPath = rockModels[i % rockModels.Length];
                var mObj = AssetDatabase.LoadAssetAtPath<GameObject>(mPath);
                if (mObj == null) continue;

                var rockGo = new GameObject($"PerimeterRock_{i + 1:D2}");
                rockGo.transform.SetParent(root.transform, false);
                rockGo.transform.position = pos;
                rockGo.transform.rotation = Quaternion.Euler(0f, (i * 83f) % 360f, 0f);
                float rockScale = 2.0f + (i % 3) * 0.6f;
                rockGo.transform.localScale = Vector3.one * rockScale;

                var box = rockGo.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.2f, 0f);
                box.size = new Vector3(3f, 2.4f, 3f);

                AttachModelVisual(rockGo, mObj, mat);
            }
        }

        static void BuildHighwayGates(VillageEnvironment env, Terrain terrain)
        {
            var root = new GameObject("[Gates]");
            root.transform.SetParent(env.transform, false);

            // Dual-Lane Gates separated by 6.0m (>> 4.0m minimum)
            Vector3 entPos = new Vector3(-45f, 0f, -30f);
            entPos.y = terrain.SampleHeight(entPos);
            var entGo = new GameObject("EntranceGate");
            entGo.transform.SetParent(root.transform, false);
            entGo.transform.position = entPos;

            Vector3 exitPos = new Vector3(-45f, 0f, -24f);
            exitPos.y = terrain.SampleHeight(exitPos);
            var exitGo = new GameObject("ExitGate");
            exitGo.transform.SetParent(root.transform, false);
            exitGo.transform.position = exitPos;
        }

        static void SpawnProp(string modelPath, Vector3 localPos, Transform parent, Terrain terrain, Material mat, Vector3? scale = null)
        {
            var mObj = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (mObj == null) return;

            localPos.y = terrain.SampleHeight(localPos);
            var go = new GameObject(Path.GetFileNameWithoutExtension(modelPath));
            go.transform.SetParent(parent, false);
            go.transform.position = localPos;

            AttachModelVisual(go, mObj, mat, scale ?? Vector3.one);
        }

        static void SpawnCropVisuals(GameObject parent, string modelPath, int cols, int rows, float spacing, Terrain terrain, Material mat)
        {
            var mObj = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (mObj == null) return;

            Vector3 basePos = parent.transform.position;
            float startX = -((cols - 1) * spacing) * 0.5f;
            float startZ = -((rows - 1) * spacing) * 0.5f;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Vector3 worldPos = basePos + new Vector3(startX + c * spacing, 0f, startZ + r * spacing);
                    worldPos.y = terrain.SampleHeight(worldPos);

                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(mObj, parent.transform);
                    visual.transform.position = worldPos;
                    visual.transform.localRotation = Quaternion.Euler(0f, ((r + c) * 35f) % 360f, 0f);

                    if (mat != null)
                    {
                        foreach (var rend in visual.GetComponentsInChildren<Renderer>(true))
                        {
                            rend.sharedMaterial = mat;
                        }
                    }
                }
            }
        }

        static void AttachModelVisual(GameObject parent, GameObject modelObj, Material mat, Vector3? scale = null)
        {
            if (modelObj != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(modelObj, parent.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = scale ?? Vector3.one;

                if (mat != null)
                {
                    foreach (var rend in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        rend.sharedMaterial = mat;
                    }
                }
            }
        }
    }
}
