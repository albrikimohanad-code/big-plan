using System;

namespace WorldFoundation
{
    /// <summary>
    /// Flags for programmatic sub-mesh masking to achieve 100% zero-clipping when wearing clothing.
    /// </summary>
    [Flags]
    public enum BodySubmeshMask : byte
    {
        None = 0,
        HideTorso = 1 << 0,
        HideArms = 1 << 1,
        HideLegs = 1 << 2,
        HideFeet = 1 << 3,
        HideHands = 1 << 4
    }

    /// <summary>
    /// Selects the active modular outfit set without altering skin or eye materials.
    /// </summary>
    public enum CharacterOutfitStyle : byte
    {
        None = 0,
        Common = 1,
        Luxury = 2
    }

    /// <summary>
    /// Compact, blittable DNA representation defining pure morphological and style attributes.
    /// 25-byte value struct suitable for high-density simulation (thousands of NPCs)
    /// without any GC pressure or heap allocations.
    /// Stored as pure abstract numbers (0..255, neutral Basis = 128) and mapped to BlendShapes
    /// and uniform bone proportions in O(1).
    /// </summary>
    [Serializable]
    public struct CharacterDNA
    {
        // --- Morphological Proportions (0 .. 255 normalized; 128 = Basis Neutral) ---
        public byte OverallScale;    // 0 = 0.8x (short), 128 = 1.024x (~1.80m), 255 = 1.25x (tall)
        public byte HeadScale;       // Uniform head size
        public byte JawWidth;        // SK_Jaw_{Plus,Minus}: jaw & cheeks fullness
        public byte NeckThickness;   // SK_NeckThick_{Plus,Minus}: neck girth
        public byte NeckLength;      // SK_NeckLength_{Plus,Minus}: neck height
        public byte ShoulderWidth;   // SK_ShoulderWidth_{Plus,Minus}: shoulder span
        public byte ChestGirth;      // SK_Chest_{Plus,Minus}: chest/ribs fullness
        public byte BreastSize;      // SK_Breasts_Plus: chest/pecs protrusion (0% at <= 128)
        public byte BreastLift;      // SK_BreastLift_{Plus,Minus}: breast vertical lift (DNA v4)
        public byte BreastSpacing;   // SK_BreastSpacing_{Plus,Minus}: breast horizontal spacing (DNA v4)
        public byte WaistGirth;      // SK_Waist_{Plus,Minus}: waist taper/girth
        public byte BellyFullness;   // SK_Belly_{Plus,Minus}: belly protrusion
        public byte PelvisWidth;     // SK_Pelvis_{Plus,Minus}: hips/pelvis width
        public byte ButtocksSize;    // SK_Buttocks_{Plus,Minus}: glutes/buttocks volume (DNA v4)
        public byte Gender;          // SK_Gender_Female: 0 = Male, 255 = Female (DNA v4)
        public byte Muscularity;     // SK_Muscle_{Plus,Minus}: holistic full-body musculature (DNA Pro v1)
        public byte BodyWeight;      // SK_Weight_{Plus,Minus}: holistic full-body fat/mass (DNA Pro v1)
        public byte ArmThickness;    // SK_ArmMuscle_{Plus,Minus}: upper arm & forearm musculature
        public byte ArmLength;       // SK_ArmLength_{Plus,Minus}: arm reach
        public byte WristThickness;  // Uniform hand/wrist scale
        public byte LegThickness;    // SK_LegMuscle_{Plus,Minus}: thigh & calf musculature
        public byte LegLength;       // SK_LegLength_{Plus,Minus}: leg length (feet pinned at Z=0)
        public byte FootScale;       // Uniform foot scale

        // --- Posture & Legacy Animation Offsets (Reserved in Pure T-Pose) ---
        public byte ArmAbduction;    // Reserved for future Mecanim posture flare
        public byte SpineSlouch;     // Reserved for future Mecanim slouch lean
        public byte StanceWidth;     // Reserved for future Mecanim leg stance

