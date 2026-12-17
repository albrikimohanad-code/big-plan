using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WorldFoundation.Editor
{
    /// <summary>
    /// Builder utility for setting up modular AccuRIG Player and NPC characters in Sandyan Village.
    /// Configures isolated 4K/2K textures and URP materials (CharacterSkinEyeURP + URP Lit outfits),
    /// imports ManBase.fbx as Humanoid with BlendShapes, builds Prefab_PlayerCharacter and
    /// Prefab_VillageNPC with selective outfit material mapping, and places them in Sandyan.unity.
    /// </summary>
    public static class CharacterSetupBuilder
    {
        public const string ScenePath = "Assets/_Project/Foundation/Villages/Sandyan.unity";
        public const string CharacterArtBase = "Assets/_Project/Art/Characters";
        public const string ManBasePath = "Assets/_Project/Art/Characters/ManBase.fbx";
        public const string PrefabFolder = "Assets/_Project/Prefabs/Authoring";
        public const string TextureFolder = "Assets/_Project/Art/Characters/Textures";
        public const string MaterialFolder = "Assets/_Project/Art/Characters/Materials";
        public const string WardrobeFolder = "Assets/_Project/Art/Characters/Wardrobe";
        public const string WardrobePrefabFolder = "Assets/_Project/Art/Characters/Wardrobe/Prefabs";
        public const string WardrobeTextureFolder = "Assets/_Project/Art/Characters/Wardrobe/Textures";
        public const string WardrobeMaskFolder = "Assets/_Project/Art/Characters/Wardrobe/Masks";
        public const string WardrobeMaterialFolder = "Assets/_Project/Art/Characters/Materials/Wardrobe";
        public const string SkinEyeShaderName = "WorldFoundation/CharacterSkinEyeURP";
        public const string WardrobeMaskShaderName = "WorldFoundation/CharacterWardrobeMaskURP";

#pragma warning disable CS0649
        [Serializable]
        class WardrobeManifestRoot
        {
            public int count;
            public WardrobeManifestEntry[] items;
        }

        [Serializable]
        class WardrobeManifestEntry
        {
            public string itemId;
            public string displayName;
            public string slot;
            public string packFbx;
            public string meshObjectName;
            public string textureFile;
            public string maskFile;
            public float[] diffuseColor;
            public bool hidesHair;
            public bool hidesPants;
            public bool hidesUndershirt;
            public bool tucksPants;
            public bool keepsCalvesVisible;
            public bool usesHairTint;
            public bool coversChest;
            public bool coversBelly;
            public bool hidesFeet;
        }
#pragma warning restore CS0649

        [MenuItem("World Foundation/Setup Player and NPC Characters")]
        public static void SetupPlayerAndNPC()
        {
            Debug.Log("[CharacterSetupBuilder] Configuring textures, Humanoid FBX importer, materials, and character prefabs...");

            // 1. Configure 4K/2K texture importers (NormalMaps, Linear RGBA mask, Linear MetallicSmoothness)
            ConfigureCharacterTextures();

            // 2. Ensure ModelImporter Humanoid + BlendShapes configuration
            ConfigureManBaseImporter();

            // 3. Ensure ModularWardrobeCatalog (7 slots) & MPFB2 textures
            EnsureWardrobeCatalog();

            // 4. Build clean prefabs from scratch (purging stale overrides and held props)
            var playerPrefab = BuildPlayerPrefab(null, null, null);
            var npcPrefab = BuildNPCPrefab(null, null, null);

            // 5. Place in Sandyan Scene with Terrain.SampleHeight alignment
            PlaceCharactersInScene(playerPrefab, npcPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[CharacterSetupBuilder] AccuRIG Modular Player and NPC Characters Successfully Built!");
        }

        public static void ConfigureCharacterTextures()
        {
            ConfigureTextureImporter($"{TextureFolder}/BootsAnkle-norm.png", TextureImporterType.NormalMap, false, false, false, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/cargo_pants_norm.png", TextureImporterType.NormalMap, false, false, false, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/male_casualsuit01_normal.png", TextureImporterType.NormalMap, false, false, false, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/shirt-knit-NORM.png", TextureImporterType.NormalMap, false, false, false, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/shoes01_normal.png", TextureImporterType.NormalMap, false, false, false, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/short_messy_objnorm.png", TextureImporterType.NormalMap, false, false, false, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/T-shirt_basic-bump.png", TextureImporterType.NormalMap, false, false, false, TextureImporterCompression.CompressedHQ);

            // Cutout alpha textures
            ConfigureTextureImporter($"{TextureFolder}/eyebrow001.png", TextureImporterType.Default, true, false, true, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/eyelashes01.png", TextureImporterType.Default, true, false, true, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/short_messy_diff.png", TextureImporterType.Default, true, false, true, TextureImporterCompression.CompressedHQ);
            ConfigureTextureImporter($"{TextureFolder}/braid01_diffuse.png", TextureImporterType.Default, true, false, true, TextureImporterCompression.CompressedHQ);
        }

        static void ConfigureTextureImporter(
            string assetPath,
            TextureImporterType type,
            bool isSRGB,
            bool hasLinearAlpha,
            bool alphaIsTransparency,
            TextureImporterCompression compression)
        {
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;

            bool dirty = false;
            if (ti.textureType != type) { ti.textureType = type; dirty = true; }
            if (ti.sRGBTexture != isSRGB) { ti.sRGBTexture = isSRGB; dirty = true; }
            if (hasLinearAlpha && ti.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                dirty = true;
            }
            if (ti.alphaIsTransparency != alphaIsTransparency)
            {
                ti.alphaIsTransparency = alphaIsTransparency;
                dirty = true;
            }
            if (ti.textureCompression != compression)
            {
                ti.textureCompression = compression;
                dirty = true;
            }

            if (dirty) ti.SaveAndReimport();
        }

        public static void ConfigureManBaseImporter()
        {
            var importer = AssetImporter.GetAtPath(ManBasePath) as ModelImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                dirty = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }
            if (!importer.importBlendShapes)
            {
                importer.importBlendShapes = true;
                dirty = true;
            }
            if (importer.importNormals != ModelImporterNormals.Import)
            {
                importer.importNormals = ModelImporterNormals.Import;
                dirty = true;
            }
            if (importer.importBlendShapeNormals != ModelImporterNormals.Calculate)
            {
                importer.importBlendShapeNormals = ModelImporterNormals.Calculate;
                dirty = true;
            }
            if (importer.skinWeights != ModelImporterSkinWeights.Standard)
            {
                importer.skinWeights = ModelImporterSkinWeights.Standard;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
                Debug.Log("[CharacterSetupBuilder] ManBase.fbx reimported as Humanoid with BlendShapes & 4-bone weights.");
            }
        }

        static Material LoadOrCreateMaterial(string matName, Shader shader)
        {
            if (!Directory.Exists(MaterialFolder))
            {
                Directory.CreateDirectory(MaterialFolder);
            }

            string matPath = $"{MaterialFolder}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.enableInstancing = true;
            return mat;
        }

        static Material EnsureSkinEyeMaterial()
        {
            var shader = Shader.Find(SkinEyeShaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = LoadOrCreateMaterial("M_ManBase_Skin", shader);

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/T_ManBase_Skin_Albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/T_ManBase_Skin_Normal.png");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/T_ManBase_Skin_Mask.png");

            if (mat.HasProperty("_BaseMap") && albedo != null) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_BumpMap") && normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
            if (mat.HasProperty("_MaskMap") && mask != null) mat.SetTexture("_MaskMap", mask);
            if (mat.HasProperty("_SkinTint")) mat.SetColor("_SkinTint", Color.white);
            if (mat.HasProperty("_EyeTint")) mat.SetColor("_EyeTint", Color.white);
            if (mat.HasProperty("_EyeTintStrength")) mat.SetFloat("_EyeTintStrength", 0.0f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material EnsureOutfitMaterial(string matName, string albedoFile, string normalFile, string metallicSmoothFile)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = LoadOrCreateMaterial(matName, shader);

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{albedoFile}");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{normalFile}");
            var metalSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{metallicSmoothFile}");

            if (mat.HasProperty("_BaseMap") && albedo != null) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_BumpMap") && normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
            if (mat.HasProperty("_MetallicGlossMap") && metalSmooth != null)
            {
                mat.SetTexture("_MetallicGlossMap", metalSmooth);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1.0f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static GameObject BuildPlayerPrefab(Material skinMat, Material commonMat, Material luxuryMat)
        {
            return BuildCharacterPrefab(
                "Prefab_PlayerCharacter",
                $"{PrefabFolder}/Prefab_PlayerCharacter.prefab",
                isPlayer: true,
                dna: CharacterDNA.DefaultPlayer,
                archetype: CharacterArchetype.Knight,
                skinMat: skinMat,
                commonMat: commonMat,
                luxuryMat: luxuryMat);
        }

        public static GameObject BuildNPCPrefab(Material skinMat, Material commonMat, Material luxuryMat)
        {
            return BuildCharacterPrefab(
                "Prefab_VillageNPC",
                $"{PrefabFolder}/Prefab_VillageNPC.prefab",
                isPlayer: false,
                dna: CharacterDNA.DefaultNPC,
                archetype: CharacterArchetype.Villager,
                skinMat: skinMat,
                commonMat: commonMat,
                luxuryMat: luxuryMat);
        }

        static GameObject BuildCharacterPrefab(
            string goName,
            string prefabPath,
            bool isPlayer,
            CharacterDNA dna,
            CharacterArchetype archetype,
            Material skinMat,
            Material commonMat,
            Material luxuryMat)
        {
            var go = new GameObject(goName);
            try
            {
                if (isPlayer) go.tag = "Player";

                var col = go.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0, 0.88f, 0);
                col.radius = 0.35f;
                col.height = 1.75f;

                var customizer = go.AddComponent<ModularCharacterView>();
                customizer.DNA = dna;
                customizer.Archetype = archetype;
                customizer.WardrobeCatalog = EnsureWardrobeCatalog();
                customizer.RightHandWeapon = WeaponItem.None;
                customizer.LeftHandShield = ShieldItem.None;

                if (isPlayer)
                {
                    var controller = go.AddComponent<PlayerCharacterController>();
                    controller.WalkSpeed = 4.2f;
                    controller.SprintSpeed = 7.5f;
                }
                else
                {
                    var controller = go.AddComponent<VillageNPCController>();
                    controller.NPCName = "Villager_Alden";
                    controller.WalkSpeed = 1.7f;
                }

                var manBaseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ManBasePath);
                var modelRoot = new GameObject("ModelRoot");
                modelRoot.transform.SetParent(go.transform, false);
                modelRoot.transform.localScale = Vector3.one * (ModularCharacterView.BaseHeightScale * dna.GetHeightMultiplier());

                if (manBaseAsset != null)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(manBaseAsset, modelRoot.transform);
                    instance.transform.localPosition = Vector3.zero;
                    instance.transform.localRotation = Quaternion.identity;
                    var anim = instance.GetComponentInChildren<Animator>(true);
                    if (anim != null) anim.enabled = false;
                    AssignModularMaterials(instance, skinMat, commonMat, luxuryMat);
                }

                go.transform.localScale = Vector3.one;
                customizer.ModelRoot = modelRoot.transform;
                customizer.CacheBoneReferences();
                customizer.EnsureSockets();
                customizer.ClearHeldProps();
                customizer.ApplyDNA(customizer.DNA);
                customizer.ResetBonesToRestPose();

                if (File.Exists(prefabPath))
                {
                    string tmpPath = prefabPath.Replace(".prefab", ".tmp.prefab");
                    PrefabUtility.SaveAsPrefabAsset(go, tmpPath);
                    File.Copy(tmpPath, prefabPath, true);
                    AssetDatabase.DeleteAsset(tmpPath);
                    AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceUpdate);
                    return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                }
                else
                {
                    var saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                    AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceUpdate);
                    return saved;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Assigns isolated materials selectively by mesh name so outfits never overwrite skin/eyes.
        /// </summary>
        static ModularWardrobeCatalog EnsureWardrobeCatalog()
        {
            string catalogPath = $"{PrefabFolder}/ModularWardrobeCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<ModularWardrobeCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ModularWardrobeCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }

            catalog.Items = new System.Collections.Generic.List<WardrobeItemDefinition>
            {
                // 1 item per logical category (8 AAA Slots)
                new WardrobeItemDefinition { ItemId = "Hat_Newsboy", DisplayName = "Newsboy Cap", Slot = CharacterWardrobeSlot.Headgear, EmbeddedRendererName = "Hat_Newsboy", HidesHair = false, CoversChest = false, CoversBelly = false, HidesFeet = false, LayerOrder = 70 },
                new WardrobeItemDefinition { ItemId = "Hair_Short", DisplayName = "Short Messy Hair", Slot = CharacterWardrobeSlot.Hair, EmbeddedRendererName = "Hair_Short", UsesHairTint = true, CoversChest = false, CoversBelly = false, HidesFeet = false, LayerOrder = 50 },
                new WardrobeItemDefinition { ItemId = "Face_Glasses", DisplayName = "Optical Glasses", Slot = CharacterWardrobeSlot.EyewearAndMasks, EmbeddedRendererName = "Face_Glasses", CoversChest = false, CoversBelly = false, HidesFeet = false, LayerOrder = 60 },
                new WardrobeItemDefinition { ItemId = "Undershirt_TShirt", DisplayName = "Tucked T-Shirt", Slot = CharacterWardrobeSlot.Top, EmbeddedRendererName = "Undershirt_TShirt", CoversChest = true, CoversBelly = true, HidesFeet = false, LayerOrder = 10 },
                new WardrobeItemDefinition { ItemId = "Overshirt_Sweater", DisplayName = "Knit Sweater", Slot = CharacterWardrobeSlot.Outerwear, EmbeddedRendererName = "Overshirt_Sweater", HidesUndershirt = true, CoversChest = true, CoversBelly = true, HidesFeet = false, LayerOrder = 30 },
                new WardrobeItemDefinition { ItemId = "Pants_Cargo", DisplayName = "Wool Pants", Slot = CharacterWardrobeSlot.Bottom, EmbeddedRendererName = "Pants_Cargo", CoversChest = false, CoversBelly = false, HidesFeet = false, LayerOrder = 20 },
                new WardrobeItemDefinition { ItemId = "Shoes_Boots", DisplayName = "Ankle Boots", Slot = CharacterWardrobeSlot.Footwear, EmbeddedRendererName = "Shoes_Boots", TucksPants = true, CoversChest = false, CoversBelly = false, HidesFeet = true, LayerOrder = 40 },
                new WardrobeItemDefinition { ItemId = "Overshirt_Suit", DisplayName = "Casual Suit (Full)", Slot = CharacterWardrobeSlot.FullOutfit, EmbeddedRendererName = "Overshirt_Suit", HidesPants = true, HidesUndershirt = true, CoversChest = true, CoversBelly = true, HidesFeet = false, LayerOrder = 35 },
            };

            var fullList = new System.Collections.Generic.List<WardrobeItemDefinition>(catalog.Items);
            ImportDdogWardrobe(fullList);
            catalog.Items = fullList;

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        static void ImportDdogWardrobe(System.Collections.Generic.List<WardrobeItemDefinition> items)
        {
            const string ddogFbxPath = "Assets/_Project/Art/Characters/Wardrobe_Ddog/Wardrobe_Ddog.fbx";
            const string ddogPrefabDir = "Assets/_Project/Art/Characters/Wardrobe_Ddog/Prefabs";
            AssetDatabase.ImportAsset(ddogFbxPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(ddogFbxPath) as ModelImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
            if (!importer.isReadable) { importer.isReadable = true; dirty = true; }
            if (!importer.importBlendShapes) { importer.importBlendShapes = true; dirty = true; }
            if (importer.importBlendShapeNormals != ModelImporterNormals.Calculate) { importer.importBlendShapeNormals = ModelImporterNormals.Calculate; dirty = true; }
            if (importer.skinWeights != ModelImporterSkinWeights.Standard) { importer.skinWeights = ModelImporterSkinWeights.Standard; dirty = true; }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (dirty) importer.SaveAndReimport();

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ddogFbxPath);
            if (fbxAsset == null) return;

            if (!Directory.Exists(ddogPrefabDir)) Directory.CreateDirectory(ddogPrefabDir);
            var commonMat = EnsureOutfitMaterial("M_Outfit_Common", "T_Outfit_Common_Albedo.png", "T_Outfit_Common_Normal.png", "T_Outfit_Common_MetallicSmoothness.png");
            var luxuryMat = EnsureOutfitMaterial("M_Outfit_Luxury", "T_Outfit_Luxury_Albedo.png", "T_Outfit_Luxury_Normal.png", "T_Outfit_Luxury_MetallicSmoothness.png");

            var specs = new (string id, string display, CharacterWardrobeSlot slot, bool isLux, bool hidesTop, bool hidesFeet)[]
            {
                ("Ddog_Common_Headgear", "Ddog Common Headgear", CharacterWardrobeSlot.Headgear, false, false, false),
                ("Ddog_Common_Top", "Ddog Common Top", CharacterWardrobeSlot.Top, false, false, false),
                ("Ddog_Common_Outerwear", "Ddog Common Outerwear", CharacterWardrobeSlot.Outerwear, false, false, false),
                ("Ddog_Common_Bottom", "Ddog Common Bottom", CharacterWardrobeSlot.Bottom, false, false, false),
                ("Ddog_Common_Footwear", "Ddog Common Footwear", CharacterWardrobeSlot.Footwear, false, false, true),
                ("Ddog_Luxury_Top", "Ddog Luxury Top", CharacterWardrobeSlot.Top, true, false, false),
                ("Ddog_Luxury_Bottom", "Ddog Luxury Bottom", CharacterWardrobeSlot.Bottom, true, false, false),
            };

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var sp in specs)
                {
                    string prefabPath = $"{ddogPrefabDir}/{sp.id}.prefab";
                    var tempGo = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                    tempGo.name = sp.id;
                    var anim = tempGo.GetComponent<Animator>();
                    if (anim != null) UnityEngine.Object.DestroyImmediate(anim);

                    bool found = false;
                    foreach (var smr in tempGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (smr.gameObject.name.Equals(sp.id, StringComparison.OrdinalIgnoreCase))
                        {
                            smr.sharedMaterial = sp.isLux ? luxuryMat : commonMat;
                            found = true;
                        }
                        else
                        {
                            UnityEngine.Object.DestroyImmediate(smr.gameObject);
                        }
                    }

                    GameObject prefab = null;
                    if (found)
                    {
                        prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath);
                    }
                    UnityEngine.Object.DestroyImmediate(tempGo);

                    if (prefab != null)
                    {
                        items.Add(new WardrobeItemDefinition
                        {
                            ItemId = sp.id,
                            DisplayName = sp.display,
                            Slot = sp.slot,
                            ExternalPrefab = prefab,
                            HidesHair = false,
                            HidesPants = false,
                            HidesUndershirt = sp.hidesTop,
                            TucksPants = sp.slot == CharacterWardrobeSlot.Footwear,
                            HidesFeet = sp.hidesFeet,
                            CoversChest = sp.slot == CharacterWardrobeSlot.Top || sp.slot == CharacterWardrobeSlot.Outerwear,
                            CoversBelly = sp.slot == CharacterWardrobeSlot.Top || sp.slot == CharacterWardrobeSlot.Outerwear,
                            LayerOrder = ModularWardrobeCatalog.GetDefaultLayerOrder(sp.slot),
                        });
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        static void ConfigureWardrobeMasks()
        {
            if (!Directory.Exists(WardrobeMaskFolder)) return;
            AssetDatabase.Refresh();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in Directory.GetFiles(WardrobeMaskFolder, "*_mask.png"))
                {
                    string assetPath = p.Replace("\\", "/");
                    var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (imp == null) continue;
                    bool dirty = false;
                    if (!imp.isReadable) { imp.isReadable = true; dirty = true; }
                    if (imp.sRGBTexture) { imp.sRGBTexture = false; dirty = true; }
                    if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
                    if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                    if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                    if (imp.filterMode != FilterMode.Bilinear) { imp.filterMode = FilterMode.Bilinear; dirty = true; }
                    if (dirty) imp.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        static Texture2D LoadCoverageMask(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{WardrobeMaskFolder}/{itemId}_mask.png");
        }

        static void ConfigureWardrobePackImporters()
        {
            if (!Directory.Exists(WardrobeFolder)) return;
            foreach (var fbxPath in Directory.GetFiles(WardrobeFolder, "Wardrobe_*.fbx"))
            {
                string assetPath = fbxPath.Replace("\\", "/");
                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer == null) continue;
                bool dirty = false;
                if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; dirty = true; }
                if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
                if (!importer.isReadable) { importer.isReadable = true; dirty = true; }
                if (!importer.importBlendShapes) { importer.importBlendShapes = true; dirty = true; }
                if (importer.importBlendShapeNormals != ModelImporterNormals.Calculate) { importer.importBlendShapeNormals = ModelImporterNormals.Calculate; dirty = true; }
                if (importer.skinWeights != ModelImporterSkinWeights.Standard) { importer.skinWeights = ModelImporterSkinWeights.Standard; dirty = true; }
                if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (dirty) importer.SaveAndReimport();
            }
        }

        static void ImportExternalWardrobeItems(System.Collections.Generic.List<WardrobeItemDefinition> items)
        {
            string manifestPath = $"{WardrobeFolder}/wardrobe_pack_manifest.json";
            if (!File.Exists(manifestPath)) return;

            ConfigureWardrobePackImporters();
            if (!Directory.Exists(WardrobePrefabFolder)) Directory.CreateDirectory(WardrobePrefabFolder);
            if (!Directory.Exists(WardrobeMaterialFolder)) Directory.CreateDirectory(WardrobeMaterialFolder);

            var root = JsonUtility.FromJson<WardrobeManifestRoot>(File.ReadAllText(manifestPath));
            if (root == null || root.items == null || root.items.Length == 0) return;

            // Purge stale prefabs from previous categorizations/duplicates
            var validIds = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in root.items)
            {
                if (e != null && !string.IsNullOrEmpty(e.itemId)) validIds.Add(e.itemId);
            }
            foreach (var pf in Directory.GetFiles(WardrobePrefabFolder, "*.prefab"))
            {
                string id = Path.GetFileNameWithoutExtension(pf);
                if (!validIds.Contains(id))
                {
                    AssetDatabase.DeleteAsset(pf.Replace("\\", "/"));
                }
            }

            AssetDatabase.StartAssetEditing();
            try
            {
                var wardrobeShader = Shader.Find(WardrobeMaskShaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var byPack = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<WardrobeManifestEntry>>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in root.items)
            {
                if (e == null || string.IsNullOrEmpty(e.itemId) || string.IsNullOrEmpty(e.packFbx)) continue;
                if (!byPack.TryGetValue(e.packFbx, out var list))
                {
                    list = new System.Collections.Generic.List<WardrobeManifestEntry>();
                    byPack[e.packFbx] = list;
                }
                list.Add(e);
            }

            foreach (var kv in byPack)
            {
                string fbxPath = $"{WardrobeFolder}/{kv.Key}";
                var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxAsset == null) continue;

                foreach (var entry in kv.Value)
                {
                    if (!Enum.TryParse<CharacterWardrobeSlot>(entry.slot, true, out var slot)) continue;

                    string matPath = $"{WardrobeMaterialFolder}/M_MPFB_{entry.itemId}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(wardrobeShader) { name = $"M_MPFB_{entry.itemId}", enableInstancing = true };
                        Color baseCol = (entry.diffuseColor != null && entry.diffuseColor.Length >= 3)
                            ? new Color(entry.diffuseColor[0], entry.diffuseColor[1], entry.diffuseColor[2], 1f)
                            : Color.white;
                        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
                        if (!string.IsNullOrEmpty(entry.textureFile))
                        {
                            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{WardrobeTextureFolder}/{entry.textureFile}");
                            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                        }
                        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", slot == CharacterWardrobeSlot.Hair ? 0.3f : 0.22f);
                        if (slot == CharacterWardrobeSlot.Hair)
                        {
                            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                            mat.EnableKeyword("_ALPHATEST_ON");
                            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
                            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                        }
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    else if (wardrobeShader != null && mat.shader != wardrobeShader)
                    {
                        mat.shader = wardrobeShader;
                        if (slot == CharacterWardrobeSlot.Hair)
                        {
                            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
                            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                        }
                        EditorUtility.SetDirty(mat);
                    }

                    string prefabPath = $"{WardrobePrefabFolder}/{entry.itemId}.prefab";
                    var existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (existingPrefab == null)
                    {
                        var tempGo = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                        tempGo.name = entry.itemId;
                        var anim = tempGo.GetComponent<Animator>();
                        if (anim != null) UnityEngine.Object.DestroyImmediate(anim);

                        bool foundTarget = false;
                        foreach (var smr in tempGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        {
                            if (smr.gameObject.name.Equals(entry.meshObjectName, StringComparison.OrdinalIgnoreCase))
                            {
                                smr.sharedMaterial = mat;
                                foundTarget = true;
                            }
                            else
                            {
                                UnityEngine.Object.DestroyImmediate(smr.gameObject);
                            }
                        }

                        if (foundTarget)
                        {
                            existingPrefab = PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath);
                        }
                        UnityEngine.Object.DestroyImmediate(tempGo);
                    }

                    if (existingPrefab != null)
                    {
                        items.Add(new WardrobeItemDefinition
                        {
                            ItemId = entry.itemId,
                            DisplayName = entry.displayName,
                            Slot = slot,
                            ExternalPrefab = existingPrefab,
                            HidesHair = entry.hidesHair,
                            HidesPants = entry.hidesPants,
                            HidesUndershirt = entry.hidesUndershirt,
                            TucksPants = entry.tucksPants,
                            KeepsCalvesVisible = entry.keepsCalvesVisible,
                            UsesHairTint = entry.usesHairTint,
                            CoversChest = entry.coversChest,
                            CoversBelly = entry.coversBelly,
                            HidesFeet = entry.hidesFeet,
                            LayerOrder = ModularWardrobeCatalog.GetDefaultLayerOrder(slot),
                            CoverageMask = !string.IsNullOrEmpty(entry.maskFile) ? LoadCoverageMask(entry.itemId) : null,
                        });
                    }
                }
            }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            Debug.Log($"[CharacterSetupBuilder] Registered {items.Count} total wardrobe items into ModularWardrobeCatalog.");
        }

        static Material BuildMPFBMaterial(string matName, string albedoFile, string normalFile, float smoothness, bool alphaClip, Color baseColor, string customShaderName = null)
        {
            var shader = (!string.IsNullOrEmpty(customShaderName) ? Shader.Find(customShaderName) : null)
                         ?? Shader.Find(WardrobeMaskShaderName)
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Standard");
            var mat = LoadOrCreateMaterial(matName, shader);

            var albedo = !string.IsNullOrEmpty(albedoFile) ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{albedoFile}") : null;
            var normal = !string.IsNullOrEmpty(normalFile) ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{normalFile}") : null;

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (normal != null) mat.EnableKeyword("_NORMALMAP");
                else mat.DisableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
            if (alphaClip)
            {
                mat.EnableKeyword("_ALPHATEST_ON");
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            }
            else
            {
                mat.DisableKeyword("_ALPHATEST_ON");
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AssignModularMaterials(GameObject instance, Material skinMat, Material commonMat, Material luxuryMat)
        {
            var matMap = new System.Collections.Generic.Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
            {
                ["Body_Human"] = BuildMPFBMaterial("M_MPFB_Body", "young_lightskinned_male_diffuse.png", null, 0.25f, false, Color.white, "WorldFoundation/CharacterBodyMaskURP"),
                ["Part_Eyes"] = BuildMPFBMaterial("M_MPFB_Eyes", "brown_eye.png", null, 0.85f, false, Color.white),
                ["Part_Eyebrows"] = BuildMPFBMaterial("M_MPFB_Eyebrows", "eyebrow001.png", null, 0.1f, true, Color.white),
                ["Part_Eyelashes"] = BuildMPFBMaterial("M_MPFB_Eyelashes", "eyelashes01.png", null, 0.1f, true, Color.white),

                ["Hat_Newsboy"] = BuildMPFBMaterial("M_MPFB_Hat_Newsboy", null, null, 0.2f, false, new Color(0.24f, 0.21f, 0.18f, 1f)),
                ["Hat_Hood"] = BuildMPFBMaterial("M_MPFB_Hat_Hood", "hero-heroine_hood_1.png", null, 0.2f, false, Color.white),
                ["Hat_Fedora"] = BuildMPFBMaterial("M_MPFB_Hat_Fedora", "fedora_diffuse.png", "fedora_normal.png", 0.2f, false, Color.white),
                ["Hat_Cloche"] = BuildMPFBMaterial("M_MPFB_Hat_Cloche", "cloche_hat_green.png", null, 0.2f, false, Color.white),

                ["Hair_Short"] = BuildMPFBMaterial("M_MPFB_Hair_Short", "short_messy_diff.png", "short_messy_objnorm.png", 0.3f, true, Color.white),
                ["Hair_Braid"] = BuildMPFBMaterial("M_MPFB_Hair_Braid", "braid01_diffuse.png", null, 0.3f, true, Color.white),
                ["Hair_Ponytail"] = BuildMPFBMaterial("M_MPFB_Hair_Ponytail", "ponytail01_diffuse.png", null, 0.3f, true, Color.white),
                ["Hair_Afro"] = BuildMPFBMaterial("M_MPFB_Hair_Afro", "afro_diffuse.png", null, 0.25f, true, Color.white),
                ["Hair_Bob"] = BuildMPFBMaterial("M_MPFB_Hair_Bob", "StrawberryBlondHair.png", "BakedHairNORMAL.png", 0.3f, true, Color.white),

                ["Face_Glasses"] = BuildMPFBMaterial("M_MPFB_Face_Glasses", "m_opticals01.png", null, 0.75f, false, Color.white),
                ["Face_Mask"] = BuildMPFBMaterial("M_MPFB_Face_Mask", "hero_mask_1.png", null, 0.25f, false, Color.white),
                ["Face_RoundGlasses"] = BuildMPFBMaterial("M_MPFB_Face_RoundGlasses", "Glasses-leopard.png", null, 0.7f, false, Color.white),
                ["Face_MouthMask"] = BuildMPFBMaterial("M_MPFB_Face_MouthMask", "munskydd.png", "munskydd-normal.png", 0.2f, false, Color.white),

                ["Undershirt_TShirt"] = BuildMPFBMaterial("M_MPFB_Undershirt_TShirt", "T-shirt_basic.png", "T-shirt_basic-bump.png", 0.2f, false, Color.white),
                ["Undershirt_Polo"] = BuildMPFBMaterial("M_MPFB_Undershirt_Polo", "Polo_Base_Color.png", null, 0.2f, false, Color.white),
                ["Undershirt_TankTop"] = BuildMPFBMaterial("M_MPFB_Undershirt_TankTop", "Giraffe.png", null, 0.2f, false, Color.white),
                ["Undershirt_Camisole"] = BuildMPFBMaterial("M_MPFB_Undershirt_Camisole", "CamisoleTop.png", null, 0.2f, false, Color.white),

                ["Overshirt_Sweater"] = BuildMPFBMaterial("M_MPFB_Overshirt_Sweater", "shirt-knit.png", "shirt-knit-NORM.png", 0.15f, false, Color.white),
                ["Overshirt_Suit"] = BuildMPFBMaterial("M_MPFB_Overshirt_Suit", "male_casualsuit01_diffuse.png", "male_casualsuit01_normal.png", 0.25f, false, Color.white),
                ["Overshirt_Worksuit"] = BuildMPFBMaterial("M_MPFB_Overshirt_Worksuit", "male_worksuit01_diffuse.png", "male_worksuit01_normal.png", 0.25f, false, Color.white),
                ["Overshirt_FemaleSuit"] = BuildMPFBMaterial("M_MPFB_Overshirt_FemaleSuit", "female_casualsuit01_diffuse.png", "female_casualsuit01_normal.png", 0.25f, false, Color.white),
                ["Overshirt_DinnerSuit"] = BuildMPFBMaterial("M_MPFB_Overshirt_DinnerSuit", "SuitDinnerJacket.png", "SuitDinnerJacket-norm.png", 0.3f, false, Color.white),

                ["Pants_Harem"] = BuildMPFBMaterial("M_MPFB_Pants_Harem", "HaremPants.png", null, 0.2f, false, Color.white),
                ["Pants_Cargo"] = BuildMPFBMaterial("M_MPFB_Pants_Cargo", "Pants_wool.png", null, 0.2f, false, Color.white),
                ["Pants_Shorts"] = BuildMPFBMaterial("M_MPFB_Pants_Shorts", "jean_shorts_diff.png", "jean_shorts_norm.png", 0.2f, false, Color.white),

                ["Shoes_Boots"] = BuildMPFBMaterial("M_MPFB_Shoes_Boots", "BootsAnkleM.png", "BootsAnkle-norm.png", 0.35f, false, Color.white),
                ["Shoes_Casual"] = BuildMPFBMaterial("M_MPFB_Shoes_Casual", "shoes01_diffuse.png", "shoes01_normal.png", 0.35f, false, Color.white),
                ["Shoes_HeroBoots"] = BuildMPFBMaterial("M_MPFB_Shoes_HeroBoots", "hero_boots_1.png", null, 0.35f, false, Color.white),
                ["Shoes_Cloth"] = BuildMPFBMaterial("M_MPFB_Shoes_Cloth", "MJ-shoes3.png", "MJ-shoes3-NORM.png", 0.25f, false, Color.white),
            };

            var lipsMat = BuildMPFBMaterial("M_MPFB_Lips", "young_lightskinned_male_diffuse.png", null, 0.28f, false, new Color(0.84f, 0.62f, 0.58f, 1f), "WorldFoundation/CharacterBodyMaskURP");

            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (matMap.TryGetValue(r.gameObject.name, out var m) && m != null)
                {
                    var mats = r.sharedMaterials;
                    if (mats != null && mats.Length > 1)
                    {
                        for (int i = 0; i < mats.Length; i++)
                        {
                            string slotName = mats[i] != null ? mats[i].name : string.Empty;
                            bool isLips = r.gameObject.name.Equals("Body_Human", StringComparison.OrdinalIgnoreCase) &&
                                          slotName.IndexOf("lip", StringComparison.OrdinalIgnoreCase) >= 0;
                            mats[i] = isLips ? lipsMat : m;
                        }
                        r.sharedMaterials = mats;
                    }
                    else
                    {
                        r.sharedMaterial = m;
                    }
                }
            }
        }

        public static void PlaceCharactersInScene(GameObject playerPrefab, GameObject npcPrefab)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) return;

            var terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();

            var existingPlayer = GameObject.Find("Player_Knight") ?? GameObject.Find("Player_Character");
            if (existingPlayer != null) UnityEngine.Object.DestroyImmediate(existingPlayer);

            if (playerPrefab != null)
            {
                var newPlayer = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                newPlayer.name = "Player_Knight";
                Vector3 playerPos = new Vector3(3.0f, 0f, 2.0f);
                if (terrain != null) playerPos.y = terrain.SampleHeight(playerPos);
                newPlayer.transform.position = playerPos;
                newPlayer.transform.rotation = Quaternion.Euler(0, 215f, 0);
                var pView = newPlayer.GetComponent<ModularCharacterView>();
                if (pView != null)
                {
                    var pDna = pView.DNA;
                    pDna.HatIndex = 2;        // Ddog_Common_Headgear
                    pDna.HairIndex = 1;
                    pDna.UndershirtIndex = 2; // Ddog_Common_Top
                    pDna.OvershirtIndex = 2;  // Ddog_Common_Outerwear
                    pDna.PantsIndex = 2;      // Ddog_Common_Bottom
                    pDna.ShoesIndex = 2;      // Ddog_Common_Footwear
                    pView.ApplyDNA(pDna);
                    EditorUtility.SetDirty(pView);
                }
            }

            var existingNPC = GameObject.Find("NPC_Villager_Alden");
            if (existingNPC != null) UnityEngine.Object.DestroyImmediate(existingNPC);

            if (npcPrefab != null)
            {
                var newNPC = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab);
                newNPC.name = "NPC_Villager_Alden";
                Vector3 npcPos = new Vector3(-8.0f, 0f, 4.0f);
                if (terrain != null) npcPos.y = terrain.SampleHeight(npcPos);
                newNPC.transform.position = npcPos;
                newNPC.transform.rotation = Quaternion.Euler(0, 85f, 0);

                // Spawn 6 diverse Mobile-AAA villagers showcasing 283-item wardrobe & Gender/Muscle/Weight variety
                var catalog = AssetDatabase.LoadAssetAtPath<ModularWardrobeCatalog>($"{PrefabFolder}/ModularWardrobeCatalog.asset");
                int hatC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Headgear) : 1;
                int hairC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Hair) : 1;
                int faceC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.EyewearAndMasks) : 1;
                int underC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Top) : 1;
                int overC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Outerwear) : 1;
                int pantsC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Bottom) : 1;
                int shoesC = catalog != null ? catalog.GetSlotCount(CharacterWardrobeSlot.Footwear) : 1;

                string[] extraNames = { "NPC_Villager_Tariq", "NPC_Villager_Layla", "NPC_Villager_Omar", "NPC_Villager_Nadia", "NPC_Villager_Kareem", "NPC_Villager_Zainab" };
                Vector3[] extraOffsets = { new Vector3(-4f, 0f, 7f), new Vector3(-1f, 0f, 8f), new Vector3(5f, 0f, 7f), new Vector3(8f, 0f, 3f), new Vector3(-6f, 0f, -2f), new Vector3(1f, 0f, -4f) };
                for (int i = 0; i < extraNames.Length; i++)
                {
                    var oldExtra = GameObject.Find(extraNames[i]);
                    if (oldExtra != null) UnityEngine.Object.DestroyImmediate(oldExtra);
                    var extraGo = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab);
                    extraGo.name = extraNames[i];
                    Vector3 pos = extraOffsets[i];
                    if (terrain != null) pos.y = terrain.SampleHeight(pos);
                    extraGo.transform.position = pos;
                    extraGo.transform.rotation = Quaternion.Euler(0, (i * 55f + 30f) % 360f, 0);
                    var view = extraGo.GetComponent<ModularCharacterView>();
                    if (view != null)
                    {
                        var randDna = CharacterDNA.GenerateRandom(7001 + i * 137, hatC, hairC, faceC, underC, overC, pantsC, shoesC);
                        view.ApplyDNA(randDna);
                        EditorUtility.SetDirty(view);
                    }
                    var ctrl = extraGo.GetComponent<VillageNPCController>();
                    if (ctrl != null) ctrl.NPCName = extraNames[i].Replace("NPC_", "");
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
