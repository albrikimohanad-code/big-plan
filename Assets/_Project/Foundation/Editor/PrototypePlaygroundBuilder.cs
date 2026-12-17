using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WorldFoundation.EditorTools
{
    /// <summary>
    /// Purges all Unity Terrains across the project, imports UAL1_Standard.fbx Humanoid
    /// animations, builds 10 separate flat Greybox Prototype village scenes (0 duplicate Players,
    /// 10 unique NPCs each = 100 NPCs total), and wires ONE SinglePlayer + the 10 Prototype
    /// Villages into WorldDefinition.asset and VillageSceneRouter.
    /// </summary>
    public static class PrototypePlaygroundBuilder
    {
        const string ProtoRoot = "Assets/_Project/Prototype";
        const string AnimDir = "Assets/_Project/Prototype/Animations";
        const string UalFbxPath = "Assets/_Project/Prototype/Animations/UAL1_Standard.fbx";
        const string MatDir = "Assets/_Project/Prototype/Materials";
        const string PrefabDir = "Assets/_Project/Prototype/Prefabs";
        const string VillagesDir = "Assets/_Project/Foundation/Villages";
        const string WorldDefPath = "Assets/_Project/Foundation/WorldDefinition.asset";
        const string FoundationScenePath = "Assets/_Project/Foundation/WorldFoundation.unity";
        const string SandyanScenePath = "Assets/_Project/Foundation/Villages/Sandyan.unity";

        const string BasePlayerPrefab = "Assets/_Project/Prefabs/Authoring/Prefab_PlayerCharacter.prefab";
        const string BaseNpcPrefab = "Assets/_Project/Prefabs/Authoring/Prefab_VillageNPC.prefab";
        const string CatalogPath = "Assets/_Project/Art/Characters/ModularWardrobeCatalog.asset";

        struct VillageSpec
        {
            public string Id;
            public string Name;
            public string MapLabel;
            public Biome Biome;
            public float MeanTemp;
            public float TempSwing;
            public float MapXKm;
            public float MapYKm;
            public float ElevationM;
            public bool FreshWater;
            public string Economy;
            public string Faction;
            public float Prosperity;
            public float Defense;
            public Color GroundColor;
            public Color AccentColor;
            public Vector3 HallScale;
        }

        static readonly VillageSpec[] VillageSpecs =
        {
            new VillageSpec { Id="V_Proto_01", Name="Proto_01_Ironforge",      MapLabel="Ironforge",      Biome=Biome.Alpine,    MeanTemp=12f, TempSwing=9f,  MapXKm=-24f, MapYKm= 14f, ElevationM=850f, FreshWater=true,  Economy="Mining & Iron",        Faction="Iron Guild",       Prosperity=0.72f, Defense=0.80f, GroundColor=new Color(0.36f,0.38f,0.42f), AccentColor=new Color(0.55f,0.58f,0.65f), HallScale=new Vector3(7f,4.0f,5f) },
            new VillageSpec { Id="V_Proto_02", Name="Proto_02_Sunharvest",     MapLabel="Sunharvest",     Biome=Biome.Temperate, MeanTemp=23f, TempSwing=6f,  MapXKm=-12f, MapYKm= 14f, ElevationM=120f, FreshWater=true,  Economy="Grain & Agriculture",  Faction="Harvest Commune",  Prosperity=0.82f, Defense=0.35f, GroundColor=new Color(0.58f,0.52f,0.32f), AccentColor=new Color(0.85f,0.72f,0.28f), HallScale=new Vector3(8f,2.5f,6f) },
            new VillageSpec { Id="V_Proto_03", Name="Proto_03_Azureport",      MapLabel="Azureport",      Biome=Biome.Coastal,   MeanTemp=25f, TempSwing=4f,  MapXKm=  0f, MapYKm= 14f, ElevationM=  8f, FreshWater=true,  Economy="Maritime Trade",       Faction="Merchant League",  Prosperity=0.90f, Defense=0.50f, GroundColor=new Color(0.28f,0.42f,0.52f), AccentColor=new Color(0.35f,0.68f,0.88f), HallScale=new Vector3(9f,3.2f,5f) },
            new VillageSpec { Id="V_Proto_04", Name="Proto_04_Verdantvale",    MapLabel="Verdantvale",    Biome=Biome.Temperate, MeanTemp=19f, TempSwing=5f,  MapXKm= 12f, MapYKm= 14f, ElevationM=240f, FreshWater=true,  Economy="Timber & Herbs",       Faction="Forest Rangers",   Prosperity=0.64f, Defense=0.55f, GroundColor=new Color(0.28f,0.44f,0.30f), AccentColor=new Color(0.38f,0.68f,0.40f), HallScale=new Vector3(6f,3.0f,6f) },
            new VillageSpec { Id="V_Proto_05", Name="Proto_05_Crimsonbastion", MapLabel="Crimsonbastion", Biome=Biome.Arid,      MeanTemp=31f, TempSwing=11f, MapXKm= 24f, MapYKm= 14f, ElevationM=420f, FreshWater=false, Economy="Weapons & Garrison",   Faction="Red Garrison",     Prosperity=0.58f, Defense=0.95f, GroundColor=new Color(0.48f,0.28f,0.26f), AccentColor=new Color(0.80f,0.30f,0.28f), HallScale=new Vector3(7f,5.5f,7f) },
            new VillageSpec { Id="V_Proto_06", Name="Proto_06_Ambermarket",    MapLabel="Ambermarket",    Biome=Biome.Arid,      MeanTemp=34f, TempSwing=12f, MapXKm=-24f, MapYKm=-14f, ElevationM=180f, FreshWater=false, Economy="Spices & Silk",        Faction="Golden Caravan",   Prosperity=0.88f, Defense=0.45f, GroundColor=new Color(0.64f,0.52f,0.34f), AccentColor=new Color(0.92f,0.68f,0.25f), HallScale=new Vector3(8f,2.8f,8f) },
            new VillageSpec { Id="V_Proto_07", Name="Proto_07_Frostwatch",     MapLabel="Frostwatch",     Biome=Biome.Alpine,    MeanTemp= 3f, TempSwing=8f,  MapXKm=-12f, MapYKm=-14f, ElevationM=1350f,FreshWater=true,  Economy="Furs & Stone",         Faction="North Watchers",   Prosperity=0.46f, Defense=0.85f, GroundColor=new Color(0.55f,0.60f,0.66f), AccentColor=new Color(0.75f,0.85f,0.95f), HallScale=new Vector3(6f,4.8f,5f) },
            new VillageSpec { Id="V_Proto_08", Name="Proto_08_Shadowhollow",   MapLabel="Shadowhollow",   Biome=Biome.Wetland,   MeanTemp=17f, TempSwing=4f,  MapXKm=  0f, MapYKm=-14f, ElevationM= 25f, FreshWater=true,  Economy="Alchemy & Contraband", Faction="Shadow Syndicate", Prosperity=0.68f, Defense=0.65f, GroundColor=new Color(0.30f,0.26f,0.38f), AccentColor=new Color(0.60f,0.35f,0.78f), HallScale=new Vector3(5f,3.6f,6f) },
            new VillageSpec { Id="V_Proto_09", Name="Proto_09_Ivorycitadel",   MapLabel="Ivorycitadel",   Biome=Biome.Temperate, MeanTemp=21f, TempSwing=5f,  MapXKm= 12f, MapYKm=-14f, ElevationM=520f, FreshWater=true,  Economy="Lore & Medicine",      Faction="Scholar Order",    Prosperity=0.85f, Defense=0.70f, GroundColor=new Color(0.68f,0.66f,0.60f), AccentColor=new Color(0.90f,0.88f,0.80f), HallScale=new Vector3(7f,6.0f,7f) },
            new VillageSpec { Id="V_Proto_10", Name="Proto_10_Obsidiankiln",   MapLabel="Obsidiankiln",   Biome=Biome.Arid,      MeanTemp=29f, TempSwing=10f, MapXKm= 24f, MapYKm=-14f, ElevationM=310f, FreshWater=false, Economy="Ceramics & Glass",     Faction="Kiln Artisans",    Prosperity=0.74f, Defense=0.60f, GroundColor=new Color(0.22f,0.22f,0.25f), AccentColor=new Color(0.85f,0.45f,0.22f), HallScale=new Vector3(6f,3.4f,6f) },
        };

        [MenuItem("World Foundation/Setup Greybox Prototype Playground")]
        public static void BuildAll()
        {
            EnsureDirs();
            PurgeAllTerrains();

            var controller = BuildPrototypeAnimator();
            var playerPrefab = BuildProtoCharacterPrefab("Prefab_Proto_Player", isPlayer: true, controller);
            var npcPrefab = BuildProtoCharacterPrefab("Prefab_Proto_NPC", isPlayer: false, controller);
            var catalog = AssetDatabase.LoadAssetAtPath<ModularWardrobeCatalog>(CatalogPath);

            var sceneDefs = new List<VillageSceneDefinition>();
            var buildScenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(FoundationScenePath, true),
            };

            for (int vIdx = 0; vIdx < VillageSpecs.Length; vIdx++)
            {
                var spec = VillageSpecs[vIdx];
                string scenePath = $"{VillagesDir}/{spec.Name}.unity";
                string defPath = $"{VillagesDir}/{spec.Name}.asset";

                var def = EnsureVillageSceneDefinition(defPath, spec.Id);
                BuildVillageScene(vIdx, spec, scenePath, def, npcPrefab, catalog);
                def.Scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
                EditorUtility.SetDirty(def);

                sceneDefs.Add(def);
                buildScenes.Add(new EditorBuildSettingsScene(scenePath, true));
            }

            EditorBuildSettings.scenes = buildScenes.ToArray();
            UpdateWorldDefinition();
            WireFoundationScene(sceneDefs.ToArray(), playerPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(FoundationScenePath, OpenSceneMode.Single);
            Debug.Log("[PrototypePlaygroundBuilder] Replaced villages with 10 Prototype Villages (100 NPCs), 1 SinglePlayer, and UAL1_Standard Humanoid animations.");
        }

        [MenuItem("World Foundation/Purge All Terrains")]
        public static void PurgeAllTerrains()
        {
            string[] scenesToClean = { SandyanScenePath, FoundationScenePath };
            foreach (var sp in scenesToClean)
            {
                if (!File.Exists(sp)) continue;
                var sc = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                bool modified = false;
                foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
                {
                    if (t != null)
                    {
                        Object.DestroyImmediate(t.gameObject);
                        modified = true;
                    }
                }
                if (modified)
                {
                    if (sp == SandyanScenePath && GameObject.Find("Flat_Ground_Fallback") == null)
                    {
                        var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
                        plane.name = "Flat_Ground_Fallback";
                        plane.transform.position = Vector3.zero;
                        plane.transform.localScale = new Vector3(20f, 1f, 20f);
                    }
                    EditorSceneManager.MarkSceneDirty(sc);
                    EditorSceneManager.SaveScene(sc);
                }
            }

            foreach (var g in AssetDatabase.FindAssets("t:TerrainData"))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (!string.IsNullOrEmpty(p)) AssetDatabase.DeleteAsset(p);
            }
            if (Directory.Exists("Assets/Terrain")) AssetDatabase.DeleteAsset("Assets/Terrain");
            for (int i = 1; i <= 9; i++)
            {
                string matP = $"Assets/_Project/Foundation/Environment/Terrain{i}.mat";
                if (File.Exists(matP)) AssetDatabase.DeleteAsset(matP);
            }
        }

        static VillageSceneDefinition EnsureVillageSceneDefinition(string assetPath, string villageId)
        {
            var existing = AssetDatabase.LoadAssetAtPath<VillageSceneDefinition>(assetPath);
            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<VillageSceneDefinition>();
                AssetDatabase.CreateAsset(existing, assetPath);
            }
            existing.VillageId = villageId;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static void UpdateWorldDefinition()
        {
            var worldDef = AssetDatabase.LoadAssetAtPath<WorldDefinition>(WorldDefPath);
            if (worldDef == null) return;

            var list = new List<VillageDefinition>();
            foreach (var spec in VillageSpecs)
            {
                list.Add(new VillageDefinition
                {
                    Id = spec.Id,
                    Name = spec.Name,
                    MapLabel = spec.MapLabel,
                    MeanTemperature = spec.MeanTemp,
                    DailyTemperatureSwing = spec.TempSwing,
                    Weather = new WeatherPercentages
                    {
                        Sunny = spec.Biome == Biome.Arid ? 55 : (spec.Biome == Biome.Alpine ? 20 : (spec.Biome == Biome.Wetland ? 25 : 35)),
                        Cloudy = spec.Biome == Biome.Arid ? 20 : 25,
                        Rain = spec.Biome == Biome.Arid ? 5 : (spec.Biome == Biome.Wetland ? 30 : (spec.Biome == Biome.Alpine ? 20 : 25)),
                        Storm = 10,
                        Snow = spec.Biome == Biome.Alpine ? 20 : 0,
                        Fog = spec.Biome == Biome.Arid ? 0 : (spec.Biome == Biome.Wetland ? 10 : 5),
                        Heatwave = spec.Biome == Biome.Arid ? 10 : 0,
                    },
                    Geography = new VillageGeography
                    {
                        Biome = spec.Biome,
                        MapXKm = spec.MapXKm,
                        MapYKm = spec.MapYKm,
                        ElevationMeters = spec.ElevationM,
                        HasFreshWater = spec.FreshWater,
                    }
                });
            }

            worldDef.Settings.Villages = list;
            EditorUtility.SetDirty(worldDef);
        }

        static void WireFoundationScene(VillageSceneDefinition[] allDefs, GameObject playerPrefab)
        {
            if (!File.Exists(FoundationScenePath)) return;
            var sc = EditorSceneManager.OpenScene(FoundationScenePath, OpenSceneMode.Single);

            // Ensure strictly ONE SinglePlayer in WorldFoundation.unity
            var existingPlayer = GameObject.Find("Player_Proto") ?? GameObject.Find("Player_Knight");
            if (existingPlayer != null) Object.DestroyImmediate(existingPlayer);

            GameObject singlePlayer = null;
            if (playerPrefab != null)
            {
                singlePlayer = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                singlePlayer.name = "Player_Proto";
                singlePlayer.transform.position = Vector3.zero;
                singlePlayer.SetActive(false);
            }

            var router = Object.FindAnyObjectByType<VillageSceneRouter>(FindObjectsInactive.Include);
            if (router != null)
            {
                router.Villages = allDefs;
                router.SinglePlayer = singlePlayer;
                router.AutoEnterFirstVillage = false;
                if (router.CameraRig != null)
                {
                    router.CameraRig.MinDistance = 2.5f;
                    router.CameraRig.PlayerFollowDistance = 6.5f;
                    EditorUtility.SetDirty(router.CameraRig);
                }
                EditorUtility.SetDirty(router);
            }

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
        }

        static void BuildVillageScene(int vIdx, VillageSpec spec, string scenePath, VillageSceneDefinition def,
            GameObject npcPrefab, ModularWardrobeCatalog catalog)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var vGroundMat = EnsureMat($"M_{spec.Name}_Ground", spec.GroundColor);
            var vAccentMat = EnsureMat($"M_{spec.Name}_Accent", spec.AccentColor);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = $"{spec.Name}_FlatGround";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ground.GetComponent<Renderer>().sharedMaterial = vGroundMat;

            var sunGo = new GameObject($"{spec.Name}_Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            var envGo = new GameObject("VillageEnvironment");
            var env = envGo.AddComponent<VillageEnvironment>();
            env.Definition = def;
            env.Sun = sun;
            env.CameraAngles = new Vector3(32f, 0f, 0f);
            env.CameraDistance = 6.5f;
            env.PlayableBounds = new Bounds(Vector3.zero, new Vector3(60f, 30f, 60f));

            var profile = envGo.AddComponent<ProtoVillageProfile>();
            profile.VillageIndex = vIdx + 1;
            profile.VillageName = spec.Name;
            profile.BiomeType = spec.Biome.ToString();
            profile.EconomyFocus = spec.Economy;
            profile.FactionName = spec.Faction;
            profile.Prosperity = spec.Prosperity;
            profile.DefenseLevel = spec.Defense;
            profile.ResidentCount = 10;

            CreateBlock($"{spec.Name}_Hall", new Vector3(0f, spec.HallScale.y * 0.5f, 14f), spec.HallScale, vAccentMat);
            CreateBlock($"{spec.Name}_Market", new Vector3(-14f, 1.0f, -4f), new Vector3(4f, 2f, 3f), vAccentMat);
            CreateBlock($"{spec.Name}_Tower", new Vector3(14f, 2.5f, -6f), new Vector3(2.2f, 5f, 2.2f), vAccentMat);

            // Spawn ONLY 10 unique NPCs per village (NO duplicate Players inside villages!)
            if (npcPrefab != null)
            {
                int hatC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Headgear) : 1;
                int hairC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Hair) : 1;
                int faceC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.EyewearAndMasks) : 1;
                int underC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Top) : 1;
                int overC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Outerwear) : 1;
                int pantsC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Bottom) : 1;
                int shoesC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Footwear) : 1;

                for (int nIdx = 0; nIdx < 10; nIdx++)
                {
                    float angle = (nIdx / 10f) * Mathf.PI * 2f;
                    float radius = 6f + (nIdx % 3) * 3.5f;
                    Vector3 spawnPos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                    var npc = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab);
                    npc.name = $"V{(vIdx + 1):00}_NPC_{(nIdx + 1):00}";
                    npc.transform.position = spawnPos;
                    npc.transform.rotation = Quaternion.Euler(0f, (angle * Mathf.Rad2Deg + 90f) % 360f, 0f);

                    var view = npc.GetComponent<ModularCharacterView>();
                    if (view != null)
                    {
                        int seed = (vIdx + 1) * 1000 + (nIdx + 1) * 37;
                        var dna = CharacterDNA.GenerateRandom(seed, hatC, hairC, faceC, underC, overC, pantsC, shoesC);
                        view.UseAnimator = true;
                        view.ApplyDNA(dna);
                        EditorUtility.SetDirty(view);
                    }

                    var npcCtrl = npc.GetComponent<VillageNPCController>();
                    if (npcCtrl != null)
                    {
                        npcCtrl.NPCName = $"{spec.Name}_Resident_{nIdx + 1}";
                        npcCtrl.WalkSpeed = 1.5f + ((vIdx + nIdx) % 5) * 0.22f;
                        npcCtrl.PatrolWaypoints = new List<Vector3>
                        {
                            spawnPos,
                            new Vector3(Mathf.Cos(angle + 1.2f) * (radius + 2f), 0f, Mathf.Sin(angle + 1.2f) * (radius + 2f)),
                            new Vector3(Mathf.Cos(angle + 2.5f) * radius, 0f, Mathf.Sin(angle + 2.5f) * radius),
                        };
                    }
                }
            }

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        static void EnsureDirs()
        {
            foreach (var d in new[] { ProtoRoot, AnimDir, MatDir, PrefabDir, VillagesDir })
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
        }

        static AnimatorController BuildPrototypeAnimator()
        {
            // Configure UAL1_Standard.fbx as Humanoid with looping Idle/Walk/Sprint clips
            var imp = AssetImporter.GetAtPath(UalFbxPath) as ModelImporter;
            if (imp != null)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;

                var defaults = imp.defaultClipAnimations;
                if (defaults != null && defaults.Length > 0)
                {
                    for (int i = 0; i < defaults.Length; i++)
                    {
                        if (defaults[i].name.Contains("Loop"))
                        {
                            defaults[i].loopTime = true;
                            defaults[i].lockRootRotation = true;
                            defaults[i].lockRootHeightY = true;
                            defaults[i].lockRootPositionXZ = true;
                        }
                    }
                    imp.clipAnimations = defaults;
                }
                imp.SaveAndReimport();
            }

            AnimationClip idleClip = null, walkClip = null, sprintClip = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(UalFbxPath))
            {
                if (obj is AnimationClip c && !c.name.StartsWith("__preview__"))
                {
                    if (c.name == "Armature|Idle_Loop") idleClip = c;
                    else if (c.name == "Armature|Walk_Loop") walkClip = c;
                    else if (c.name == "Armature|Sprint_Loop") sprintClip = c;
                }
            }

            string ctrlPath = $"{AnimDir}/Proto_Animator.controller";
            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);

            var sm = ctrl.layers[0].stateMachine;
            var idleState = sm.AddState("Idle");
            idleState.motion = idleClip;
            var walkState = sm.AddState("Walk");
            walkState.motion = walkClip;
            var sprintState = sm.AddState("Sprint");
            sprintState.motion = sprintClip ?? walkClip;
            sm.defaultState = idleState;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
            toWalk.hasExitTime = false;
            toWalk.duration = 0.12f;

            var toIdle = walkState.AddTransition(idleState);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
            toIdle.hasExitTime = false;
            toIdle.duration = 0.15f;

            var walkToSprint = walkState.AddTransition(sprintState);
            walkToSprint.AddCondition(AnimatorConditionMode.Greater, 5.0f, "Speed");
            walkToSprint.hasExitTime = false;
            walkToSprint.duration = 0.12f;

            var sprintToWalk = sprintState.AddTransition(walkState);
            sprintToWalk.AddCondition(AnimatorConditionMode.Less, 5.0f, "Speed");
            sprintToWalk.hasExitTime = false;
            sprintToWalk.duration = 0.12f;

            var sprintToIdle = sprintState.AddTransition(idleState);
            sprintToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
            sprintToIdle.hasExitTime = false;
            sprintToIdle.duration = 0.15f;

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static GameObject BuildProtoCharacterPrefab(string prefabName, bool isPlayer, AnimatorController controller)
        {
            var ualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(UalFbxPath);
            if (ualAsset == null) return null;

            var root = new GameObject(prefabName);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(ualAsset);
            model.name = "ModelRoot";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            var anim = model.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.enabled = true;
            }

            var mat = EnsureMat(isPlayer ? "M_Proto_Player" : "M_Proto_NPC",
                isPlayer ? new Color(0.22f, 0.52f, 0.88f, 1f) : new Color(0.78f, 0.72f, 0.62f, 1f));

            SkinnedMeshRenderer bodySmr = null;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.sharedMaterial = mat;
                if (bodySmr == null) bodySmr = smr;
            }

            var view = root.AddComponent<ModularCharacterView>();
            view.UseAnimator = true;
            view.ModelRoot = model.transform;
            view.BodySkinnedRenderer = bodySmr;
            view.CharacterAnimator = anim;

            if (isPlayer)
            {
                var pc = root.AddComponent<PlayerCharacterController>();
                pc.CharacterView = view;
                pc.CharacterAnimator = anim;
                pc.VisualRoot = model.transform;
                root.tag = "Player";
            }
            else
            {
                var npc = root.AddComponent<VillageNPCController>();
                npc.CharacterView = view;
                npc.CharacterAnimator = anim;
                npc.VisualRoot = model.transform;
            }

            string outPath = $"{PrefabDir}/{prefabName}.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        static Material EnsureMat(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.color = color;
                return existing;
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name, color = color };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void CreateBlock(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