        // --- 360-degree Facial DNA v3 (0 = minimum, 128 = neutral Basis, 255 = maximum) ---
        public byte ChinLength;      // SK_ChinLength_{Plus,Minus}: chin height & prominence
        public byte Cheekbones;      // SK_Cheekbones_{Plus,Minus}: zygomatic fullness
        public byte NoseWidth;       // SK_NoseWidth_{Plus,Minus}: bridge & nostril width
        public byte NoseLength;      // SK_NoseLength_{Plus,Minus}: vertical nose length
        public byte EyeSize;         // SK_EyeSize_{Plus,Minus}: eye scale
        public byte EyeTilt;         // SK_EyeTilt_{Plus,Minus}: outer corner tilt
        public byte BrowHeight;      // SK_BrowHeight_{Plus,Minus}: eyebrow elevation
        public byte MouthWidth;      // SK_MouthWidth_{Plus,Minus}: horizontal lip span
        public byte EarSize;         // SK_EarSize_{Plus,Minus}: ear scale

        // --- Independent Style / Tint Indices & Dynamic 8-Slot AAA Wardrobe (0 = Native/None) ---
        public byte SkinToneIndex;           // Palette tone for skin only (0 = Native, 1..7 = Tints)
        public byte ClothingColor;           // Palette tone for active outfit only (0 = Native, 1..7 = Tints)
        public BodySubmeshMask SubmeshMask;  // Programmatic submesh/foot hiding flags
        public byte EyeColorIndex;           // Palette tone for iris only (0 = Native, 1..7 = Tints)
        public CharacterOutfitStyle OutfitStyle; // Legacy preset selector
        public byte HairColorIndex;          // Palette tone for hair/brows/lashes (0 = Native, 1..7 = Tints)
        public byte HatIndex;                // Slot 0: Headgear - Hats/Caps/Helmets (0 = None, 1..N)
        public byte HairIndex;               // Slot 1: Hair - Hairstyles (0 = Bald, 1..N)
        public byte FaceWearIndex;           // Slot 2: EyewearAndMasks - Glasses/Masks (0 = None, 1..N)
        public byte UndershirtIndex;         // Slot 3: Top - Base Shirts/T-Shirts/Blouses (0 = None, 1..N)
        public byte OvershirtIndex;          // Slot 4: Outerwear - Jackets/Coats/Sweaters (0 = None, 1..N)
        public byte PantsIndex;              // Slot 5: Bottom - Pants/Shorts/Skirts (0 = None, 1..N)
        public byte ShoesIndex;              // Slot 6: Footwear - Shoes/Boots/Sandals (0 = Barefoot, 1..N)
        public byte FullOutfitIndex;         // Slot 7: FullOutfit - Dresses/Robes/Full Suits (0 = None, 1..N)

        // --- Mapping Helpers (O(1) Zero-GC) ---

        public static float ByteToRange(byte val, float min, float max)
        {
            return min + (val / 255.0f) * (max - min);
        }

        /// <summary>
        /// Maps a 0..255 DNA byte centered around neutral Basis (128) to two opposing
        /// [0..100] BlendShape weights with strictly zero heap allocations.
        /// </summary>
        public static void GetBipolarWeights(byte value, out float minusWeight, out float plusWeight)
        {
            if (value == 128)
            {
                minusWeight = 0f;
                plusWeight = 0f;
            }
            else if (value > 128)
            {
                minusWeight = 0f;
                plusWeight = ((value - 128) / 127.0f) * 100.0f;
            }
            else
            {
                plusWeight = 0f;
                minusWeight = ((128 - value) / 128.0f) * 100.0f;
            }
        }

        /// <summary>
        /// Maps values above neutral Basis (128) to a unipolar [0..100] BlendShape weight.
        /// Values &lt;= 128 evaluate to 0f so standard male presets stay clean.
        /// </summary>
        public static float GetUnipolarAboveNeutral(byte value)
        {
            if (value <= 128) return 0f;
            return ((value - 128) / 127.0f) * 100.0f;
        }

        public float GetHeightMultiplier()
        {
            return ByteToRange(OverallScale, 0.80f, 1.25f);
        }

        public float GetHeadScaleMultiplier()
        {
            return ByteToRange(HeadScale, 0.85f, 1.25f);
        }

