using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorldFoundation
{
    public enum CharacterArchetype
    {
        Knight,
        Rogue,
        Barbarian,
        Mage,
        Villager,
        Custom
    }

    public enum WeaponItem
    {
        None,
        Sword1H,
        Axe1H,
        Dagger,
        Wand,
        Staff,
        Crossbow
    }

    public enum ShieldItem
    {
        None,
        ShieldBadge,
        ShieldRound,
        ShieldSquare,
        Mug
    }

    /// <summary>
    /// Parametric, zero-GC modular character view supporting AccuRIG humanoid skeletons,
    /// anatomical BlendShapes (Shape Keys) transferred to modular outfits, uniform-only
    /// non-shearing skeletal proportions, and pixel-exact URP skin/eye/outfit tinting.
    /// Operates in pure rigid native T-Pose ("حطبة بلا أنيميشن") with unarmed sockets.
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public class ModularCharacterView : MonoBehaviour
    {
        [Header("Character DNA (Parametric Morphology)")]
        public CharacterDNA DNA = CharacterDNA.DefaultPlayer;

        [Header("Legacy Archetype (Backwards Compatibility)")]
        public CharacterArchetype Archetype = CharacterArchetype.Knight;

        [Header("Sockets & Attachments (Unarmed T-Pose)")]
        public Transform RightHandSocket;
        public Transform LeftHandSocket;
        public Transform BackSocket;

        public WeaponItem RightHandWeapon = WeaponItem.None;
        public ShieldItem LeftHandShield = ShieldItem.None;

        [Header("Visual Tints (Independent Channels)")]
        public Color SkinTint = Color.white;
        public Color EyeColor = Color.white;
        [Range(0f, 1f)]
        public float EyeTintStrength = 0f;
        public Color HairTint = Color.white;
        public Color ClothingTint = Color.white;

        [Header("Dynamic Wardrobe Catalog (7 Slots)")]
        public ModularWardrobeCatalog WardrobeCatalog;

        [Header("Hierarchy & Modular Renderer Cache")]
        public Transform ModelRoot;
        public SkinnedMeshRenderer BodySkinnedRenderer;
        public Renderer EyesRenderer;
        public Renderer EyebrowsRenderer;
        public Renderer EyelashesRenderer;
        public Renderer[] WardrobeRenderers;
        public Renderer[] CommonOutfitRenderers;
        public Renderer[] LuxuryOutfitRenderers;
        public Animator CharacterAnimator;
        public bool UseAnimator = false;

        [Header("AccuRIG Bone Cache")]
        public Transform BonePelvis;
        public Transform BoneWaist;
        public Transform BoneSpine01;   // Belly / Lower Torso
        public Transform BoneSpine02;   // Chest / Upper Torso
        public Transform BoneNeck;
        public Transform BoneHead;
        public Transform BoneJaw;
        public Transform BoneLClavicle;
        public Transform BoneRClavicle;
        public Transform BoneLUpperarm;
        public Transform BoneRUpperarm;
        public Transform BoneLForearm;
        public Transform BoneRForearm;
        public Transform BoneLHand;
        public Transform BoneRHand;
        public Transform BoneLThigh;
        public Transform BoneRThigh;
        public Transform BoneLCalf;
        public Transform BoneRCalf;
        public Transform BoneLFoot;
        public Transform BoneRFoot;
        public Transform BoneLBreast;
        public Transform BoneRBreast;

        // Initial Native T-Pose Bind Rotations
        Quaternion initRotLThigh = Quaternion.identity;
        Quaternion initRotRThigh = Quaternion.identity;
        Quaternion initRotLCalf = Quaternion.identity;
        Quaternion initRotRCalf = Quaternion.identity;
        Quaternion initRotLUpperarm = Quaternion.identity;
        Quaternion initRotRUpperarm = Quaternion.identity;
        Quaternion initRotLForearm = Quaternion.identity;
        Quaternion initRotRForearm = Quaternion.identity;
        Quaternion initRotLHand = Quaternion.identity;
        Quaternion initRotRHand = Quaternion.identity;
        Quaternion initRotLClavicle = Quaternion.identity;
        Quaternion initRotRClavicle = Quaternion.identity;
        Quaternion initRotSpine01 = Quaternion.identity;
        Quaternion initRotSpine02 = Quaternion.identity;
        Quaternion initRotNeck = Quaternion.identity;
        Quaternion initRotHead = Quaternion.identity;
        Quaternion initRotPelvis = Quaternion.identity;
        bool hasInitRotations = false;
        bool hasAttemptedBoneCache = false;

        // Cached BlendShape Indices (1:1 contract with MPFB2 Blender Shape Keys; zero string lookups in ApplyDNA)
        enum BlendShapeSlot
        {
            BellyPlus = 0, BellyMinus,
            WaistPlus, WaistMinus,
            ChestPlus, ChestMinus,
            BreastsPlus,
            BreastLiftPlus, BreastLiftMinus,
            BreastSpacingPlus, BreastSpacingMinus,
            PelvisPlus, PelvisMinus,
            ButtocksPlus, ButtocksMinus,
            GenderFemale,
            MusclePlus, MuscleMinus,
            WeightPlus, WeightMinus,
            ShoulderWidthPlus, ShoulderWidthMinus,
            NeckThickPlus, NeckThickMinus,
            NeckLengthPlus, NeckLengthMinus,
            ArmMusclePlus, ArmMuscleMinus,
            ArmLengthPlus, ArmLengthMinus,
            LegMusclePlus, LegMuscleMinus,
            LegLengthPlus, LegLengthMinus,
            HandSizePlus, HandSizeMinus,
            FootSizePlus, FootSizeMinus,
            HeadSizePlus, HeadSizeMinus,
            JawPlus, JawMinus,
            ChinLengthPlus, ChinLengthMinus,
            CheekbonesPlus, CheekbonesMinus,
            NoseWidthPlus, NoseWidthMinus,
            NoseLengthPlus, NoseLengthMinus,
            EyeSizePlus, EyeSizeMinus,
            EyeTiltPlus, EyeTiltMinus,
            BrowHeightPlus, BrowHeightMinus,
            MouthWidthPlus, MouthWidthMinus,
            EarSizePlus, EarSizeMinus,
            HideFeet,
            HideTorso,
            HideLegs,
            HideCalves,
            HatTuck,
            TuckAnkle,
            Count
        }

        static readonly string[] BlendShapeNames = new string[]
        {
            "SK_Belly_Plus", "SK_Belly_Minus",
            "SK_Waist_Plus", "SK_Waist_Minus",
            "SK_Chest_Plus", "SK_Chest_Minus",
            "SK_Breasts_Plus",
            "SK_BreastLift_Plus", "SK_BreastLift_Minus",
            "SK_BreastSpacing_Plus", "SK_BreastSpacing_Minus",
            "SK_Pelvis_Plus", "SK_Pelvis_Minus",
            "SK_Buttocks_Plus", "SK_Buttocks_Minus",
            "SK_Gender_Female",
            "SK_Muscle_Plus", "SK_Muscle_Minus",
            "SK_Weight_Plus", "SK_Weight_Minus",
            "SK_ShoulderWidth_Plus", "SK_ShoulderWidth_Minus",
            "SK_NeckThick_Plus", "SK_NeckThick_Minus",
            "SK_NeckLength_Plus", "SK_NeckLength_Minus",
            "SK_ArmMuscle_Plus", "SK_ArmMuscle_Minus",
            "SK_ArmLength_Plus", "SK_ArmLength_Minus",
            "SK_LegMuscle_Plus", "SK_LegMuscle_Minus",
            "SK_LegLength_Plus", "SK_LegLength_Minus",
            "SK_HandSize_Plus", "SK_HandSize_Minus",
            "SK_FootSize_Plus", "SK_FootSize_Minus",
            "SK_HeadSize_Plus", "SK_HeadSize_Minus",
            "SK_JawWidth_Plus", "SK_JawWidth_Minus",
            "SK_ChinLength_Plus", "SK_ChinLength_Minus",
            "SK_Cheekbones_Plus", "SK_Cheekbones_Minus",
            "SK_NoseWidth_Plus", "SK_NoseWidth_Minus",
            "SK_NoseLength_Plus", "SK_NoseLength_Minus",
            "SK_EyeSize_Plus", "SK_EyeSize_Minus",
            "SK_EyeTilt_Plus", "SK_EyeTilt_Minus",
            "SK_BrowHeight_Plus", "SK_BrowHeight_Minus",
            "SK_MouthWidth_Plus", "SK_MouthWidth_Minus",
            "SK_EarSize_Plus", "SK_EarSize_Minus",
            "SK_Hide_Feet",
            "SK_Hide_Torso",
            "SK_Hide_Legs",
            "SK_Hide_Calves",
            "SK_Hat_Tuck",
            "SK_Tuck_Ankle"
        };

        struct SkinnedTargetCache
        {
            public SkinnedMeshRenderer Renderer;
            public bool IsBody;
            public int[] Indices;
        }

        SkinnedTargetCache[] skinnedTargets;
        readonly float[] cachedWeights = new float[(int)BlendShapeSlot.Count];
        readonly Dictionary<string, Renderer> wardrobeByName = new Dictionary<string, Renderer>(StringComparer.OrdinalIgnoreCase);

        MaterialPropertyBlock skinPropertyBlock;
        MaterialPropertyBlock clothPropertyBlock;
        Vector4 currentBodyHideMask;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SkinTintId = Shader.PropertyToID("_SkinTint");
        static readonly int EyeTintId = Shader.PropertyToID("_EyeTint");
        static readonly int EyeTintStrengthId = Shader.PropertyToID("_EyeTintStrength");
        static readonly int HideMaskId = Shader.PropertyToID("_HideMask");
        static readonly int UpperMaskTexId = Shader.PropertyToID("_UpperMaskTex");
        static readonly int UseUpperMaskId = Shader.PropertyToID("_UseUpperMask");
        static readonly int HatRimTexId = Shader.PropertyToID("_HatRimTex");
        static readonly int UseHatRimMaskId = Shader.PropertyToID("_UseHatRimMask");

        [Header("Dynamic Layer Ordering (Per-Slot Override: -1 = Catalog Default)")]
        public int[] SlotLayerOrders = new int[] { 70, 50, 60, 10, 30, 20, 40, 35 };

        // Cached 64x64 R8 upper-layer coverage masks (0=Body, 1..8=Slots)
        readonly Texture2D[] layerMaskTextures = new Texture2D[9];
        readonly byte[] maskMergeBuffer = new byte[64 * 64];
        readonly WardrobeItemDefinition[] activeSlotItems = new WardrobeItemDefinition[8];
        readonly Renderer[] activeSlotRenderers = new Renderer[8];

        // Base calibrated scale of MPFB2 ManBase.fbx (raw 1.694m -> 1.0x real meters)
        public const float BaseHeightScale = 1.00f;

        // Hair color palette (Index 0 = Native texture untouched)
        public static readonly Color[] HairPalette = new Color[]
        {
            Color.white,                             // 0: Native
            new Color(0.18f, 0.14f, 0.11f, 1f),      // 1: Dark Espresso
            new Color(0.45f, 0.28f, 0.16f, 1f),      // 2: Warm Chestnut
            new Color(0.86f, 0.72f, 0.42f, 1f),      // 3: Golden Blonde
            new Color(0.68f, 0.26f, 0.16f, 1f),      // 4: Copper Auburn
            new Color(0.75f, 0.76f, 0.79f, 1f),      // 5: Silver Ash
            new Color(0.12f, 0.12f, 0.14f, 1f),      // 6: Jet Black
            new Color(0.55f, 0.44f, 0.30f, 1f)       // 7: Sandy Brown
        };

        // Skin tone multiplier palette (Index 0 = Native 4K texture untouched)
        public static readonly Color[] SkinPalette = new Color[]
        {
            Color.white,                             // 0: Native 4K Skin
            new Color(1.04f, 0.96f, 0.92f, 1f),      // 1: Fair Ivory
            new Color(1.00f, 0.92f, 0.84f, 1f),      // 2: Warm Sand
            new Color(0.92f, 0.82f, 0.68f, 1f),      // 3: Mediterranean Olive
            new Color(0.84f, 0.68f, 0.54f, 1f),      // 4: Sun-Browned
            new Color(0.72f, 0.54f, 0.40f, 1f),      // 5: Deep Bronze
            new Color(0.56f, 0.40f, 0.30f, 1f),      // 6: Rich Umber
            new Color(1.05f, 0.93f, 0.90f, 1f)       // 7: Rosy Fair
        };

        // Eye iris color palette (Index 0 = Native 4K Iris with EyeTintStrength = 0)
        public static readonly Color[] EyePalette = new Color[]
        {
            Color.white,                             // 0: Native 4K Iris
            new Color(0.24f, 0.55f, 0.95f, 1f),      // 1: Sapphire Blue
            new Color(0.22f, 0.72f, 0.42f, 1f),      // 2: Emerald Green
            new Color(0.85f, 0.56f, 0.18f, 1f),      // 3: Warm Amber
            new Color(0.60f, 0.66f, 0.28f, 1f),      // 4: Hazel Gold
            new Color(0.62f, 0.70f, 0.78f, 1f),      // 5: Steel Grey
            new Color(0.32f, 0.22f, 0.16f, 1f),      // 6: Deep Espresso
            new Color(0.58f, 0.36f, 0.85f, 1f)       // 7: Violet Mystic
        };

        // Clothing tint palette (Index 0 = Native 4K Embroidery/Cloth untouched)
        public static readonly Color[] ClothingPalette = new Color[]
        {
            Color.white,                             // 0: Native 4K Outfit
            new Color(0.65f, 0.78f, 1.00f, 1f),      // 1: Medieval Blue Tint
            new Color(0.72f, 0.88f, 0.68f, 1f),      // 2: Forest Olive Tint
            new Color(0.95f, 0.78f, 0.62f, 1f),      // 3: Rustic Leather Tint
            new Color(1.00f, 0.62f, 0.60f, 1f),      // 4: Crimson Brick Tint
            new Color(0.65f, 0.67f, 0.72f, 1f),      // 5: Slate Charcoal Tint
            new Color(1.00f, 0.92f, 0.75f, 1f),      // 6: Desert Linen Tint
            new Color(0.84f, 0.64f, 0.98f, 1f)       // 7: Royal Purple Tint
        };

        void Awake()
        {
            EnsurePropertyBlocks();
            CharacterAnimator = GetComponentInChildren<Animator>();
            if (CharacterAnimator != null)
            {
                CharacterAnimator.enabled = UseAnimator && CharacterAnimator.runtimeAnimatorController != null;
            }
            CacheBoneReferences();
            EnsureSockets();
            ClearHeldProps();
            ApplyDNA(DNA);
            if (!UseAnimator) ResetBonesToRestPose();
        }

        void OnEnable()
        {
            EnsurePropertyBlocks();
            CacheBoneReferences();
            ClearHeldProps();
            ApplyDNA(DNA);
            ResetBonesToRestPose();
        }

        void OnValidate()
        {
            EnsurePropertyBlocks();
            CacheBoneReferences();
            if (gameObject.scene.IsValid())
            {
                ClearHeldProps();
            }
            ApplyDNA(DNA, false);
            ResetBonesToRestPose();
        }

        void EnsurePropertyBlocks()
        {
            if (skinPropertyBlock == null) skinPropertyBlock = new MaterialPropertyBlock();
            if (clothPropertyBlock == null) clothPropertyBlock = new MaterialPropertyBlock();
        }

        /// <summary>
        /// Caches bone transforms, separates body/outfit renderers, binds modular outfit
        /// SkinnedMeshRenderers to the single master rig if needed, and pre-caches BlendShape indices.
        /// </summary>
        public void CacheBoneReferences()
        {
            hasAttemptedBoneCache = true;
            if (ModelRoot == null)
            {
                var found = transform.Find("ModelRoot") ?? transform.Find("Visual");
                ModelRoot = found;
            }
            if (ModelRoot == null) return;

            var bones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            CollectTransformsRecursive(ModelRoot, bones);

            Transform FindBone(string name) => bones.TryGetValue(name, out var t) ? t : null;

            BonePelvis = FindBone("pelvis") ?? FindBone("CC_Base_Pelvis");
            BoneWaist = FindBone("spine_01") ?? FindBone("CC_Base_Waist");
            BoneSpine01 = FindBone("spine_02") ?? FindBone("CC_Base_Spine01");
            BoneSpine02 = FindBone("spine_03") ?? FindBone("CC_Base_Spine02");
            BoneNeck = FindBone("neck_01") ?? FindBone("CC_Base_NeckTwist01") ?? FindBone("CC_Base_NeckTwist02");
            BoneHead = FindBone("head") ?? FindBone("CC_Base_Head");
            BoneJaw = FindBone("jaw") ?? FindBone("CC_Base_JawRoot");

            BoneLClavicle = FindBone("clavicle_l") ?? FindBone("CC_Base_L_Clavicle");
            BoneRClavicle = FindBone("clavicle_r") ?? FindBone("CC_Base_R_Clavicle");
            BoneLUpperarm = FindBone("upperarm_l") ?? FindBone("CC_Base_L_Upperarm");
            BoneRUpperarm = FindBone("upperarm_r") ?? FindBone("CC_Base_R_Upperarm");
            BoneLForearm = FindBone("lowerarm_l") ?? FindBone("CC_Base_L_Forearm");
            BoneRForearm = FindBone("lowerarm_r") ?? FindBone("CC_Base_R_Forearm");
            BoneLHand = FindBone("hand_l") ?? FindBone("CC_Base_L_Hand");
            BoneRHand = FindBone("hand_r") ?? FindBone("CC_Base_R_Hand");

            BoneLThigh = FindBone("thigh_l") ?? FindBone("CC_Base_L_Thigh");
            BoneRThigh = FindBone("thigh_r") ?? FindBone("CC_Base_R_Thigh");
            BoneLCalf = FindBone("calf_l") ?? FindBone("CC_Base_L_Calf");
            BoneRCalf = FindBone("calf_r") ?? FindBone("CC_Base_R_Calf");
            BoneLFoot = FindBone("foot_l") ?? FindBone("CC_Base_L_Foot");
            BoneRFoot = FindBone("foot_r") ?? FindBone("CC_Base_R_Foot");

            BoneLBreast = FindBone("breast_l") ?? FindBone("CC_Base_L_Breast");
            BoneRBreast = FindBone("breast_r") ?? FindBone("CC_Base_R_Breast");

            if (!hasInitRotations)
            {
                if (BoneLThigh != null) initRotLThigh = BoneLThigh.localRotation;
                if (BoneRThigh != null) initRotRThigh = BoneRThigh.localRotation;
                if (BoneLCalf != null) initRotLCalf = BoneLCalf.localRotation;
                if (BoneRCalf != null) initRotRCalf = BoneRCalf.localRotation;
                if (BoneLUpperarm != null) initRotLUpperarm = BoneLUpperarm.localRotation;
                if (BoneRUpperarm != null) initRotRUpperarm = BoneRUpperarm.localRotation;
                if (BoneLForearm != null) initRotLForearm = BoneLForearm.localRotation;
                if (BoneRForearm != null) initRotRForearm = BoneRForearm.localRotation;
                if (BoneLHand != null) initRotLHand = BoneLHand.localRotation;
                if (BoneRHand != null) initRotRHand = BoneRHand.localRotation;
                if (BoneLClavicle != null) initRotLClavicle = BoneLClavicle.localRotation;
                if (BoneRClavicle != null) initRotRClavicle = BoneRClavicle.localRotation;
                if (BoneSpine01 != null) initRotSpine01 = BoneSpine01.localRotation;
                if (BoneSpine02 != null) initRotSpine02 = BoneSpine02.localRotation;
                if (BoneNeck != null) initRotNeck = BoneNeck.localRotation;
                if (BoneHead != null) initRotHead = BoneHead.localRotation;
                if (BonePelvis != null) initRotPelvis = BonePelvis.localRotation;
                hasInitRotations = true;
            }

            CacheRenderersAndBlendShapes(bones);
        }

        void CacheRenderersAndBlendShapes(Dictionary<string, Transform> masterBones)
        {
            if (ModelRoot == null)
            {
                BodySkinnedRenderer = null;
                return;
            }
            var allSkinned = ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var commonList = new List<Renderer>(8);
            var luxuryList = new List<Renderer>(6);
            var wardrobeList = new List<Renderer>(16);
            var targetList = new List<SkinnedTargetCache>(allSkinned.Length);

            BodySkinnedRenderer = null;
            EyesRenderer = null;
            EyebrowsRenderer = null;
            EyelashesRenderer = null;
            wardrobeByName.Clear();

            for (int i = 0; i < allSkinned.Length; i++)
            {
                var smr = allSkinned[i];
                if (smr == null) continue;

                string objName = smr.gameObject.name;
                bool isCommon = objName.StartsWith("Common_", StringComparison.OrdinalIgnoreCase);
                bool isLuxury = objName.StartsWith("Luxury_", StringComparison.OrdinalIgnoreCase);
                bool isPartEyes = string.Equals(objName, "Part_Eyes", StringComparison.OrdinalIgnoreCase);
                bool isPartBrows = string.Equals(objName, "Part_Eyebrows", StringComparison.OrdinalIgnoreCase);
                bool isPartLashes = string.Equals(objName, "Part_Eyelashes", StringComparison.OrdinalIgnoreCase);
                bool isExtChild = objName.StartsWith("Ext_", StringComparison.OrdinalIgnoreCase) ||
                                  (smr.transform.parent != null && smr.transform.parent.name.StartsWith("Ext_", StringComparison.OrdinalIgnoreCase));
                bool isWardrobe = isExtChild ||
                                  objName.StartsWith("Hat_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("Hair_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("Face_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("FaceWear_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("Undershirt_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("Overshirt_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("Pants_", StringComparison.OrdinalIgnoreCase) ||
                                  objName.StartsWith("Shoes_", StringComparison.OrdinalIgnoreCase);
                bool isBody = !isCommon && !isLuxury && !isPartEyes && !isPartBrows && !isPartLashes && !isWardrobe &&
                              (string.Equals(objName, "Body_Human", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(objName, "Character", StringComparison.OrdinalIgnoreCase) ||
                               objName.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               BodySkinnedRenderer == null);

                if (isBody) BodySkinnedRenderer = smr;
                else if (isPartEyes) EyesRenderer = smr;
                else if (isPartBrows) EyebrowsRenderer = smr;
                else if (isPartLashes) EyelashesRenderer = smr;
                else if (isWardrobe)
                {
                    wardrobeList.Add(smr);
                    wardrobeByName[objName] = smr;
                    if (smr.transform.parent != null && smr.transform.parent.name.StartsWith("Ext_", StringComparison.OrdinalIgnoreCase))
                    {
                        wardrobeByName[smr.transform.parent.name] = smr;
                    }
                }
                else if (isCommon) commonList.Add(smr);
                else if (isLuxury) luxuryList.Add(smr);

                RemapBonesToMasterIfNeeded(smr, masterBones);

                int[] indices = new int[(int)BlendShapeSlot.Count];
                Mesh mesh = smr.sharedMesh;
                for (int b = 0; b < BlendShapeNames.Length; b++)
                {
                    indices[b] = mesh != null ? mesh.GetBlendShapeIndex(BlendShapeNames[b]) : -1;
                }

                targetList.Add(new SkinnedTargetCache
                {
                    Renderer = smr,
                    IsBody = isBody,
                    Indices = indices
                });
            }

            WardrobeRenderers = wardrobeList.ToArray();
            CommonOutfitRenderers = commonList.ToArray();
            LuxuryOutfitRenderers = luxuryList.ToArray();
            skinnedTargets = targetList.ToArray();
        }

        void RemapBonesToMasterIfNeeded(SkinnedMeshRenderer smr, Dictionary<string, Transform> masterBones)
        {
            if (smr == null || masterBones == null || masterBones.Count == 0) return;
            Transform[] currentBones = smr.bones;
            if (currentBones == null || currentBones.Length == 0) return;

            bool needsRemap = false;
            for (int i = 0; i < currentBones.Length; i++)
            {
                var b = currentBones[i];
                if (b == null || !b.IsChildOf(ModelRoot))
                {
                    needsRemap = true;
                    break;
                }
            }

            if (!needsRemap) return;

            var remapped = new Transform[currentBones.Length];
            for (int i = 0; i < currentBones.Length; i++)
            {
                var src = currentBones[i];
                if (src != null && masterBones.TryGetValue(src.name, out var masterBone))
                    remapped[i] = masterBone;
                else
                    remapped[i] = src;
            }
            smr.bones = remapped;

            if (smr.rootBone != null && masterBones.TryGetValue(smr.rootBone.name, out var masterRoot))
            {
                smr.rootBone = masterRoot;
            }
            else if (BonePelvis != null)
            {
                smr.rootBone = BonePelvis;
            }
        }

        static void CollectTransformsRecursive(Transform root, Dictionary<string, Transform> map)
        {
            if (root == null) return;
            if (!map.ContainsKey(root.name))
            {
                map[root.name] = root;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                CollectTransformsRecursive(root.GetChild(i), map);
            }
        }

        public void EnsureSockets()
        {
            if (ModelRoot == null) CacheBoneReferences();
            if (ModelRoot == null) return;

            if (RightHandSocket == null)
            {
                Transform parent = BoneRHand != null ? BoneRHand : ModelRoot;
                var rHand = parent.Find("Socket_RightHand");
                if (rHand == null)
                {
                    var go = new GameObject("Socket_RightHand");
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = BoneRHand != null ? new Vector3(0.04f, -0.06f, 0.02f) : new Vector3(0.35f, 0.75f, 0.25f);
                    go.transform.localRotation = Quaternion.identity;
                    RightHandSocket = go.transform;
                }
                else
                {
                    RightHandSocket = rHand;
                }
            }

            if (LeftHandSocket == null)
            {
                Transform parent = BoneLHand != null ? BoneLHand : ModelRoot;
                var lHand = parent.Find("Socket_LeftHand");
                if (lHand == null)
                {
                    var go = new GameObject("Socket_LeftHand");
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = BoneLHand != null ? new Vector3(-0.04f, -0.06f, 0.02f) : new Vector3(-0.35f, 0.75f, 0.25f);
                    go.transform.localRotation = Quaternion.identity;
                    LeftHandSocket = go.transform;
                }
                else
                {
                    LeftHandSocket = lHand;
                }
            }

            if (BackSocket == null)
            {
                Transform parent = BoneSpine02 != null ? BoneSpine02 : ModelRoot;
                var back = parent.Find("Socket_Back");
                if (back == null)
                {
                    var go = new GameObject("Socket_Back");
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = BoneSpine02 != null ? new Vector3(0f, 0.05f, -0.15f) : new Vector3(0f, 0.9f, -0.2f);
                    go.transform.localRotation = Quaternion.identity;
                    BackSocket = go.transform;
                }
                else
                {
                    BackSocket = back;
                }
            }

            ClearHeldProps();
        }

        /// <summary>
        /// Completely removes any held tools, weapons, shields, or equipment props from all sockets.
        /// Enforces pure unarmed T-Pose per director directive.
        /// </summary>
        public void ClearHeldProps()
        {
            if (!gameObject.scene.IsValid()) return;

            void ClearSocket(Transform socket)
            {
                if (socket == null) return;
                for (int i = socket.childCount - 1; i >= 0; i--)
                {
                    var child = socket.GetChild(i);
                    if (child == null) continue;
                    if (UnityEngine.Application.isPlaying)
                        Destroy(child.gameObject);
                    else
                        DestroyImmediate(child.gameObject);
                }
            }

            ClearSocket(RightHandSocket);
            ClearSocket(LeftHandSocket);
            ClearSocket(BackSocket);
        }

        /// <summary>
        /// Applies pure abstract numeric DNA using BlendShapes for anatomical volume/lengths
        /// and uniform-only skeletal scales (zero parent-child cascade, zero affine shear, zero GC).
        /// </summary>
        public void ApplyDNA(in CharacterDNA dna, bool allowRendererToggle = true)
        {
            DNA = dna;
            if (skinnedTargets == null || BoneSpine01 == null) CacheBoneReferences();

            // 1. Uniform-only skeletal proportions (zero affine shear, zero parent-child compounding)
            float heightMult = DNA.GetHeightMultiplier();
            if (ModelRoot != null)
            {
                ModelRoot.localScale = Vector3.one * (BaseHeightScale * heightMult);
            }

            // Reset all non-leaf intermediate bones strictly to Vector3.one (eliminates legacy cascade)
            if (BonePelvis != null) BonePelvis.localScale = Vector3.one;
            if (BoneWaist != null) BoneWaist.localScale = Vector3.one;
            if (BoneSpine01 != null) BoneSpine01.localScale = Vector3.one;
            if (BoneSpine02 != null) BoneSpine02.localScale = Vector3.one;
            if (BoneNeck != null) BoneNeck.localScale = Vector3.one;
            if (BoneJaw != null) BoneJaw.localScale = Vector3.one;
            if (BoneLBreast != null) BoneLBreast.localScale = Vector3.one;
            if (BoneRBreast != null) BoneRBreast.localScale = Vector3.one;
            if (BoneLClavicle != null) BoneLClavicle.localScale = Vector3.one;
            if (BoneRClavicle != null) BoneRClavicle.localScale = Vector3.one;
            if (BoneLUpperarm != null) BoneLUpperarm.localScale = Vector3.one;
            if (BoneRUpperarm != null) BoneRUpperarm.localScale = Vector3.one;
            if (BoneLForearm != null) BoneLForearm.localScale = Vector3.one;
            if (BoneRForearm != null) BoneRForearm.localScale = Vector3.one;
            if (BoneLThigh != null) BoneLThigh.localScale = Vector3.one;
            if (BoneRThigh != null) BoneRThigh.localScale = Vector3.one;
            if (BoneLCalf != null) BoneLCalf.localScale = Vector3.one;
            if (BoneRCalf != null) BoneRCalf.localScale = Vector3.one;

            // Leaf bones stay Vector3.one in MPFB2 DNA v3 (Head/Hands/Feet morph cleanly via SK_* Shape Keys without deforming hands or clothes)
            if (BoneHead != null) BoneHead.localScale = Vector3.one;
            if (BoneLHand != null) BoneLHand.localScale = Vector3.one;
            if (BoneRHand != null) BoneRHand.localScale = Vector3.one;
            if (BoneLFoot != null) BoneLFoot.localScale = Vector3.one;
            if (BoneRFoot != null) BoneRFoot.localScale = Vector3.one;

            // 2. Evaluate all 49 BlendShape weights into cached stack-free array (0 Bytes GC)
            CharacterDNA.GetBipolarWeights(DNA.BellyFullness, out cachedWeights[(int)BlendShapeSlot.BellyMinus], out cachedWeights[(int)BlendShapeSlot.BellyPlus]);
            CharacterDNA.GetBipolarWeights(DNA.WaistGirth, out cachedWeights[(int)BlendShapeSlot.WaistMinus], out cachedWeights[(int)BlendShapeSlot.WaistPlus]);
            CharacterDNA.GetBipolarWeights(DNA.ChestGirth, out cachedWeights[(int)BlendShapeSlot.ChestMinus], out cachedWeights[(int)BlendShapeSlot.ChestPlus]);
            cachedWeights[(int)BlendShapeSlot.BreastsPlus] = CharacterDNA.GetUnipolarAboveNeutral(DNA.BreastSize);
            CharacterDNA.GetBipolarWeights(DNA.BreastLift, out cachedWeights[(int)BlendShapeSlot.BreastLiftMinus], out cachedWeights[(int)BlendShapeSlot.BreastLiftPlus]);
            CharacterDNA.GetBipolarWeights(DNA.BreastSpacing, out cachedWeights[(int)BlendShapeSlot.BreastSpacingMinus], out cachedWeights[(int)BlendShapeSlot.BreastSpacingPlus]);
            CharacterDNA.GetBipolarWeights(DNA.PelvisWidth, out cachedWeights[(int)BlendShapeSlot.PelvisMinus], out cachedWeights[(int)BlendShapeSlot.PelvisPlus]);
            CharacterDNA.GetBipolarWeights(DNA.ButtocksSize, out cachedWeights[(int)BlendShapeSlot.ButtocksMinus], out cachedWeights[(int)BlendShapeSlot.ButtocksPlus]);
            cachedWeights[(int)BlendShapeSlot.GenderFemale] = (DNA.Gender / 255.0f) * 100f;
            CharacterDNA.GetBipolarWeights(DNA.Muscularity, out cachedWeights[(int)BlendShapeSlot.MuscleMinus], out cachedWeights[(int)BlendShapeSlot.MusclePlus]);
            CharacterDNA.GetBipolarWeights(DNA.BodyWeight, out cachedWeights[(int)BlendShapeSlot.WeightMinus], out cachedWeights[(int)BlendShapeSlot.WeightPlus]);
            cachedWeights[(int)BlendShapeSlot.HatTuck] = (DNA.HatIndex > 0) ? 100f : 0f;
            CharacterDNA.GetBipolarWeights(DNA.ShoulderWidth, out cachedWeights[(int)BlendShapeSlot.ShoulderWidthMinus], out cachedWeights[(int)BlendShapeSlot.ShoulderWidthPlus]);
            CharacterDNA.GetBipolarWeights(DNA.NeckThickness, out cachedWeights[(int)BlendShapeSlot.NeckThickMinus], out cachedWeights[(int)BlendShapeSlot.NeckThickPlus]);
            CharacterDNA.GetBipolarWeights(DNA.NeckLength, out cachedWeights[(int)BlendShapeSlot.NeckLengthMinus], out cachedWeights[(int)BlendShapeSlot.NeckLengthPlus]);
            CharacterDNA.GetBipolarWeights(DNA.ArmThickness, out cachedWeights[(int)BlendShapeSlot.ArmMuscleMinus], out cachedWeights[(int)BlendShapeSlot.ArmMusclePlus]);
            CharacterDNA.GetBipolarWeights(DNA.ArmLength, out cachedWeights[(int)BlendShapeSlot.ArmLengthMinus], out cachedWeights[(int)BlendShapeSlot.ArmLengthPlus]);
            CharacterDNA.GetBipolarWeights(DNA.LegThickness, out cachedWeights[(int)BlendShapeSlot.LegMuscleMinus], out cachedWeights[(int)BlendShapeSlot.LegMusclePlus]);
            CharacterDNA.GetBipolarWeights(DNA.LegLength, out cachedWeights[(int)BlendShapeSlot.LegLengthMinus], out cachedWeights[(int)BlendShapeSlot.LegLengthPlus]);
            CharacterDNA.GetBipolarWeights(DNA.WristThickness, out cachedWeights[(int)BlendShapeSlot.HandSizeMinus], out cachedWeights[(int)BlendShapeSlot.HandSizePlus]);
            CharacterDNA.GetBipolarWeights(DNA.FootScale, out cachedWeights[(int)BlendShapeSlot.FootSizeMinus], out cachedWeights[(int)BlendShapeSlot.FootSizePlus]);

            // 360-degree Head & Face DNA v3
            CharacterDNA.GetBipolarWeights(DNA.HeadScale, out cachedWeights[(int)BlendShapeSlot.HeadSizeMinus], out cachedWeights[(int)BlendShapeSlot.HeadSizePlus]);
            CharacterDNA.GetBipolarWeights(DNA.JawWidth, out cachedWeights[(int)BlendShapeSlot.JawMinus], out cachedWeights[(int)BlendShapeSlot.JawPlus]);
            CharacterDNA.GetBipolarWeights(DNA.ChinLength, out cachedWeights[(int)BlendShapeSlot.ChinLengthMinus], out cachedWeights[(int)BlendShapeSlot.ChinLengthPlus]);
            CharacterDNA.GetBipolarWeights(DNA.Cheekbones, out cachedWeights[(int)BlendShapeSlot.CheekbonesMinus], out cachedWeights[(int)BlendShapeSlot.CheekbonesPlus]);
            CharacterDNA.GetBipolarWeights(DNA.NoseWidth, out cachedWeights[(int)BlendShapeSlot.NoseWidthMinus], out cachedWeights[(int)BlendShapeSlot.NoseWidthPlus]);
            CharacterDNA.GetBipolarWeights(DNA.NoseLength, out cachedWeights[(int)BlendShapeSlot.NoseLengthMinus], out cachedWeights[(int)BlendShapeSlot.NoseLengthPlus]);
            CharacterDNA.GetBipolarWeights(DNA.EyeSize, out cachedWeights[(int)BlendShapeSlot.EyeSizeMinus], out cachedWeights[(int)BlendShapeSlot.EyeSizePlus]);
            CharacterDNA.GetBipolarWeights(DNA.EyeTilt, out cachedWeights[(int)BlendShapeSlot.EyeTiltMinus], out cachedWeights[(int)BlendShapeSlot.EyeTiltPlus]);
            CharacterDNA.GetBipolarWeights(DNA.BrowHeight, out cachedWeights[(int)BlendShapeSlot.BrowHeightMinus], out cachedWeights[(int)BlendShapeSlot.BrowHeightPlus]);
            CharacterDNA.GetBipolarWeights(DNA.MouthWidth, out cachedWeights[(int)BlendShapeSlot.MouthWidthMinus], out cachedWeights[(int)BlendShapeSlot.MouthWidthPlus]);
            CharacterDNA.GetBipolarWeights(DNA.EarSize, out cachedWeights[(int)BlendShapeSlot.EarSizeMinus], out cachedWeights[(int)BlendShapeSlot.EarSizePlus]);

            var topItem = WardrobeCatalog != null ? WardrobeCatalog.GetItem(CharacterWardrobeSlot.Top, DNA.UndershirtIndex) : null;
            var outerItem = WardrobeCatalog != null ? WardrobeCatalog.GetItem(CharacterWardrobeSlot.Outerwear, DNA.OvershirtIndex) : null;
            var bottomItem = WardrobeCatalog != null ? WardrobeCatalog.GetItem(CharacterWardrobeSlot.Bottom, DNA.PantsIndex) : null;
            var footwearItem = WardrobeCatalog != null ? WardrobeCatalog.GetItem(CharacterWardrobeSlot.Footwear, DNA.ShoesIndex) : null;
            var fullOutfitItem = WardrobeCatalog != null ? WardrobeCatalog.GetItem(CharacterWardrobeSlot.FullOutfit, DNA.FullOutfitIndex) : null;

            bool hideFeet = (footwearItem != null ? footwearItem.HidesFeet : (DNA.ShoesIndex > 0)) || (DNA.SubmeshMask & BodySubmeshMask.HideFeet) != 0;
            cachedWeights[(int)BlendShapeSlot.HideFeet] = hideFeet ? 100f : 0f;

            cachedWeights[(int)BlendShapeSlot.HideTorso] = 0f;
            cachedWeights[(int)BlendShapeSlot.HideLegs] = 0f;
            cachedWeights[(int)BlendShapeSlot.HideCalves] = 0f;
            cachedWeights[(int)BlendShapeSlot.TuckAnkle] = (footwearItem != null && footwearItem.TucksPants) ? 100f : 0f;

            bool hasFull = fullOutfitItem != null;
            bool topVisible = !hasFull && DNA.UndershirtIndex > 0 && (outerItem == null || !outerItem.HidesUndershirt);
            bool outerVisible = !hasFull && DNA.OvershirtIndex > 0;
            bool bottomVisible = !hasFull && DNA.PantsIndex > 0;

            float mUpperChest = ((topVisible && (topItem == null || topItem.CoversChest)) ||
                                 (outerVisible && (outerItem == null || outerItem.CoversChest)) ||
                                 (hasFull && fullOutfitItem.CoversChest)) ? 1f : 0f;
            float mBelly = ((topVisible && (topItem == null || topItem.CoversBelly)) ||
                            (outerVisible && (outerItem == null || outerItem.CoversBelly)) ||
                            (hasFull && fullOutfitItem.CoversBelly)) ? 1f : 0f;
            float mPelvisThighs = (bottomVisible || (hasFull && fullOutfitItem.HidesPants)) ? 1f : 0f;
            float mCalves = ((hasFull && fullOutfitItem.HidesPants && !fullOutfitItem.KeepsCalvesVisible) ||
                             (bottomVisible && (bottomItem == null || !bottomItem.KeepsCalvesVisible)) ||
                             (DNA.ShoesIndex > 0 && footwearItem != null && footwearItem.TucksPants)) ? 1f : 0f;
            currentBodyHideMask = new Vector4(mUpperChest, mBelly, mPelvisThighs, mCalves);

            // 3. Apply BlendShapes across body and ALL 7-slot modular wardrobe meshes
            if (skinnedTargets != null)
            {
                for (int t = 0; t < skinnedTargets.Length; t++)
                {
                    var target = skinnedTargets[t];
                    if (target.Renderer == null || target.Indices == null) continue;

                    for (int s = 0; s < (int)BlendShapeSlot.Count; s++)
                    {
                        int shapeIdx = target.Indices[s];
                        if (shapeIdx < 0) continue;

                        bool bodyOnly = s == (int)BlendShapeSlot.HideFeet || s == (int)BlendShapeSlot.HideTorso || s == (int)BlendShapeSlot.HideLegs || s == (int)BlendShapeSlot.HideCalves;
                        float weight = (bodyOnly && !target.IsBody)
                            ? 0f
                            : cachedWeights[s];
                        target.Renderer.SetBlendShapeWeight(shapeIdx, weight);
                    }
                }
            }

            // 4. Dynamic 7-Slot Wardrobe Switching & Independent Visual Tints
            if (allowRendererToggle)
            {
                ApplyWardrobe();
            }

            int skinIdx = Math.Clamp((int)DNA.SkinToneIndex, 0, SkinPalette.Length - 1);
            SkinTint = SkinPalette[skinIdx];

            int eyeIdx = Math.Clamp((int)DNA.EyeColorIndex, 0, EyePalette.Length - 1);
            EyeColor = EyePalette[eyeIdx];
            EyeTintStrength = eyeIdx == 0 ? 0f : 1f;

            int hairIdx = Math.Clamp((int)DNA.HairColorIndex, 0, HairPalette.Length - 1);
            HairTint = HairPalette[hairIdx];

            int clothIdx = Math.Clamp((int)DNA.ClothingColor, 0, ClothingPalette.Length - 1);
            ClothingTint = ClothingPalette[clothIdx];

            ApplyTint();
            ApplyLayerCoverageMasks();
            ApplySubmeshMask(DNA.SubmeshMask);
            ResetBonesToRestPose();
        }

        public void ApplyWardrobe()
        {
            if (BodySkinnedRenderer != null) BodySkinnedRenderer.enabled = true;
            if (EyesRenderer != null) EyesRenderer.enabled = true;
            if (EyebrowsRenderer != null) EyebrowsRenderer.enabled = true;
            if (EyelashesRenderer != null) EyelashesRenderer.enabled = true;
            Array.Clear(activeSlotItems, 0, activeSlotItems.Length);
            Array.Clear(activeSlotRenderers, 0, activeSlotRenderers.Length);

            if (WardrobeRenderers != null && WardrobeRenderers.Length > 0)
            {
                for (int i = 0; i < WardrobeRenderers.Length; i++)
                {
                    if (WardrobeRenderers[i] != null) WardrobeRenderers[i].enabled = false;
                }

                if (WardrobeCatalog != null)
                {
                    var headgear = WardrobeCatalog.GetItem(CharacterWardrobeSlot.Headgear, DNA.HatIndex);
                    var hair = WardrobeCatalog.GetItem(CharacterWardrobeSlot.Hair, DNA.HairIndex);
                    var eyewear = WardrobeCatalog.GetItem(CharacterWardrobeSlot.EyewearAndMasks, DNA.FaceWearIndex);
                    var fullOutfit = WardrobeCatalog.GetItem(CharacterWardrobeSlot.FullOutfit, DNA.FullOutfitIndex);
                    var top = WardrobeCatalog.GetItem(CharacterWardrobeSlot.Top, DNA.UndershirtIndex);
                    var outerwear = WardrobeCatalog.GetItem(CharacterWardrobeSlot.Outerwear, DNA.OvershirtIndex);
                    var bottom = WardrobeCatalog.GetItem(CharacterWardrobeSlot.Bottom, DNA.PantsIndex);
                    var footwear = WardrobeCatalog.GetItem(CharacterWardrobeSlot.Footwear, DNA.ShoesIndex);

                    bool hideHair = headgear != null && headgear.HidesHair;
                    bool hasFull = fullOutfit != null;
                    bool hideTop = hasFull || (outerwear != null && outerwear.HidesUndershirt);
                    bool hideOuter = hasFull;
                    bool hideBottom = hasFull || (outerwear != null && outerwear.HidesPants);

                    EnableAndTrack(headgear, CharacterWardrobeSlot.Headgear);
                    if (!hideHair) EnableAndTrack(hair, CharacterWardrobeSlot.Hair);
                    EnableAndTrack(eyewear, CharacterWardrobeSlot.EyewearAndMasks);
                    if (hasFull) EnableAndTrack(fullOutfit, CharacterWardrobeSlot.FullOutfit);
                    if (!hideTop) EnableAndTrack(top, CharacterWardrobeSlot.Top);
                    if (!hideOuter) EnableAndTrack(outerwear, CharacterWardrobeSlot.Outerwear);
                    if (!hideBottom) EnableAndTrack(bottom, CharacterWardrobeSlot.Bottom);
                    EnableAndTrack(footwear, CharacterWardrobeSlot.Footwear);
                }
                else
                {
                    EnableByPrefixAndIndex("Hat_", DNA.HatIndex);
                    EnableByPrefixAndIndex("Hair_", DNA.HairIndex);
                    EnableByPrefixAndIndex("Face_", DNA.FaceWearIndex);
                    EnableByPrefixAndIndex("Undershirt_", DNA.UndershirtIndex);
                    EnableByPrefixAndIndex("Overshirt_", DNA.OvershirtIndex);
                    EnableByPrefixAndIndex("Pants_", DNA.PantsIndex);
                    EnableByPrefixAndIndex("Shoes_", DNA.ShoesIndex);
                }
                return;
            }

            ApplyOutfitStyle(DNA.OutfitStyle);
        }

        void EnableAndTrack(WardrobeItemDefinition item, CharacterWardrobeSlot slot)
        {
            var r = EnableWardrobeItem(item);
            if (item != null && r != null)
            {
                activeSlotItems[(int)slot] = item;
                activeSlotRenderers[(int)slot] = r;
            }
        }

        public int GetEffectiveLayerOrder(CharacterWardrobeSlot slot, WardrobeItemDefinition item)
        {
            int idx = (int)slot;
            if (SlotLayerOrders != null && idx >= 0 && idx < SlotLayerOrders.Length && SlotLayerOrders[idx] >= 0)
            {
                return SlotLayerOrders[idx];
            }
            return item != null ? item.LayerOrder : ModularWardrobeCatalog.GetDefaultLayerOrder(slot);
        }

        void ApplyLayerCoverageMasks()
        {
            EnsurePropertyBlocks();
            if (BodySkinnedRenderer != null)
            {
                BodySkinnedRenderer.GetPropertyBlock(clothPropertyBlock);
                clothPropertyBlock.SetFloat(UseUpperMaskId, 0f);
                BodySkinnedRenderer.SetPropertyBlock(clothPropertyBlock);
            }
            for (int s = 0; s < 8; s++)
            {
                var r = activeSlotRenderers[s];
                if (r != null)
                {
                    r.GetPropertyBlock(clothPropertyBlock);
                    clothPropertyBlock.SetFloat(UseUpperMaskId, 0f);
                    clothPropertyBlock.SetFloat(UseHatRimMaskId, 0f);
                    r.SetPropertyBlock(clothPropertyBlock);
                }
            }
        }

        void ApplyMergedMaskToRenderer(Renderer targetRenderer, int cacheIndex, int targetLayer)
        {
            if (targetRenderer == null) return;
            Array.Clear(maskMergeBuffer, 0, maskMergeBuffer.Length);
            bool anyUpper = false;

            for (int u = 0; u < 8; u++)
            {
                if (targetLayer == 0 && (u == (int)CharacterWardrobeSlot.Headgear || u == (int)CharacterWardrobeSlot.Hair || u == (int)CharacterWardrobeSlot.EyewearAndMasks))
                    continue;
                var upperItem = activeSlotItems[u];
                if (upperItem == null || upperItem.CoverageMask == null) continue;
                int upperLayer = GetEffectiveLayerOrder((CharacterWardrobeSlot)u, upperItem);
                if (upperLayer <= targetLayer) continue;

                var covTex = upperItem.CoverageMask;
                if (!covTex.isReadable || covTex.width != 64 || covTex.height != 64) continue;

                var pixels = covTex.GetPixels32();
                if (pixels == null || pixels.Length != 64 * 64) continue;
                for (int p = 0; p < 64 * 64; p++)
                {
                    byte val = pixels[p].r;
                    if (val > maskMergeBuffer[p]) maskMergeBuffer[p] = val;
                }
                anyUpper = true;
            }

            targetRenderer.GetPropertyBlock(clothPropertyBlock);
            bool isHairSlot = (cacheIndex == (int)CharacterWardrobeSlot.Hair + 1);
            var activeHat = activeSlotItems[(int)CharacterWardrobeSlot.Headgear];
            if (isHairSlot && activeHat != null && activeHat.CoverageMask != null &&
                GetEffectiveLayerOrder(CharacterWardrobeSlot.Headgear, activeHat) > targetLayer)
            {
                clothPropertyBlock.SetTexture(HatRimTexId, activeHat.CoverageMask);
                clothPropertyBlock.SetFloat(UseHatRimMaskId, 1f);
                clothPropertyBlock.SetFloat(UseUpperMaskId, 0f);
                targetRenderer.SetPropertyBlock(clothPropertyBlock);
                return;
            }
            clothPropertyBlock.SetFloat(UseHatRimMaskId, 0f);

            if (anyUpper)
            {
                var tex = layerMaskTextures[cacheIndex];
                if (tex == null)
                {
                    tex = new Texture2D(64, 64, TextureFormat.R8, false, true)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    layerMaskTextures[cacheIndex] = tex;
                }
                tex.LoadRawTextureData(maskMergeBuffer);
                tex.Apply(false, false);
                clothPropertyBlock.SetTexture(UpperMaskTexId, tex);
                clothPropertyBlock.SetFloat(UseUpperMaskId, 1f);
            }
            else
            {
                clothPropertyBlock.SetFloat(UseUpperMaskId, 0f);
            }
            targetRenderer.SetPropertyBlock(clothPropertyBlock);
        }

        Renderer EnableWardrobeItem(WardrobeItemDefinition item)
        {
            if (item == null) return null;
            if (!string.IsNullOrEmpty(item.EmbeddedRendererName) && wardrobeByName.TryGetValue(item.EmbeddedRendererName, out var r) && r != null)
            {
                r.enabled = true;
                return r;
            }
            if (item.ExternalPrefab != null && ModelRoot != null)
            {
                string instName = "Ext_" + item.ItemId;
                if (!wardrobeByName.TryGetValue(instName, out var extR) || extR == null)
                {
                    var go = Instantiate(item.ExternalPrefab, ModelRoot);
                    go.name = instName;
                    extR = go.GetComponentInChildren<SkinnedMeshRenderer>(true) ?? (Renderer)go.GetComponentInChildren<MeshRenderer>(true);
                    if (extR != null)
                    {
                        if (extR is SkinnedMeshRenderer extSmr)
                        {
                            RemapSkinnedBonesToRig(extSmr);
                        }
                        CacheBoneReferences();
                        wardrobeByName[instName] = extR;
                        if (extR is SkinnedMeshRenderer cachedSmr && cachedSmr.sharedMesh != null)
                        {
                            var m = cachedSmr.sharedMesh;
                            for (int b = 0; b < BlendShapeNames.Length; b++)
                            {
                                int idx = m.GetBlendShapeIndex(BlendShapeNames[b]);
                                if (idx >= 0) cachedSmr.SetBlendShapeWeight(idx, cachedWeights[b]);
                            }
                        }
                    }
                }
                if (extR != null) extR.enabled = true;
                return extR;
            }
            return null;
        }

        /// <summary>
        /// Dynamically binds any external custom-designed clothing/accessory prefab's SkinnedMeshRenderer
        /// to this character's live Armature bones by name so it poses and morphs with DNA v4.
        /// </summary>
        void RemapSkinnedBonesToRig(SkinnedMeshRenderer extSmr)
        {
            if (extSmr == null || ModelRoot == null) return;
            var rigMap = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in ModelRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && !rigMap.ContainsKey(t.name)) rigMap[t.name] = t;
            }

            var srcBones = extSmr.bones;
            if (srcBones != null && srcBones.Length > 0)
            {
                var mapped = new Transform[srcBones.Length];
                for (int i = 0; i < srcBones.Length; i++)
                {
                    if (srcBones[i] != null && rigMap.TryGetValue(srcBones[i].name, out var targetBone))
                        mapped[i] = targetBone;
                    else
                        mapped[i] = srcBones[i];
                }
                extSmr.bones = mapped;
            }
            if (extSmr.rootBone != null && rigMap.TryGetValue(extSmr.rootBone.name, out var rootTarget))
            {
                extSmr.rootBone = rootTarget;
            }
        }

        void EnableByPrefixAndIndex(string prefix, int oneBasedIndex)
        {
            if (oneBasedIndex <= 0 || WardrobeRenderers == null) return;
            int match = 0;
            for (int i = 0; i < WardrobeRenderers.Length; i++)
            {
                var r = WardrobeRenderers[i];
                if (r != null && r.gameObject.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    match++;
                    if (match == oneBasedIndex) { r.enabled = true; return; }
                }
            }
        }

        public void ApplyOutfitStyle(CharacterOutfitStyle style)
        {
            bool showCommon = style == CharacterOutfitStyle.Common;
            bool showLuxury = style == CharacterOutfitStyle.Luxury;

            if (BodySkinnedRenderer != null)
                BodySkinnedRenderer.enabled = true;

            if (CommonOutfitRenderers != null)
            {
                for (int i = 0; i < CommonOutfitRenderers.Length; i++)
                {
                    var r = CommonOutfitRenderers[i];
                    if (r != null) r.enabled = showCommon;
                }
            }

            if (LuxuryOutfitRenderers != null)
            {
                for (int i = 0; i < LuxuryOutfitRenderers.Length; i++)
                {
                    var r = LuxuryOutfitRenderers[i];
                    if (r != null) r.enabled = showLuxury;
                }
            }
        }

        /// <summary>
        /// Resets all skeleton bones strictly to their pristine native T-Pose bind rotations.
        /// Procedural limb swings, arm flaring, slouch, and stance spread are disabled
        /// so morphology and bone scaling can be tuned with 100% anatomical clarity in pure T-pose.
        /// </summary>
        public void ResetBonesToRestPose()
        {
            if (!hasInitRotations) return;

            if (BoneLUpperarm != null) BoneLUpperarm.localRotation = initRotLUpperarm;
            if (BoneRUpperarm != null) BoneRUpperarm.localRotation = initRotRUpperarm;
            if (BoneLForearm != null) BoneLForearm.localRotation = initRotLForearm;
            if (BoneRForearm != null) BoneRForearm.localRotation = initRotRForearm;
            if (BoneLHand != null) BoneLHand.localRotation = initRotLHand;
            if (BoneRHand != null) BoneRHand.localRotation = initRotRHand;
            if (BoneLClavicle != null) BoneLClavicle.localRotation = initRotLClavicle;
            if (BoneRClavicle != null) BoneRClavicle.localRotation = initRotRClavicle;

            if (BoneSpine01 != null) BoneSpine01.localRotation = initRotSpine01;
            if (BoneSpine02 != null) BoneSpine02.localRotation = initRotSpine02;
            if (BoneNeck != null) BoneNeck.localRotation = initRotNeck;
            if (BoneHead != null) BoneHead.localRotation = initRotHead;
            if (BonePelvis != null) BonePelvis.localRotation = initRotPelvis;

            if (BoneLThigh != null) BoneLThigh.localRotation = initRotLThigh;
            if (BoneRThigh != null) BoneRThigh.localRotation = initRotRThigh;
            if (BoneLCalf != null) BoneLCalf.localRotation = initRotLCalf;
            if (BoneRCalf != null) BoneRCalf.localRotation = initRotRCalf;

            if (ModelRoot != null) ModelRoot.localPosition = Vector3.zero;
        }

        /// <summary>
        /// Pure T-Pose & Rigid Root Locomotion.
        /// Procedural animations, limb swings, and breathing oscillations are completely disabled
        /// per director specification. The character remains locked in pristine T-Pose,
        /// moving through space as a solid rigid entity ("حطبة") allowing clean morphology inspection.
        /// </summary>
        public void UpdateProceduralGait(float speed, bool isMoving, float deltaTime)
        {
            if (UseAnimator && CharacterAnimator != null && CharacterAnimator.runtimeAnimatorController != null)
            {
                if (!CharacterAnimator.enabled) CharacterAnimator.enabled = true;
                return;
            }
            if (!hasAttemptedBoneCache && BoneLThigh == null) CacheBoneReferences();
            ResetBonesToRestPose();
        }

        /// <summary>
        /// Post-animation procedural posture adjustments:
        /// Completely disabled per director directive. Character remains locked in pure T-pose.
        /// </summary>
        void LateUpdate()
        {
            // All procedural animation and post-clip bone modifications are disabled.
            // Bones are strictly locked in pure T-pose.
        }

        public void ApplySubmeshMask(BodySubmeshMask mask)
        {
            DNA.SubmeshMask = mask;
            if (skinnedTargets == null) return;

            bool hideFeet = DNA.OutfitStyle == CharacterOutfitStyle.Common ||
                            (mask & BodySubmeshMask.HideFeet) != 0;
            float hideFeetWeight = hideFeet ? 100f : 0f;

            for (int t = 0; t < skinnedTargets.Length; t++)
            {
                var target = skinnedTargets[t];
                if (!target.IsBody || target.Renderer == null || target.Indices == null) continue;
                int idx = target.Indices[(int)BlendShapeSlot.HideFeet];
                if (idx >= 0) target.Renderer.SetBlendShapeWeight(idx, hideFeetWeight);
            }
        }

        /// <summary>
        /// Applies isolated MaterialPropertyBlock tints:
        /// BodySkinnedRenderer receives SkinTint + EyeTint via CharacterSkinEyeURP mask channels
        /// without ever contaminating sclera or underwear; outfits receive ClothingTint only.
        /// Strictly 0 Bytes GC.
        /// </summary>
        public void ApplyTint()
        {
            EnsurePropertyBlocks();

            if (BodySkinnedRenderer != null)
            {
                skinPropertyBlock.Clear();
                skinPropertyBlock.SetColor(BaseColorId, SkinTint);
                skinPropertyBlock.SetColor(SkinTintId, SkinTint);
                skinPropertyBlock.SetColor(EyeTintId, EyeColor);
                skinPropertyBlock.SetFloat(EyeTintStrengthId, EyeTintStrength);
                skinPropertyBlock.SetVector(HideMaskId, currentBodyHideMask);
                BodySkinnedRenderer.SetPropertyBlock(skinPropertyBlock);
            }

            if (EyesRenderer != null)
            {
                clothPropertyBlock.Clear();
                clothPropertyBlock.SetColor(BaseColorId, EyeColor);
                EyesRenderer.SetPropertyBlock(clothPropertyBlock);
            }

            if (EyebrowsRenderer != null)
            {
                clothPropertyBlock.Clear();
                clothPropertyBlock.SetColor(BaseColorId, HairTint);
                EyebrowsRenderer.SetPropertyBlock(clothPropertyBlock);
            }

            if (EyelashesRenderer != null)
            {
                clothPropertyBlock.Clear();
                clothPropertyBlock.SetColor(BaseColorId, HairTint);
                EyelashesRenderer.SetPropertyBlock(clothPropertyBlock);
            }

            if (WardrobeRenderers != null)
            {
                for (int i = 0; i < WardrobeRenderers.Length; i++)
                {
                    var r = WardrobeRenderers[i];
                    if (r == null) continue;
                    bool isHair = r.gameObject.name.StartsWith("Hair_", StringComparison.OrdinalIgnoreCase);
                    r.GetPropertyBlock(clothPropertyBlock);
                    clothPropertyBlock.SetColor(BaseColorId, isHair ? HairTint : ClothingTint);
                    r.SetPropertyBlock(clothPropertyBlock);
                }
            }

            ApplyOutfitTintArray(CommonOutfitRenderers);
            ApplyOutfitTintArray(LuxuryOutfitRenderers);
        }

        void ApplyOutfitTintArray(Renderer[] renderers)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r != null)
                {
                    r.GetPropertyBlock(clothPropertyBlock);
                    clothPropertyBlock.SetColor(BaseColorId, ClothingTint);
                    r.SetPropertyBlock(clothPropertyBlock);
                }
            }
        }

        public void SetTint(Color tint)
        {
            ClothingTint = tint;
            ApplyTint();
        }
    }
}
