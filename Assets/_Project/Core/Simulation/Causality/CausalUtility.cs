using System;

namespace Core.Simulation
{
    /// <summary>
    /// Pure causal driver replacing hard-coded clock buckets in UtilityBrain.
    /// Every behavioral shift emerges from physical energy, darkness/safety risk, market demand/scarcity,
    /// unpaid wages, broken tools, recent breaches at job sites, and command directives.
    /// Zero GC, zero Unity dependencies, bit-identical between StepSpan and StepOne.
    /// </summary>
    public static class CausalUtility
    {
        private const float Pi = 3.14159265f;

        /// <summary>
        /// Continuous darkness level [0..1] derived from solar elevation (0 = bright noon, 1 = midnight).
        /// </summary>
        public static float ComputeDarkness(long tick)
        {
            int minOfDay = (int)(tick % 1440L);
            if (minOfDay < 0) minOfDay += 1440;
            // Sun rises near 06:00 (360), peaks at 12:00 (720), sets near 18:00 (1080).
            float elev = MathF.Sin((minOfDay - 360f) * (Pi / 720f));
            return SimMath.Clamp01(0.5f - 0.5f * elev * 1.35f);
        }

        /// <summary>
        /// Street danger level caused by darkness, low stability, and village fear.
        /// </summary>
        public static float ComputeDarkRisk(long tick, in WorldNodeRecord node)
        {
            float dark = ComputeDarkness(tick);
            float instability = SimMath.Clamp01(1f - node.Stability * 0.01f);
            float fear = SimMath.Clamp01(node.RepFear * 0.01f);
            return SimMath.Clamp01(dark * (0.65f + 0.25f * instability + 0.20f * fear));
        }

        /// <summary>
        /// Updates continuous character Energy [0..100] every simulated minute.
        /// Identical logic called in both StepSpan and StepOne for bit-exact determinism.
        /// </summary>
        public static void StepEnergyMinute(ref CharacterRecord ch, ActionId action)
        {
            float delta;
            switch (action)
            {
                case ActionId.Sleep:
                    delta = 0.22f;
                    break;
                case ActionId.Eat:
                case ActionId.Drink:
                    delta = 0.08f;
                    break;
                case ActionId.Socialize:
                case ActionId.Gossip:
                case ActionId.Idle:
                    delta = 0.04f;
                    break;
                case ActionId.Flee:
                    delta = -0.30f;
                    break;
                case ActionId.Work:
                case ActionId.Patrol:
                    delta = -0.11f;
                    break;
                default:
                    delta = -0.06f;
                    break;
            }
            ch.Energy = SimMath.Clamp(ch.Energy + delta, 0f, 100f);
        }