        public float GetHandScaleMultiplier()
        {
            return ByteToRange(WristThickness, 0.80f, 1.35f);
        }

        public float GetFootScaleMultiplier()
        {
            return ByteToRange(FootScale, 0.85f, 1.25f);
        }

        public float GetArmAbductionAngle()
        {
            // Base abduction angle from DNA (0 to 22 degrees) + dynamic belly offset
            float baseAngle = ByteToRange(ArmAbduction, 0f, 15f);
            float bellyFactor = (BellyFullness / 255.0f) * 12.0f;
            float chestFactor = (ChestGirth / 255.0f) * 6.0f;
            return baseAngle + bellyFactor + chestFactor;
        }

        public float GetSpineSlouchAngle()
        {
            // Pitch angle in degrees (-8 deg backward lean to +18 deg slouch)
            return ByteToRange(SpineSlouch, -6f, 18f);
        }

        public float GetStanceSpreadAngle()
        {
            // Roll angle in degrees for thighs (0 to 12 degrees)
            float baseStance = ByteToRange(StanceWidth, 0f, 8f);
            float pelvisFactor = (PelvisWidth / 255.0f) * 6f;
            return baseStance + pelvisFactor;
        }

        public float GetLocomotionSpeedMultiplier()
        {
            // Taller legs cover more ground per stride -> scale walk/sprint speed to eliminate foot sliding
            float legFactor = ByteToRange(LegLength, 0.85f, 1.20f);
            float heightFactor = GetHeightMultiplier();
            return (legFactor * 0.6f + heightFactor * 0.4f);
        }

        // --- Canonical Presets ---

        /// <summary>
        /// Exact neutral Basis preset: all morphological bytes at 128 (0% BlendShape weights, 1.0x proportions),
        /// native 4K textures (index 0) and Luxury outfit.
        /// </summary>
        public static CharacterDNA Neutral => new CharacterDNA
        {
            OverallScale = 128,
            HeadScale = 128,
            JawWidth = 128,
            NeckThickness = 128,
            NeckLength = 128,
            ShoulderWidth = 128,
            ChestGirth = 128,
            BreastSize = 128,
            BreastLift = 128,
            BreastSpacing = 128,
            WaistGirth = 128,
            BellyFullness = 128,
            PelvisWidth = 128,
            ButtocksSize = 128,
            Gender = 0,
            Muscularity = 128,
            BodyWeight = 128,
            ArmThickness = 128,
            ArmLength = 128,
            WristThickness = 128,
            LegThickness = 128,
            LegLength = 128,
            FootScale = 128,
            ArmAbduction = 128,
            SpineSlouch = 128,
            StanceWidth = 128,
            ChinLength = 128,
            Cheekbones = 128,
            NoseWidth = 128,
            NoseLength = 128,
            EyeSize = 128,
            EyeTilt = 128,
            BrowHeight = 128,
            MouthWidth = 128,
            EarSize = 128,
            SkinToneIndex = 0,
            ClothingColor = 0,
            SubmeshMask = BodySubmeshMask.None,
            EyeColorIndex = 0,
            OutfitStyle = CharacterOutfitStyle.Luxury,
            HairColorIndex = 0,
            HatIndex = 0,
            HairIndex = 1,
            FaceWearIndex = 0,
            UndershirtIndex = 1,
            OvershirtIndex = 0,
            PantsIndex = 1,
            ShoesIndex = 1
        };

