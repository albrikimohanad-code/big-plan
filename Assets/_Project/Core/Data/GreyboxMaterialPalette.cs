using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "GreyboxMaterialPalette", menuName = "Core/Data/Greybox Material Palette")]
    public sealed class GreyboxMaterialPalette : ScriptableObject
    {
        [Header("Architecture & Environment")]
        public Material WallCutout;
        public Material Floor;

        [Header("Characters (Shared SRP-Batcher-Safe Materials)")]
        public Material Player;
        public Material Companion;
        public Material GuardUnaware;
        public Material GuardSuspicious;
        public Material GuardAlert;
        public Material GuardLockdown;
        public Material GuardArmored;
        public Material Civilian;
        public Material Unconscious;

        [Header("Stealth & Sensors")]
        public Material ConeNear;
        public Material ConeFar;
        public Material LanternOn;
        public Material LanternOff;
        public Material ShadowZone;
        public Material NoiseMaskZone;
        public Material HidingSpot;
        public Material CoverVolume;
        public Material CrowdZone;

        [Header("Tactical Preview Lines")]
        public Material PreviewGreen;
        public Material PreviewYellow;
        public Material PreviewRed;

        public Material GetGuardStateMaterial(byte alertState, bool isArmored)
        {
            switch (alertState)
            {
                case 1:
                    return GuardSuspicious != null ? GuardSuspicious : GuardUnaware;
                case 2:
                    return GuardAlert != null ? GuardAlert : GuardUnaware;
                case 3:
                    return GuardLockdown != null ? GuardLockdown : GuardAlert;
                default:
                    if (isArmored && GuardArmored != null)
                    {
                        return GuardArmored;
                    }
                    return GuardUnaware;
            }
        }
    }
}
