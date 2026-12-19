using System;

namespace Core.Data
{
    /// <summary>
    /// Layer-2 Specialist Skills (Phase 5) mapped deterministically to character Profession.
    /// Zero GC, pure data catalog with explicit tactical counter-roles against GuardArchetypes.
    /// </summary>
    public enum SpecialistSkillId : byte
    {
        None = 0,
        ArmorPiercingTakedown = 1, // Soldier / Gladiator: neutralizes Armored guards
        RangedShot = 2,            // Hunter / Sniper: long-range LOS shot (16m)
        SnareTrap = 3,             // Hunter / Mechanic: places snare trap on ground
        Pickpocket = 4,            // Thief: lifts coin/clue from unaware target (2.2m)
        DisguiseBluff = 5          // Journalist / Musician: temporary far-cone immunity
    }

    public struct SpecialistSkillDef
    {
        public SpecialistSkillId Id;
        public string DisplayName;
        public float MaxRange;
        public float BaseNoiseRadius;
        public float DurationSec;
        public bool BypassesArmor;
    }

    public static class SpecialistSkillCatalog
    {
        public const int SkillCount = 5;

        public static SpecialistSkillId GetPrimarySkillForProfession(byte profession)
        {
            switch (profession)
            {
                case 0: return SpecialistSkillId.ArmorPiercingTakedown; // Guard
                case 1: return SpecialistSkillId.RangedShot;            // Farmer/Scout
                case 2: return SpecialistSkillId.SnareTrap;             // Smith/Mechanic
                case 3: return SpecialistSkillId.Pickpocket;            // Trader
                case 4: return SpecialistSkillId.DisguiseBluff;         // Ruler
                case 5: return SpecialistSkillId.DisguiseBluff;         // Healer
                case 6: return SpecialistSkillId.DisguiseBluff;         // Baker
                case 7: return SpecialistSkillId.ArmorPiercingTakedown; // Miner
                case 8: return SpecialistSkillId.DisguiseBluff;         // Innkeeper
                case 9: return SpecialistSkillId.RangedShot;            // Laborer
                case 10: return SpecialistSkillId.Pickpocket;           // Outlaw
                default: return SpecialistSkillId.DisguiseBluff;
            }
        }

        public static SpecialistSkillDef GetDef(SpecialistSkillId id)
        {
            switch (id)
            {
                case SpecialistSkillId.ArmorPiercingTakedown:
                    return new SpecialistSkillDef
                    {
                        Id = id,
                        DisplayName = "Armor-Piercing Takedown",
                        MaxRange = 2.4f,
                        BaseNoiseRadius = 4.0f,
                        DurationSec = 1.5f,
                        BypassesArmor = true
                    };
                case SpecialistSkillId.RangedShot:
                    return new SpecialistSkillDef
                    {
                        Id = id,
                        DisplayName = "Ranged Shot",
                        MaxRange = 16.0f,
                        BaseNoiseRadius = 6.0f,
                        DurationSec = 0.6f,
                        BypassesArmor = true
                    };
                case SpecialistSkillId.SnareTrap:
                    return new SpecialistSkillDef
                    {
                        Id = id,
                        DisplayName = "Snare Trap",
                        MaxRange = 2.5f,
                        BaseNoiseRadius = 2.0f,
                        DurationSec = 1.2f,
                        BypassesArmor = true
                    };
                case SpecialistSkillId.Pickpocket:
                    return new SpecialistSkillDef
                    {
                        Id = id,
                        DisplayName = "Pickpocket",
                        MaxRange = 2.2f,
                        BaseNoiseRadius = 0.5f,
                        DurationSec = 1.0f,
                        BypassesArmor = false
                    };
                case SpecialistSkillId.DisguiseBluff:
                    return new SpecialistSkillDef
                    {
                        Id = id,
                        DisplayName = "Disguise Bluff",
                        MaxRange = 0f,
                        BaseNoiseRadius = 0f,
                        DurationSec = 10.0f,
                        BypassesArmor = false
                    };
                default:
                    return default(SpecialistSkillDef);
            }
        }
    }
}
