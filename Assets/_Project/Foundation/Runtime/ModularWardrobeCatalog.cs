using System;
using System.Collections.Generic;
using UnityEngine;

namespace WorldFoundation
{
    /// <summary>
    /// Logical AAA Modular Wardrobe Categories (8 Slots).
    /// FullOutfit cleanly overrides Top, Outerwear, and Bottom so full dresses/robes/suits never overlap.
    /// </summary>
    public enum CharacterWardrobeSlot : byte
    {
        Headgear = 0,         // Hats, Caps, Helmets, Hoods
        Hair = 1,             // Hairstyles
        EyewearAndMasks = 2,  // Glasses, Goggles, Face Masks
        Top = 3,              // Base Shirts, T-Shirts, Tank Tops, Blouses
        Outerwear = 4,        // Jackets, Coats, Sweaters, Vests, Hoodies
        Bottom = 5,           // Pants, Shorts, Skirts
        Footwear = 6,         // Shoes, Boots, Sandals, Flats
        FullOutfit = 7        // Dresses, Robes, Gowns, Full Suits
    }

    [Serializable]
    public sealed class WardrobeItemDefinition
    {
        public string ItemId;
        public string DisplayName;
        public CharacterWardrobeSlot Slot;

        [Tooltip("Name of an embedded SkinnedMeshRenderer child inside the character FBX, if built-in.")]
        public string EmbeddedRendererName;

        [Tooltip("Optional custom-designed external Prefab with a SkinnedMeshRenderer sharing the Humanoid skeleton and SK_* BlendShapes.")]
        public GameObject ExternalPrefab;

        [Tooltip("Hide Hair slot when this hat/hood is equipped.")]
        public bool HidesHair;

        [Tooltip("Hide Pants slot when this full-body overshirt/suit is equipped.")]
        public bool HidesPants;

        [Tooltip("Hide Undershirt slot when this closed overshirt/sweater is equipped.")]
        public bool HidesUndershirt;

        [Tooltip("Tuck pants ankles inside tall boots (only true for tall boots, false for low shoes).")]
        public bool TucksPants;

        [Tooltip("Keep lower legs/calves visible (true for shorts, false for full-length pants).")]
        public bool KeepsCalvesVisible;

        [Tooltip("Mark item as hair so HairColorIndex tints it instead of ClothingColor.")]
        public bool UsesHairTint;

        [Tooltip("Hide upper chest skin under this top/overshirt.")]
        public bool CoversChest = true;

        [Tooltip("Hide belly/midriff skin under this top/overshirt (false for crop tops).")]
        public bool CoversBelly = true;

        [Tooltip("Hide feet via SK_Hide_Feet when worn (false for open sandals, flats, socks).")]
        public bool HidesFeet = true;

        [Tooltip("Layer priority (0=Skin, 10=Undershirt, 20=Pants, 30=Overshirt, 40=Shoes, 50=Hair, 60=FaceWear, 70=Hat). Higher layers hide covered parts of lower layers.")]
        public int LayerOrder = 10;

        [Tooltip("64x64 R8 canonical body-space coverage mask baked from geometry for pixel-accurate occlusion of lower layers.")]
        public Texture2D CoverageMask;
    }

    /// <summary>
    /// Dynamic registry of modular wardrobe items across all 7 slots.
    /// Drop new custom items or prefabs here without modifying runtime scripts.
    /// </summary>
    [CreateAssetMenu(fileName = "ModularWardrobeCatalog", menuName = "World Foundation/Modular Wardrobe Catalog")]
    public sealed class ModularWardrobeCatalog : ScriptableObject
    {
        public List<WardrobeItemDefinition> Items = new List<WardrobeItemDefinition>();

        public WardrobeItemDefinition GetItem(CharacterWardrobeSlot slot, int oneBasedIndex)
        {
            if (oneBasedIndex <= 0 || Items == null) return null;
            int match = 0;
            for (int i = 0; i < Items.Count; i++)
            {
                var item = Items[i];
                if (item != null && item.Slot == slot)
                {
                    match++;
                    if (match == oneBasedIndex) return item;
                }
            }
            return null;
        }

        public int GetSlotCount(CharacterWardrobeSlot slot)
        {
            if (Items == null) return 0;
            int count = 0;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i] != null && Items[i].Slot == slot) count++;
            }
            return count;
        }

        public static int GetDefaultLayerOrder(CharacterWardrobeSlot slot)
        {
            return slot switch
            {
                CharacterWardrobeSlot.Top => 10,
                CharacterWardrobeSlot.Bottom => 20,
                CharacterWardrobeSlot.Outerwear => 30,
                CharacterWardrobeSlot.FullOutfit => 35,
                CharacterWardrobeSlot.Footwear => 40,
                CharacterWardrobeSlot.Hair => 50,
                CharacterWardrobeSlot.EyewearAndMasks => 60,
                CharacterWardrobeSlot.Headgear => 70,
                _ => 10
            };
        }
    }
}