        /// <summary>
        /// Player preset: Tall, athletic, broad shoulders, narrow waist, native 4K Luxury outfit.
        /// </summary>
        public static CharacterDNA DefaultPlayer => new CharacterDNA
        {
            OverallScale = 140,    // ~1.047x multiplier (~1.845m)
            HeadScale = 128,
            JawWidth = 145,
            NeckThickness = 140,
            NeckLength = 130,
            ShoulderWidth = 165,   // Broad warrior shoulders
            ChestGirth = 155,      // Athletic chest
            BreastSize = 90,       // <= 128 -> 0% SK_Breasts_Plus
            BreastLift = 128,
            BreastSpacing = 128,
            WaistGirth = 115,      // V-taper waist
            BellyFullness = 80,    // Lean athletic belly
            PelvisWidth = 125,
            ButtocksSize = 128,
            Gender = 0,
            Muscularity = 155,
            BodyWeight = 115,
            ArmThickness = 160,    // Muscular arms
            ArmLength = 135,
            WristThickness = 135,
            LegThickness = 150,    // Strong athletic legs
            LegLength = 135,
            FootScale = 130,
            ArmAbduction = 110,
            SpineSlouch = 110,
            StanceWidth = 140,
            ChinLength = 138,
            Cheekbones = 145,
            NoseWidth = 128,
            NoseLength = 132,
            EyeSize = 128,
            EyeTilt = 132,
            BrowHeight = 120,
            MouthWidth = 130,
            EarSize = 128,
            SkinToneIndex = 0,     // Preserve native skin texture
            ClothingColor = 0,     // Preserve native luxury cloth texture
            SubmeshMask = BodySubmeshMask.None,
            EyeColorIndex = 0,     // Preserve native iris texture
            OutfitStyle = CharacterOutfitStyle.Luxury,
            HairColorIndex = 0,
            HatIndex = 0,
            HairIndex = 1,         // Short Messy Hair
            FaceWearIndex = 0,
            UndershirtIndex = 1,   // Tucked T-Shirt
            OvershirtIndex = 1,    // Fisherman Sweater / Vest
            PantsIndex = 1,        // Harem Pants
            ShoesIndex = 1         // Ankle Boots
        };

        /// <summary>
        /// Village NPC (Alden) preset: Sturdy, round artisan potbelly, wider hips, native 4K Common outfit with shoes.
        /// </summary>
        public static CharacterDNA DefaultNPC => new CharacterDNA
        {
            OverallScale = 115,    // ~1.003x multiplier (~1.766m)
            HeadScale = 138,       // Slightly larger head
            JawWidth = 155,       // Round village face
            NeckThickness = 140,
            NeckLength = 120,
            ShoulderWidth = 125,
            ChestGirth = 135,
            BreastSize = 110,      // <= 128 -> 0% SK_Breasts_Plus
            BreastLift = 128,
            BreastSpacing = 128,
            WaistGirth = 155,      // Wider waist
            BellyFullness = 180,   // Round craftsman potbelly
            PelvisWidth = 145,     // Sturdy artisan hips
            ButtocksSize = 135,
            Gender = 0,
            Muscularity = 135,
            BodyWeight = 150,
            ArmThickness = 130,
            ArmLength = 125,
            WristThickness = 140,  // Sturdy blacksmith/artisan wrists
            LegThickness = 135,
            LegLength = 120,
            FootScale = 135,
            ArmAbduction = 175,
            SpineSlouch = 150,
            StanceWidth = 130,
            ChinLength = 125,
            Cheekbones = 135,
            NoseWidth = 140,
            NoseLength = 128,
            EyeSize = 125,
            EyeTilt = 126,
            BrowHeight = 130,
            MouthWidth = 128,
            EarSize = 132,
            SkinToneIndex = 0,     // Preserve native skin texture
            ClothingColor = 0,     // Preserve native common cloth texture
            SubmeshMask = BodySubmeshMask.HideFeet,
            EyeColorIndex = 0,     // Preserve native iris texture
            OutfitStyle = CharacterOutfitStyle.Common,
            HairColorIndex = 2,
            HatIndex = 1,          // Newsboy Cap
            HairIndex = 1,
            FaceWearIndex = 0,
            UndershirtIndex = 1,   // Tucked T-Shirt
            OvershirtIndex = 0,
            PantsIndex = 1,        // Wool Pants
            ShoesIndex = 1         // Ankle Boots
        };

        /// <summary>
        /// Generates a randomized but biologically coherent DNA profile from an integer seed.
        /// Zero allocations.
        /// </summary>
        public static CharacterDNA GenerateRandom(int seed)
            => GenerateRandom(seed, 1, 1, 1, 1, 1, 1, 1);

