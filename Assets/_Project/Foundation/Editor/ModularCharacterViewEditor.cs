using UnityEditor;
using UnityEngine;

namespace WorldFoundation.Editor
{
    /// <summary>
    /// Interactive Custom Inspector for ModularCharacterView.
    /// Provides live BlendShape and uniform bone sliders (belly, waist, chest, breasts,
    /// head/jaw/neck, limbs, outfit switcher, independent skin/eye/cloth tints)
    /// with instant Scene/Game view preview and one-click presets.
    /// </summary>
    [CustomEditor(typeof(ModularCharacterView))]
    public class ModularCharacterViewEditor : UnityEditor.Editor
    {
        bool showBuild = true;
        bool showFace360 = true;
        bool showWardrobe = true;
        bool showTints = true;
        bool showPosture = false;

        static void ApplyPreset(ModularCharacterView view, in CharacterDNA dna, string undoName)
        {
            Undo.RecordObject(view, undoName);
            view.DNA = dna;
            view.ApplyDNA(view.DNA);
            view.ResetBonesToRestPose();
            view.ClearHeldProps();
            EditorUtility.SetDirty(view);
            SceneView.RepaintAll();
        }

        public override void OnInspectorGUI()
        {
            var view = (ModularCharacterView)target;
            if (view == null) return;

            serializedObject.Update();

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("🧬 Character DNA & T-Pose Morphology Studio", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("الشخصية في وضعية T-Pose نقية بدون أنيميشن أو أسلحة. الأجسام والملابس مرتبطة بمفاتيح شكل تشريحية (BlendShapes) وقناع ألوان معزول للجلد والعيون.", MessageType.Info);

            EditorGUILayout.Space(4);

            // --- Quick Presets ---
            EditorGUILayout.LabelField("⚡ Quick Presets (أزرار التحميل السريع)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("🛡️ Warrior Player"))
            {
                ApplyPreset(view, CharacterDNA.DefaultPlayer, "Apply Preset: DefaultPlayer");
            }
            if (GUILayout.Button("🔨 Craftsman Alden"))
            {
                ApplyPreset(view, CharacterDNA.DefaultNPC, "Apply Preset: DefaultNPC");
            }
            if (GUILayout.Button("⚖️ Neutral Basis"))
            {
                ApplyPreset(view, CharacterDNA.Neutral, "Apply Preset: Neutral Basis");
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("👑 Heavy Merchant"))
            {
                var dna = CharacterDNA.DefaultNPC;
                dna.OverallScale = 120;
                dna.BellyFullness = 220;
                dna.WaistGirth = 180;
                dna.ChestGirth = 160;
                dna.OutfitStyle = CharacterOutfitStyle.Luxury;
                dna.SubmeshMask = BodySubmeshMask.None;
                dna.EyeColorIndex = 3;
                dna.ClothingColor = 7;
                ApplyPreset(view, dna, "Apply Preset: HeavyMerchant");
            }
            if (GUILayout.Button("🏹 Slender Scout"))
            {
                var dna = CharacterDNA.DefaultPlayer;
                dna.OverallScale = 110;
                dna.BellyFullness = 50;
                dna.WaistGirth = 90;
                dna.ChestGirth = 110;
                dna.LegLength = 165;
                dna.OutfitStyle = CharacterOutfitStyle.Common;
                dna.SubmeshMask = BodySubmeshMask.HideFeet;
                dna.EyeColorIndex = 2;
                dna.ClothingColor = 2;
                ApplyPreset(view, dna, "Apply Preset: SlenderScout");
            }
            if (GUILayout.Button("🎲 Randomize"))
            {
                ApplyPreset(view, CharacterDNA.GenerateRandom(Random.Range(1, 99999)), "Apply Preset: Randomize");
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);

            EditorGUI.BeginChangeCheck();

            var dnaData = view.DNA;

            // 1. Height & General Build
            showBuild = EditorGUILayout.Foldout(showBuild, "📏 Height & Build (القامة والطول العام)", true, EditorStyles.foldoutHeader);
            if (showBuild)
            {
                EditorGUI.indentLevel++;
                dnaData.Gender = (byte)EditorGUILayout.IntSlider("Gender (0=Male .. 255=Female)", dnaData.Gender, 0, 255);
                dnaData.Muscularity = (byte)EditorGUILayout.IntSlider("Muscularity (الكتلة العضلية الكلية)", dnaData.Muscularity, 0, 255);
                dnaData.BodyWeight = (byte)EditorGUILayout.IntSlider("Body Weight (الوزن والدهون الكلية)", dnaData.BodyWeight, 0, 255);
                dnaData.OverallScale = (byte)EditorGUILayout.IntSlider("Overall Height / Scale", dnaData.OverallScale, 60, 255);
                float meters = dnaData.GetHeightMultiplier() * 1.694f * ModularCharacterView.BaseHeightScale;
                EditorGUILayout.HelpBox($"Calibrated Height: ~{meters:F2} meters (BaseHeightScale = {ModularCharacterView.BaseHeightScale:F2})", MessageType.None);
                EditorGUI.indentLevel--;
            }

            // 2. Head & 360-deg Face (BlendShapes - 100% Live)
            showFace360 = EditorGUILayout.Foldout(showFace360, "🎭 360° Head & Face Customization (تخصيص الرأس والوجه)", true, EditorStyles.foldoutHeader);
            if (showFace360)
            {
                EditorGUI.indentLevel++;
                dnaData.HeadScale = (byte)EditorGUILayout.IntSlider("Head Size (حجم الرأس)", dnaData.HeadScale, 0, 255);
                dnaData.JawWidth = (byte)EditorGUILayout.IntSlider("Jaw Width (عرض الفك)", dnaData.JawWidth, 0, 255);
                dnaData.ChinLength = (byte)EditorGUILayout.IntSlider("Chin Length (طول وبروز الذقن)", dnaData.ChinLength, 0, 255);
                dnaData.Cheekbones = (byte)EditorGUILayout.IntSlider("Cheekbones (عظام الوجنتين)", dnaData.Cheekbones, 0, 255);
                dnaData.NoseWidth = (byte)EditorGUILayout.IntSlider("Nose Width (عرض الأنف)", dnaData.NoseWidth, 0, 255);
                dnaData.NoseLength = (byte)EditorGUILayout.IntSlider("Nose Length (طول الأنف)", dnaData.NoseLength, 0, 255);
                dnaData.EyeSize = (byte)EditorGUILayout.IntSlider("Eye Size (حجم العينين)", dnaData.EyeSize, 0, 255);
                dnaData.EyeTilt = (byte)EditorGUILayout.IntSlider("Eye Tilt (ميلان العينين)", dnaData.EyeTilt, 0, 255);
                dnaData.BrowHeight = (byte)EditorGUILayout.IntSlider("Brow Height (ارتفاع الحاجبين)", dnaData.BrowHeight, 0, 255);
                dnaData.MouthWidth = (byte)EditorGUILayout.IntSlider("Mouth Width (عرض الفم)", dnaData.MouthWidth, 0, 255);
                dnaData.EarSize = (byte)EditorGUILayout.IntSlider("Ear Size (حجم الأذنين)", dnaData.EarSize, 0, 255);
                EditorGUI.indentLevel--;
            }

            // 5. Logical 8-Slot AAA Wardrobe
            showWardrobe = EditorGUILayout.Foldout(showWardrobe, "🧥 Logical 8-Slot Wardrobe (التصنيفات المنطقية)", true, EditorStyles.foldoutHeader);
            if (showWardrobe)
            {
                EditorGUI.indentLevel++;
                dnaData.HatIndex = DrawSlotPopup(view, "Headgear (غطاء الرأس / القبعة)", CharacterWardrobeSlot.Headgear, dnaData.HatIndex);
                dnaData.HairIndex = DrawSlotPopup(view, "Hair (الشعر)", CharacterWardrobeSlot.Hair, dnaData.HairIndex);
                dnaData.FaceWearIndex = DrawSlotPopup(view, "Eyewear & Masks (النظارات والأقنعة)", CharacterWardrobeSlot.EyewearAndMasks, dnaData.FaceWearIndex);
                dnaData.FullOutfitIndex = DrawSlotPopup(view, "Full Outfit (طقم كامل / فستان / رداء)", CharacterWardrobeSlot.FullOutfit, dnaData.FullOutfitIndex);
                dnaData.UndershirtIndex = DrawSlotPopup(view, "Top (الجزء العلوي / القميص)", CharacterWardrobeSlot.Top, dnaData.UndershirtIndex);
                dnaData.OvershirtIndex = DrawSlotPopup(view, "Outerwear (السترة / المعطف)", CharacterWardrobeSlot.Outerwear, dnaData.OvershirtIndex);
                dnaData.PantsIndex = DrawSlotPopup(view, "Bottom (البنطلون / التنورة)", CharacterWardrobeSlot.Bottom, dnaData.PantsIndex);
                dnaData.ShoesIndex = DrawSlotPopup(view, "Footwear (الحذاء)", CharacterWardrobeSlot.Footwear, dnaData.ShoesIndex);
                EditorGUI.indentLevel--;
            }

            // 6. Isolated Tints (Skin / Eyes / Hair / Outfit)
            showTints = EditorGUILayout.Foldout(showTints, "🎨 Isolated Tints (ألوان البشرة والعيون والشعر والملابس)", true, EditorStyles.foldoutHeader);
            if (showTints)
            {
                EditorGUI.indentLevel++;
                dnaData.SkinToneIndex = (byte)EditorGUILayout.IntSlider("Skin Tone Index (0 = Native)", dnaData.SkinToneIndex, 0, 7);
                dnaData.EyeColorIndex = (byte)EditorGUILayout.IntSlider("Eye Color Index (0 = Native)", dnaData.EyeColorIndex, 0, 7);
                dnaData.HairColorIndex = (byte)EditorGUILayout.IntSlider("Hair Color Index (0 = Native)", dnaData.HairColorIndex, 0, 7);
                dnaData.ClothingColor = (byte)EditorGUILayout.IntSlider("Clothing Color Index (0 = Native)", dnaData.ClothingColor, 0, 7);
                dnaData.SubmeshMask = (BodySubmeshMask)EditorGUILayout.EnumFlagsField("Body Submesh Mask", dnaData.SubmeshMask);
                EditorGUI.indentLevel--;
            }

            // 6. Reserved Posture Offsets (Disabled in Pure T-Pose)
            showPosture = EditorGUILayout.Foldout(showPosture, "🤸 Reserved Posture Bytes (محجوزة لمرحلة الأنيميشن)", true, EditorStyles.foldoutHeader);
            if (showPosture)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.HelpBox("مقيدة بوضعية Pure T-Pose حالياً ولن تحرك العظام حتى تفعيل مرحلة الأنيميشن.", MessageType.None);
                dnaData.ArmAbduction = (byte)EditorGUILayout.IntSlider("Arm Abduction (Reserved)", dnaData.ArmAbduction, 0, 255);
                dnaData.SpineSlouch = (byte)EditorGUILayout.IntSlider("Spine Slouch (Reserved)", dnaData.SpineSlouch, 0, 255);
                dnaData.StanceWidth = (byte)EditorGUILayout.IntSlider("Stance Width (Reserved)", dnaData.StanceWidth, 0, 255);
                EditorGUI.indentLevel--;
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(view, "Change Character DNA");
                view.DNA = dnaData;
                view.ApplyDNA(view.DNA);
                EditorUtility.SetDirty(view);
                SceneView.RepaintAll();
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("🧩 Layer Order (ترتيب الطبقات الديناميكي)", EditorStyles.boldLabel);
            if (view.SlotLayerOrders == null || view.SlotLayerOrders.Length != 8)
            {
                view.SlotLayerOrders = new int[] { 70, 50, 60, 10, 30, 20, 40, 35 };
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("البنطلون فوق القميص (Bottom > Top)", GUILayout.Height(24)))
            {
                Undo.RecordObject(view, "Bottom Over Top");
                view.SlotLayerOrders[(int)CharacterWardrobeSlot.Top] = 10;
                view.SlotLayerOrders[(int)CharacterWardrobeSlot.Bottom] = 20;
                view.ApplyDNA(view.DNA);
                EditorUtility.SetDirty(view);
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("القميص فوق البنطلون (Top > Bottom)", GUILayout.Height(24)))
            {
                Undo.RecordObject(view, "Top Over Bottom");
                view.SlotLayerOrders[(int)CharacterWardrobeSlot.Top] = 25;
                view.SlotLayerOrders[(int)CharacterWardrobeSlot.Bottom] = 20;
                view.ApplyDNA(view.DNA);
                EditorUtility.SetDirty(view);
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            for (int s = 0; s < 8; s++)
            {
                view.SlotLayerOrders[s] = EditorGUILayout.IntSlider(((CharacterWardrobeSlot)s).ToString() + " Layer", view.SlotLayerOrders[s], 1, 100);
            }
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(view, "Change Layer Order");
                view.ApplyDNA(view.DNA);
                EditorUtility.SetDirty(view);
                SceneView.RepaintAll();
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("🪵 Posture & Tint Overrides", EditorStyles.boldLabel);
            DrawDefaultInspectorExceptDNA(view);

            serializedObject.ApplyModifiedProperties();
        }

        static byte DrawSlotPopup(ModularCharacterView view, string label, CharacterWardrobeSlot slot, byte current)
        {
            if (view.WardrobeCatalog == null)
            {
                return (byte)EditorGUILayout.IntSlider(label, current, 0, 5);
            }
            var names = new System.Collections.Generic.List<string> { "0: None (بدون)" };
            int idx = 0;
            foreach (var item in view.WardrobeCatalog.Items)
            {
                if (item != null && item.Slot == slot)
                {
                    idx++;
                    names.Add($"{idx}: {item.DisplayName}");
                }
            }
            int sel = Mathf.Clamp(current, 0, names.Count - 1);
            return (byte)EditorGUILayout.Popup(label, sel, names.ToArray());
        }

        void DrawDefaultInspectorExceptDNA(ModularCharacterView view)
        {
            if (GUILayout.Button("Clean Props & Lock Pure T-Pose (تجريد الأدوات وقفل T-Pose)", GUILayout.Height(28)))
            {
                Undo.RecordObject(view, "Clean Props and Lock Pure T-Pose");
                view.ClearHeldProps();
                view.ResetBonesToRestPose();
                EditorUtility.SetDirty(view);
                SceneView.RepaintAll();
            }

            EditorGUI.BeginChangeCheck();
            view.Archetype = (CharacterArchetype)EditorGUILayout.EnumPopup("Archetype", view.Archetype);
            view.SkinTint = EditorGUILayout.ColorField("Skin Tint Override", view.SkinTint);
            view.EyeColor = EditorGUILayout.ColorField("Eye Iris Tint Override", view.EyeColor);
            view.EyeTintStrength = EditorGUILayout.Slider("Eye Tint Strength", view.EyeTintStrength, 0f, 1f);
            view.ClothingTint = EditorGUILayout.ColorField("Clothing Tint Override", view.ClothingTint);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(view, "Override Character Tints");
                EditorUtility.SetDirty(view);
                view.ApplyTint();
                SceneView.RepaintAll();
            }
        }
    }
}
