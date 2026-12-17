using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace WorldFoundation.Editor
{
    public static class AuthoringPrefabGenerator
    {
        const string PrefabFolder = "Assets/_Project/Prefabs/Authoring";
        const string MaterialPath = "Assets/_Project/Art/MedievalVillage/Materials/M_Medieval_Shared.mat";

        [MenuItem("World Foundation/Create or Update Authoring Prefabs")]
        public static void GeneratePrefabs()
        {
            if (!Directory.Exists(PrefabFolder))
            {
                Directory.CreateDirectory(PrefabFolder);
                AssetDatabase.Refresh();
            }

            var sharedMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);

            CreateWellPrefab(sharedMat);
            CreateHousePrefab(sharedMat);
            CreateTentPrefab(sharedMat);
            CreateWarehousePrefab(sharedMat);
            CreateMarketPrefab(sharedMat);
            CreateFruitTreePrefab(sharedMat);
            CreateSurvivorPrefab(sharedMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void CreateWellPrefab(Material mat)
        {
            string path = $"{PrefabFolder}/Prefab_WaterWell.prefab";

            string modelPath = "Assets/_Project/Art/MedievalVillage/Buildings/Blue/building_well_blue.obj";
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

            var go = new GameObject("Prefab_WaterWell");
            try
            {
                AttachVisual(go, modelObj, mat, new Vector3(3.0f, 3.0f, 3.0f));
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 1.25f, 0);
                col.size = new Vector3(2.2f, 2.5f, 2.2f);

                var site = go.AddComponent<ResourceSiteAuthoring>();
                site.Definition = new ResourceSiteDefinition
                {
                    Id = "well_01",
                    Kind = ResourceKind.Water,
                    Capacity = 2000.0,
                    Initial = 800.0,
                    RenewalPerDay = 300.0,
                    DetectionMetres = 25.0
                };
                site.HideUntilDiscovered = false;

                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void CreateHousePrefab(Material mat)
        {
            string path = $"{PrefabFolder}/Prefab_House.prefab";

            string modelPath = "Assets/_Project/Art/MedievalVillage/Buildings/Blue/building_home_A_blue.obj";
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

            var go = new GameObject("Prefab_House");
            try
            {
                AttachVisual(go, modelObj, mat, new Vector3(6.0f, 6.0f, 6.0f));
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 2.7f, 0);
                col.size = new Vector3(4.8f, 5.4f, 5.2f);

                var b = go.AddComponent<BuildingAuthoring>();
                b.Kind = BuildingKind.House;
                b.BuildingName = "Dwelling House";
                b.ColdInsulation = 1.6f;
                b.HeatShade = 0.9f;
                b.WeatherExposure = 0.0f;
                b.ComfortBonus = 25.0f;
                b.FoodStorageCapacity = 60.0f;
                b.WaterStorageCapacity = 60.0f;

                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void CreateTentPrefab(Material mat)
        {
            string path = $"{PrefabFolder}/Prefab_CampTent.prefab";

            string modelPath = "Assets/_Project/Art/MedievalVillage/Props/tent.obj";
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

            var go = new GameObject("Prefab_CampTent");
            try
            {
                AttachVisual(go, modelObj, mat, new Vector3(4.5f, 4.5f, 4.5f));
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 1.15f, 0);
                col.size = new Vector3(2.4f, 2.3f, 2.4f);

                var b = go.AddComponent<BuildingAuthoring>();
                b.Kind = BuildingKind.Camp;
                b.BuildingName = "Camp Tent";
                b.ColdInsulation = 0.7f;
                b.HeatShade = 0.6f;
                b.WeatherExposure = 0.3f;
                b.ComfortBonus = 10.0f;
                b.FoodStorageCapacity = 15.0f;
                b.WaterStorageCapacity = 15.0f;

                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void CreateWarehousePrefab(Material mat)
        {
            string path = $"{PrefabFolder}/Prefab_CommunalWarehouse.prefab";

            string modelPath = "Assets/_Project/Art/MedievalVillage/Buildings/Neutral/building_grain.obj";
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

            var go = new GameObject("Prefab_CommunalWarehouse");
            try
            {
                AttachVisual(go, modelObj, mat, new Vector3(6.0f, 6.0f, 6.0f));
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 2.9f, 0);
                col.size = new Vector3(7.5f, 5.8f, 7.5f);

                var b = go.AddComponent<BuildingAuthoring>();
                b.Kind = BuildingKind.CommunalWarehouse;
                b.BuildingName = "Communal Granary";
                b.FoodStorageCapacity = 5000.0f;
                b.WaterStorageCapacity = 5000.0f;

                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void CreateMarketPrefab(Material mat)
        {
            string path = $"{PrefabFolder}/Prefab_MarketBazaar.prefab";

            string modelPath = "Assets/_Project/Art/MedievalVillage/Buildings/Blue/building_market_blue.obj";
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

            var go = new GameObject("Prefab_MarketBazaar");
            try
            {
                AttachVisual(go, modelObj, mat, new Vector3(4.5f, 4.5f, 4.5f));
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 2.2f, 0);
                col.size = new Vector3(8.2f, 4.4f, 6.0f);

                var b = go.AddComponent<BuildingAuthoring>();
                b.Kind = BuildingKind.MarketBazaar;
                b.BuildingName = "Market Bazaar";
                b.IsMarketStall = true;
                b.StoredCoins = 250.0f;

                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void CreateFruitTreePrefab(Material mat)
        {
            string path = $"{PrefabFolder}/Prefab_FruitTree.prefab";

            string modelPath = "Assets/_Project/Art/MedievalVillage/Nature/tree_single_A.obj";
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

            var go = new GameObject("Prefab_FruitTree");
            try
            {
                AttachVisual(go, modelObj, mat, new Vector3(3.5f, 3.5f, 3.5f));
                var col = go.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0, 2.5f, 0);
                col.radius = 0.5f;
                col.height = 5.0f;

                var site = go.AddComponent<ResourceSiteAuthoring>();
                site.Definition = new ResourceSiteDefinition
                {
                    Id = "orchard_tree_01",
                    Kind = ResourceKind.Food,
                    Capacity = 500.0,
                    Initial = 250.0,
                    RenewalPerDay = 60.0,
                    DetectionMetres = 20.0
                };
                site.HideUntilDiscovered = false;

                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void CreateSurvivorPrefab(Material mat)
        {
            string path = $"{PrefabFolder}/Prefab_SurvivorAgent.prefab";
            if (File.Exists(path)) return;

            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Prefab_SurvivorAgent";
            try
            {
                go.transform.localScale = new Vector3(0.85f, 0.95f, 0.85f);
                var bodyRenderer = go.GetComponent<Renderer>();
                if (mat != null) bodyRenderer.sharedMaterial = mat;

                var homeGo = new GameObject("Home_Anchor");
                homeGo.transform.SetParent(go.transform, false);
                homeGo.transform.localPosition = Vector3.zero;

                var waterGo = new GameObject("Water_Access");
                waterGo.transform.SetParent(go.transform, false);
                waterGo.transform.localPosition = new Vector3(0, 0, 1.5f);

                var foodGo = new GameObject("Food_Access");
                foodGo.transform.SetParent(go.transform, false);
                foodGo.transform.localPosition = new Vector3(1.5f, 0, 0);

                var labelGo = new GameObject("Label");
                labelGo.transform.SetParent(go.transform, false);
                labelGo.transform.localPosition = new Vector3(0, 1.4f, 0);
                var textMesh = labelGo.AddComponent<TextMesh>();
                textMesh.fontSize = 24;
                textMesh.characterSize = 0.08f;
                textMesh.anchor = TextAnchor.MiddleCenter;
                textMesh.alignment = TextAlignment.Center;
                textMesh.color = Color.white;
                textMesh.text = "Survivor";

                var view = go.AddComponent<SurvivorView>();
                view.Home = homeGo.transform;
                view.WaterAccess = waterGo.transform;
                view.FoodAccess = foodGo.transform;
                view.Body = go.transform;
                view.BodyRenderer = bodyRenderer;
                view.Label = textMesh;

                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void AttachVisual(GameObject parent, GameObject modelObj, Material mat, Vector3? scale = null)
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