        /// <summary>
        /// Profession-specific economic/civic pull [0.4..2.0] driven by actual stocks, prices, threats, and crowds.
        /// </summary>
        public static float ComputeWorkDemand(in CharacterRecord ch, in WorldNodeRecord node, long tick, float darkRisk, out DecisionReason demandReason)
        {
            demandReason = DecisionReason.RoutineWork;
            ProfessionId prof = (ProfessionId)ch.Profession;

            switch (prof)
            {
                case ProfessionId.Baker:
                {
                    float scarce = SimMath.Clamp01((160f - node.StockBread) / 160f);
                    float pricePull = SimMath.Clamp01((node.PriceBread - 6f) / 14f);
                    float pull = 0.85f + 0.70f * scarce + 0.35f * pricePull;
                    if (scarce > 0.45f) demandReason = DecisionReason.DemandUrgency;
                    return SimMath.Clamp(pull, 0.5f, 1.9f);
                }
                case ProfessionId.Farmer:
                {
                    float scarce = SimMath.Clamp01((200f - node.StockGrain) / 200f);
                    float daylightPull = 1f - darkRisk * 0.65f; // Crops need daylight
                    float pull = 0.55f + 0.75f * daylightPull + 0.55f * scarce;
                    if (scarce > 0.45f) demandReason = DecisionReason.DemandUrgency;
                    return SimMath.Clamp(pull, 0.4f, 1.9f);
                }
                case ProfessionId.Miner:
                {
                    float scarce = SimMath.Clamp01((110f - node.StockOre) / 110f);
                    float pull = 0.90f + 0.65f * scarce;
                    if (scarce > 0.45f) demandReason = DecisionReason.DemandUrgency;
                    return SimMath.Clamp(pull, 0.5f, 1.8f);
                }
                case ProfessionId.Smith:
                {
                    float scarce = SimMath.Clamp01((35f - node.StockTools) / 35f);
                    float pull = 0.85f + 0.75f * scarce;
                    if (scarce > 0.4f) demandReason = DecisionReason.DemandUrgency;
                    return SimMath.Clamp(pull, 0.5f, 1.85f);
                }
                case ProfessionId.Trader:
                {
                    float spread = SimMath.Clamp01((node.PriceBread + node.PriceTools - 20f) / 28f);
                    float pull = 0.75f + 0.55f * (1f - darkRisk) + 0.45f * spread;
                    if (spread > 0.45f) demandReason = DecisionReason.DemandUrgency;
                    return SimMath.Clamp(pull, 0.45f, 1.8f);
                }
                case ProfessionId.Healer:
                {
                    float need = SimMath.Clamp01((70f - node.Stability) / 70f + (30f - node.StockRemedy) / 60f);
                    if (need > 0.35f) demandReason = DecisionReason.HealVillage;
                    return SimMath.Clamp(0.80f + 0.85f * need, 0.5f, 1.85f);
                }
                case ProfessionId.Innkeeper:
                {
                    // Innkeeper works when villagers are tired/social (higher in dusk/evening/dark!).
                    float crowdPull = 0.55f + 0.85f * darkRisk;
                    if (darkRisk > 0.40f) demandReason = DecisionReason.SeekTavernCrowd;
                    return SimMath.Clamp(crowdPull, 0.5f, 1.6f);
                }
                case ProfessionId.Ruler:
                {
                    float pressure = SimMath.Clamp01(node.UnpaidDays * 0.4f + (80f - node.Stability) / 100f + node.PatrolUrgency * 0.005f);
                    if (pressure > 0.35f) demandReason = DecisionReason.GuardRuler;
                    return SimMath.Clamp(0.85f + 0.70f * pressure, 0.5f, 1.75f);
                }
                case ProfessionId.Guard:
                {
                    float urgency = SimMath.Clamp01(node.PatrolUrgency * 0.01f);
                    if (urgency > 0.6f) demandReason = DecisionReason.OrderedPatrol;
                    return SimMath.Clamp(0.85f + 0.70f * urgency + 0.25f * darkRisk, 0.5f, 1.9f);
                }
                case ProfessionId.Outlaw:
                {
                    // Outlaw works under cover of darkness — sleeps in daylight!
                    if (darkRisk > 0.45f) demandReason = DecisionReason.NightOpportunity;
                    return SimMath.Clamp(0.25f + 1.45f * darkRisk, 0.2f, 1.8f);
                }
                default: // Laborer
                    return SimMath.Clamp(0.75f + 0.55f * (1f - darkRisk), 0.45f, 1.45f);
            }
        }

