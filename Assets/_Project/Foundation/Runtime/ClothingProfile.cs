using System;
using UnityEngine;

namespace WorldFoundation
{
    [CreateAssetMenu(menuName="World Foundation/Clothing Profile", fileName="NewClothingProfile")]
    public sealed class ClothingProfile : ScriptableObject
    {
        [Tooltip("Display name of this garment or outfit.")]
        public string ItemName = "Standard Garment";

        [TextArea(2, 4)]
        [Tooltip("Narrative description and visual lore for this clothing item.")]
        public string Description = "Common woven cloth suitable for moderate climates.";

        [Range(0f, 2f)]
        [Tooltip("Thermal insulation multiplier against cold weather. Standard clothing is ~0.7, heavy arctic gear is 1.5 - 2.0.")]
        public double Insulation = 0.7;

        [Range(0f, 1f)]
        [Tooltip("Resistance to moisture and rain saturation. Standard clothing is ~0.3, treated oilskin or raingear is 0.8 - 1.0.")]
        public double Waterproofing = 0.3;

        [Tooltip("Visual fabric color tint for in-game presentation.")]
        public Color ClothingTint = new Color(0.65f, 0.55f, 0.45f);

        void OnValidate()
        {
            Insulation = Math.Max(0.0, Math.Min(2.0, Insulation));
            Waterproofing = Math.Max(0.0, Math.Min(1.0, Waterproofing));
            if (string.IsNullOrWhiteSpace(ItemName)) ItemName = name;
        }

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(ItemName)) return "Clothing ItemName is required.";
            if (!SurvivorTraits.Range(Insulation, 0, 2)) return "Insulation must be between 0 and 2.";
            if (!SurvivorTraits.Range(Waterproofing, 0, 1)) return "Waterproofing must be between 0 and 1.";
            return null;
        }
    }
}