        /// <summary>
        /// Generates a randomized DNA profile across arbitrary dynamic catalog slot counts (up to 255 per slot).
        /// </summary>
        public static CharacterDNA GenerateRandom(
            int seed,
            int hatCount,
            int hairCount,
            int faceWearCount,
            int undershirtCount,
            int overshirtCount,
            int pantsCount,
            int shoesCount)
        {
            var rng = new System.Random(seed);
            byte b(int min, int max) => (byte)rng.Next(min, max + 1);

            var dna = new CharacterDNA();
            dna.OverallScale = b(90, 170);
            dna.HeadScale = b(110, 145);
            dna.JawWidth = b(100, 160);
            dna.NeckThickness = b(110, 150);
            dna.NeckLength = b(115, 140);
            dna.ShoulderWidth = b(100, 170);
            dna.ChestGirth = b(100, 170);
            dna.BreastSize = b(70, 160);
            dna.BreastLift = b(95, 160);
            dna.BreastSpacing = b(95, 160);
            dna.WaistGirth = b(90, 170);
            dna.BellyFullness = b(60, 200);
            dna.PelvisWidth = b(100, 160);
            dna.ButtocksSize = b(90, 170);
            dna.Gender = (byte)((rng.Next(0, 2) == 0) ? 0 : rng.Next(120, 256));
            dna.Muscularity = b(90, 175);
            dna.BodyWeight = b(90, 175);
            dna.ArmThickness = b(100, 170);
            dna.ArmLength = b(110, 145);
            dna.WristThickness = b(110, 145);
            dna.LegThickness = b(100, 170);
            dna.LegLength = b(110, 145);
            dna.FootScale = b(115, 140);

            // Procedural posture correlates with body mass
            int mass = (dna.BellyFullness + dna.ChestGirth + dna.WaistGirth) / 3;
            dna.ArmAbduction = (byte)Math.Clamp(100 + (mass * 80) / 255, 90, 210);
            dna.SpineSlouch = b(100, 160);
            dna.StanceWidth = b(110, 150);

            dna.ChinLength = b(90, 165);
            dna.Cheekbones = b(90, 165);
            dna.NoseWidth = b(90, 165);
            dna.NoseLength = b(90, 165);
            dna.EyeSize = b(100, 155);
            dna.EyeTilt = b(95, 160);
            dna.BrowHeight = b(95, 160);
            dna.MouthWidth = b(95, 160);
            dna.EarSize = b(100, 155);

            dna.SkinToneIndex = (byte)rng.Next(0, 8);
            dna.EyeColorIndex = (byte)rng.Next(0, 8);
            dna.ClothingColor = (byte)rng.Next(0, 8);
            dna.HairColorIndex = (byte)rng.Next(0, 8);
            dna.OutfitStyle = (rng.Next(0, 2) == 0) ? CharacterOutfitStyle.Common : CharacterOutfitStyle.Luxury;
            dna.HatIndex = (byte)(hatCount > 0 && rng.Next(0, 3) == 0 ? rng.Next(1, Math.Min(255, hatCount) + 1) : 0);
            dna.HairIndex = (byte)(hairCount > 0 ? rng.Next(1, Math.Min(255, hairCount) + 1) : 0);
            dna.FaceWearIndex = (byte)(faceWearCount > 0 && rng.Next(0, 4) == 0 ? rng.Next(1, Math.Min(255, faceWearCount) + 1) : 0);
            dna.UndershirtIndex = (byte)(undershirtCount > 0 ? rng.Next(1, Math.Min(255, undershirtCount) + 1) : 0);
            dna.OvershirtIndex = (byte)(overshirtCount > 0 && rng.Next(0, 4) != 0 ? rng.Next(1, Math.Min(255, overshirtCount) + 1) : 0);
            dna.PantsIndex = (byte)(pantsCount > 0 ? rng.Next(1, Math.Min(255, pantsCount) + 1) : 0);
            dna.ShoesIndex = (byte)(shoesCount > 0 ? rng.Next(1, Math.Min(255, shoesCount) + 1) : 0);
            dna.FullOutfitIndex = 0;
            dna.SubmeshMask = dna.ShoesIndex > 0 ? BodySubmeshMask.HideFeet : BodySubmeshMask.None;

            return dna;
        }
    }
}
