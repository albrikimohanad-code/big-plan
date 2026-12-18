using System;
using UnityEngine;

namespace Core.Data
{
    public enum UniversalActionId : byte
    {
        PebbleOrWhistle = 0,
        ToggleLantern = 1,
        DragAndHideBody = 2,
        BindAndGag = 3,
        SimpleTakedown = 4,
        ShadowOrCrowdBlend = 5,
        Eavesdrop = 6,
        VerbalDistract = 7,
        FirstAidBandage = 8
    }

    [Serializable]
    public struct UniversalActionDef
    {
        public UniversalActionId Id;
        public string DisplayName;
        public float BaseDurationSec;
        public float BaseNoiseRadius;
        public float MaxRange;
        public bool RequiresUnconscious;
        public bool FailsOnArmored;
    }

    [CreateAssetMenu(fileName = "SkillCatalogAsset", menuName = "Core/Data/Skill Catalog Asset")]
    public sealed class SkillCatalogAsset : ScriptableObject
    {
        public const int UniversalActionCount = 9;

        public UniversalActionDef[] Actions;

        public bool TryGetDef(UniversalActionId id, out UniversalActionDef def)
        {
            if (Actions != null)
            {
                for (int i = 0; i < Actions.Length; i++)
                {
                    if (Actions[i].Id == id)
                    {
                        def = Actions[i];
                        return true;
                    }
                }
            }

            def = default(UniversalActionDef);
            return false;
        }

        public void PopulateDefaults()
        {
            Actions = new UniversalActionDef[UniversalActionCount]
            {
                new UniversalActionDef
                {
                    Id = UniversalActionId.PebbleOrWhistle,
                    DisplayName = "Pebble / Whistle",
                    BaseDurationSec = 0.25f,
                    BaseNoiseRadius = 10f,
                    MaxRange = 16f,
                    RequiresUnconscious = false,
                    FailsOnArmored = false
                },
                new UniversalActionDef
                {
                    Id = UniversalActionId.ToggleLantern,
                    DisplayName = "Toggle Lantern",
                    BaseDurationSec = 0.5f,
                    BaseNoiseRadius = 1.5f,
                    MaxRange = 2.2f,
                    RequiresUnconscious = false,
                    FailsOnArmored = false
                },
                new UniversalActionDef
                {
                    Id = UniversalActionId.DragAndHideBody,
                    DisplayName = "Drag & Hide Body",
                    BaseDurationSec = 0.5f,
                    BaseNoiseRadius = 2f,
                    MaxRange = 2f,
                    RequiresUnconscious = true,
                    FailsOnArmored = false
                },
                new UniversalActionDef
                {
                    Id = UniversalActionId.BindAndGag,
                    DisplayName = "Bind & Gag",
                    BaseDurationSec = 3f,
                    BaseNoiseRadius = 1.5f,
                    MaxRange = 2f,
                    RequiresUnconscious = true,
                    FailsOnArmored = false
                },
                new UniversalActionDef
                {
                    Id = UniversalActionId.SimpleTakedown,
                    DisplayName = "Simple Takedown",
                    BaseDurationSec = 2f,
                    BaseNoiseRadius = 3f,
                    MaxRange = 2.2f,
                    RequiresUnconscious = false,
                    FailsOnArmored = true
                },
                new UniversalActionDef
                {
                    Id = UniversalActionId.ShadowOrCrowdBlend,
                    DisplayName = "Shadow / Crowd Blend",
                    BaseDurationSec = 0f,
                    BaseNoiseRadius = 0f,
                    MaxRange = 0f,
                    RequiresUnconscious = false,
                    FailsOnArmored = false
                },
                new UniversalActionDef
                {
                    Id = UniversalActionId.Eavesdrop,
                    DisplayName = "Eavesdrop",
                    BaseDurationSec = 3f,
                    BaseNoiseRadius = 0f,
                    MaxRange = 4f,
                    RequiresUnconscious = false,
                    FailsOnArmored = false
                },
                new UniversalActionDef
                {
                    Id = UniversalActionId.VerbalDistract,
                    DisplayName = "Verbal Distract",
                    BaseDurationSec = 3f,
                    BaseNoiseRadius = 2f,
                    MaxRange = 5f,
                    RequiresUnconscious = false,
                    FailsOnArmored = false
                },
                new UniversalActionDef
                {
                    Id = UniversalActionId.FirstAidBandage,
                    DisplayName = "First-Aid Bandage",
                    BaseDurationSec = 3f,
                    BaseNoiseRadius = 1f,
                    MaxRange = 2.5f,
                    RequiresUnconscious = false,
                    FailsOnArmored = false
                }
            };
        }

        private void OnEnable()
        {
            if (Actions == null || Actions.Length == 0)
            {
                PopulateDefaults();
            }
        }

        public static SkillCatalogAsset CreateRuntimeDefault()
        {
            SkillCatalogAsset asset = CreateInstance<SkillCatalogAsset>();
            asset.hideFlags = HideFlags.DontSave;
            asset.PopulateDefaults();
            return asset;
        }
    }
}