        /// <summary>
        /// Evaluates absence &amp; lateness multipliers from unpaid wages, broken tools, recent job-site crime,
        /// energy exhaustion, hunger/thirst, and financial comfort.
        /// </summary>
        public static void ComputeWorkCausalModifiers(
            in CharacterRecord ch,
            in WorldNodeRecord node,
            long tick,
            float darkRisk,
            out float workMod,
            out float sleepMod,
            out float socialMod,
            out float patrolMod,
            out DecisionReason workReason,
            out DecisionReason sleepReason,
            out DecisionReason skipReason)
        {
            skipReason = DecisionReason.None;
            float fatigue01 = SimMath.Clamp01((100f - ch.Energy) * 0.01f);
            float need = MathF.Max(ch.Hunger, ch.Thirst);
            bool isOutlaw = ch.Profession == (byte)ProfessionId.Outlaw;
            bool isGuard = ch.Profession == (byte)ProfessionId.Guard;
            bool isInnkeeper = ch.Profession == (byte)ProfessionId.Innkeeper;

            // --- Sleep / Stay-home causality ---
            // Exhaustion + darkness danger pull honest villagers home to sleep.
            float safetyStay = isOutlaw ? 0f : (isGuard ? darkRisk * 0.25f : (isInnkeeper ? darkRisk * 0.20f : darkRisk * 1.15f));
            sleepMod = 0.25f + 2.40f * fatigue01 * fatigue01 + safetyStay * (0.65f + 0.70f * (1f - ch.CBase * 0.01f));
            // Outlaws sleep during bright daylight instead.
            if (isOutlaw)
            {
                sleepMod = 0.30f + 2.20f * fatigue01 * fatigue01 + (1f - darkRisk) * 1.85f;
            }
            sleepReason = (fatigue01 >= 0.45f)
                ? DecisionReason.Exhausted
                : (isOutlaw ? DecisionReason.RestedOff : DecisionReason.DarkSafety);

            // --- Work causality (demand, money/food urgency, absence & lateness) ---
            float demand = ComputeWorkDemand(in ch, in node, tick, darkRisk, out workReason);
            float mod = demand;

            // Darkness deters most daytime workers (except Outlaw, Innkeeper, Guard, Baker/Miner partial tolerance).
            if (!isOutlaw && !isInnkeeper && !isGuard)
            {
                float darkTolerance = (ch.Profession == (byte)ProfessionId.Baker || ch.Profession == (byte)ProfessionId.Miner) ? 0.50f : 0.28f;
                mod *= (1f - darkRisk * (1f - darkTolerance));
            }

            // Exhaustion makes workers sleep in or arrive late.
            if (ch.Energy < 22f)
            {
                mod *= 0.22f;
                workReason = DecisionReason.Exhausted;
                skipReason = DecisionReason.Exhausted;
            }
            else if (ch.Energy < 40f)
            {
                mod *= 0.65f;
            }

            // Financial need pushes people to work harder/earlier.
            if (ch.FoodPts == 0 && ch.Coins < 12)
            {
                mod *= 1.38f;
                workReason = DecisionReason.NeedFood;
            }
            else if (ch.Coins < 18)
            {
                mod *= 1.22f;
                workReason = DecisionReason.NeedMoney;
            }
            else if (ch.Coins >= 80 && ch.FoodPts >= 20 && ch.Stress > 45f)
            {
                mod *= 0.72f;
                workReason = DecisionReason.RestedOff;
                skipReason = DecisionReason.RestedOff;
            }

            // Unpaid wages cause real strikes/absences (tempered by Lawfulness Ethics.Y).
            if (node.UnpaidDays >= 2 && ch.Ethics.Y < 0.72f && !isOutlaw)
            {
                mod *= 0.25f;
                workReason = DecisionReason.UnpaidStrike;
                skipReason = DecisionReason.UnpaidStrike;
            }
            else if (node.UnpaidDays == 1 && ch.Ethics.Y < 0.50f && !isOutlaw)
            {
                mod *= 0.65f;
                workReason = DecisionReason.UnpaidStrike;
                skipReason = DecisionReason.UnpaidStrike;
            }

            // Broken tool delays Farmer / Miner until a new tool is stocked/bought.
            if ((ch.Profession == (byte)ProfessionId.Farmer || ch.Profession == (byte)ProfessionId.Miner) && ch.ToolDur == 0)
            {
                mod *= 0.45f;
                workReason = DecisionReason.NoTool;
                skipReason = DecisionReason.NoTool;
            }

            // Recent crime at the worker's own JobSite scares non-guards into staying away.
            if (!isGuard && !isOutlaw && CommandChain.IsZoneRecentlyBreached(in node, ch.JobSite, tick, CommandChain.JobUnsafeTicks))
            {
                if (ch.CBase < 75f || ch.Fear > 20f)
                {
                    mod *= 0.30f;
                    workReason = DecisionReason.JobUnsafe;
                    skipReason = DecisionReason.JobUnsafe;
                }
            }

            // Hunger/thirst delays arrival (character chooses Eat/Drink first).
            if (need >= 60f)
            {
                mod *= 0.72f;
            }

            workMod = SimMath.Clamp(mod, 0.12f, 2.85f);

            // --- Social causality ---
            // Villagers socialize when fed, safe, and not exhausted — peaking during twilight (moderate darkRisk).
            float twilight = 1f - MathF.Abs(darkRisk - 0.45f) * 1.4f;
            socialMod = SimMath.Clamp(0.45f + 1.15f * SimMath.Clamp01(twilight) - 0.4f * fatigue01, 0.20f, 1.85f);

            // --- Patrol causality ---
            // Only guards strongly pursue Patrol, scaled by active directive urgency & obedience!
            if (isGuard)
            {
                float urgency = SimMath.Clamp01(node.PatrolUrgency * 0.01f);
                patrolMod = 2.00f + 2.20f * urgency;
                if (node.UnpaidDays >= 2 && ch.Ethics.Y < 0.5f)
                {
                    patrolMod *= 0.35f;
                }
                if (ch.Energy < 20f)
                {
                    patrolMod *= 0.30f;
                }
            }
            else if (ch.Profession == (byte)ProfessionId.Ruler)
            {
                patrolMod = 0.65f + 0.55f * SimMath.Clamp01(node.PatrolUrgency * 0.01f);
            }
            else
            {
                patrolMod = 0.18f;
            }
        }
    }
}
