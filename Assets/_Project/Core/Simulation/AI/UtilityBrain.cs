using System;
using System.Runtime.CompilerServices;

namespace Core.Simulation
{
    /// <summary>
    /// Single source of truth for action utility scoring and causal decision selection.
    /// Zero duplicated formulas: Score() and Decide() both evaluate the exact same ScoreSingle() math
    /// with a compact DecisionContext struct passed by readonly ref for maximum throughput.
    /// </summary>
    public static class UtilityBrain
    {
        private readonly struct DecisionContext
        {
            public readonly float Hunger01;
            public readonly float Thirst01;
            public readonly float HungerSq;
            public readonly float ThirstSq;
            public readonly float Fear01;
            public readonly float FearSq;
            public readonly float Stress01;
            public readonly float Need;
            public readonly float FSurv01;
            public readonly float CEff;
            public readonly float GFearBase;
            public readonly float GFearSurv;
            public readonly float Supply01;
            public readonly float Stability01;
            public readonly float DarkRisk;
            public readonly float WorkMod;
            public readonly float SleepMod;
            public readonly float SocialMod;
            public readonly float PatrolMod;
            public readonly float EatAffordMod;
            public readonly float HustleNeedMod;
            public readonly float MealTimeMod;
            public readonly bool SoftFloor;
            public readonly float EscapeFactor;

            public DecisionContext(
                in CharacterRecord c,
                in WorldNodeRecord n,
                in SimConfig k,
                float darkRisk,
                float workMod,
                float sleepMod,
                float socialMod,
                float patrolMod)
            {
                Hunger01 = SimMath.Clamp01(c.Hunger * 0.01f);
                Thirst01 = SimMath.Clamp01(c.Thirst * 0.01f);
                HungerSq = Hunger01 * Hunger01;
                ThirstSq = Thirst01 * Thirst01;
                Fear01 = SimMath.Clamp01(c.Fear * 0.01f);
                FearSq = Fear01 * Fear01;
                Stress01 = SimMath.Clamp01(c.Stress * 0.01f);
                Need = MathF.Max(c.Hunger, c.Thirst);
                FSurv01 = SimMath.Clamp01(SimMath.Pow25(Need * 0.01f));
                CEff = PsycheMath.EffectiveCourage(in c, 0f, in k);
                GFearBase = CEff * 0.01f;
                GFearSurv = MathF.Max(GFearBase, FSurv01);
                Supply01 = SimMath.Clamp01(n.P2 * 0.01f);
                Stability01 = SimMath.Clamp01(n.Stability * 0.01f);
                DarkRisk = darkRisk;
                WorkMod = workMod;
                SleepMod = sleepMod;
                SocialMod = socialMod;
                PatrolMod = patrolMod;
                bool brokeNoFood = (c.FoodPts == 0 && c.Coins < 10);
                EatAffordMod = brokeNoFood ? 0.35f : 1.0f;
                HustleNeedMod = brokeNoFood ? 1.40f : 1.0f;
                MealTimeMod = Need >= 55f ? 1.28f : 0.72f;
                SoftFloor = Need >= k.SurvivalSoftFloor;
                EscapeFactor = 1f - FSurv01;
            }
        }

        public static bool IsSurvival(ActionId a)
        {
            return a >= ActionId.Eat && a <= ActionId.StealFood;
        }

        public static float Score(ActionId a, in CharacterRecord c, in WorldNodeRecord n, in SimConfig k, long tick = 0L)
        {
            float darkRisk = CausalUtility.ComputeDarkRisk(tick, in n);
            CausalUtility.ComputeWorkCausalModifiers(
                in c, in n, tick, darkRisk,
                out float workMod,
                out float sleepMod,
                out float socialMod,
                out float patrolMod,
                out _,
                out _,
                out _);
            DecisionContext ctx = new DecisionContext(in c, in n, in k, darkRisk, workMod, sleepMod, socialMod, patrolMod);
            return ScoreSingle(a, in c, in ctx);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float ScoreSingle(ActionId a, in CharacterRecord c, in DecisionContext ctx)
        {
            float pMod;
            float u;

            switch (a)
            {
                case ActionId.Idle:
                    u = 10f * (0.5f + 0.5f * (1f - ctx.Fear01)) * ctx.GFearBase;
                    return u > 0f ? u : 0f;

                case ActionId.Work:
                    pMod = 1f + 0.25f * c.Ethics.Y;
                    if (pMod < 0.1f) pMod = 0.1f;
                    u = 62f * ((1f - 0.35f * ctx.Hunger01) * (1f - 0.35f * ctx.Thirst01) * (0.50f + 0.50f * ctx.Stability01)) * pMod * ctx.GFearBase * ctx.WorkMod;
                    return u > 0f ? u : 0f;

                case ActionId.Eat:
                    u = 85f * ((0.05f + 0.95f * ctx.HungerSq) * (0.4f + 0.6f * ctx.Supply01)) * ctx.GFearSurv * ctx.MealTimeMod * ctx.EatAffordMod;
                    return u > 0f ? u : 0f;

                case ActionId.Drink:
                    u = 90f * (0.05f + 0.95f * ctx.ThirstSq) * ctx.GFearSurv * ctx.MealTimeMod;
                    return u > 0f ? u : 0f;

                case ActionId.Forage:
                    pMod = 1f + 0.1f * c.Ethics.W;
                    if (pMod < 0.1f) pMod = 0.1f;
                    u = 70f * (0.05f + 0.95f * MathF.Max(ctx.Hunger01, ctx.Thirst01)) * pMod * ctx.GFearSurv * ctx.MealTimeMod * ctx.HustleNeedMod * (ctx.Need >= 55f ? 1.0f : 0.42f);
                    return u > 0f ? u : 0f;

                case ActionId.StealFood:
                    if (c.Ethics.X >= 0.85f && ctx.Need < 95f) return 0f;
                    pMod = SimMath.Clamp(0.8f - 0.5f * c.Ethics.Y - 0.4f * c.Ethics.Z, 0.15f, 1.5f);
                    u = 55f * (0.05f + 0.95f * ctx.HungerSq) * pMod * ctx.GFearSurv * ctx.HustleNeedMod * (0.8f + 0.7f * ctx.DarkRisk);
                    return u > 0f ? u : 0f;

                case ActionId.Sleep:
                    u = 34f * (0.35f + 0.65f * ctx.Stress01) * ctx.GFearBase * ctx.SleepMod;
                    return u > 0f ? u : 0f;

                case ActionId.Socialize:
                    pMod = 1f + 0.3f * c.Ethics.W + 0.2f * c.Ethics.X;
                    if (pMod < 0.1f) pMod = 0.1f;
                    u = 30f * ((1f - 0.5f * ctx.Fear01) * (0.5f + 0.5f * ctx.Stability01)) * pMod * ctx.GFearBase * ctx.SocialMod;
                    return u > 0f ? u : 0f;

                case ActionId.Gossip:
                    pMod = 1f - 0.25f * c.Ethics.Z;
                    if (pMod < 0.1f) pMod = 0.1f;
                    u = 24f * (0.3f + 0.7f * (1f - ctx.Fear01)) * pMod * ctx.GFearBase * (ctx.SocialMod * 0.95f);
                    return u > 0f ? u : 0f;

                case ActionId.Patrol:
                    pMod = 1f + 0.3f * c.Ethics.Y;
                    if (pMod < 0.1f) pMod = 0.1f;
                    u = 32f * (0.45f + 0.55f * (1f - ctx.Stability01)) * pMod * ctx.GFearBase * ctx.PatrolMod;
                    return u > 0f ? u : 0f;

                case ActionId.PursueGoal:
                {
                    pMod = 1f + 0.15f * c.Ethics.Z;
                    if (pMod < 0.1f) pMod = 0.1f;
                    float goalTimeMod = (c.Profession == (byte)ProfessionId.Outlaw)
                        ? (0.55f + 1.30f * ctx.DarkRisk)
                        : (0.75f + 0.55f * (1f - ctx.DarkRisk));
                    u = 22f * (0.5f + 0.5f * (1f - ctx.Stress01)) * pMod * ctx.GFearBase * goalTimeMod;
                    return u > 0f ? u : 0f;
                }

                case ActionId.Hide:
                    u = 60f * (0.02f + 0.98f * ctx.FearSq);
                    if (ctx.SoftFloor) u *= ctx.EscapeFactor;
                    return u > 0f ? u : 0f;

                case ActionId.Flee:
                    u = 65f * (0.02f + 0.98f * ctx.FearSq * (0.6f + 0.4f * (1f - ctx.CEff * 0.01f)));
                    if (ctx.SoftFloor) u *= ctx.EscapeFactor;
                    return u > 0f ? u : 0f;

                default:
                    return 0f;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void EvalCandidate(
            ActionId a,
            in CharacterRecord c,
            in DecisionContext ctx,
            ulong rngBase,
            long tickBase,
            ref float bestU,
            ref ActionId bestAction)
        {
            float u = ScoreSingle(a, in c, in ctx);
            if (u > 0f) u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + (int)a) * 0.04f - 0.02f);
            if (u > bestU)
            {
                bestU = u;
                bestAction = a;
            }
        }

        public static ActionId Decide(in CharacterRecord c, in WorldNodeRecord n, in SimConfig k, ulong seed, long tick, out float bestU, out DecisionReason bestReason)
        {
            float need = MathF.Max(c.Hunger, c.Thirst);
            bool hardSurvival = need >= k.SurvivalHardFloor;
            float darkRisk = CausalUtility.ComputeDarkRisk(tick, in n);

            ulong rngBase = seed
                ^ (unchecked((ulong)c.CharacterId) * 0x9E3779B97F4A7C15UL)
                ^ unchecked((ulong)DetRng.ChDecide);
            long tickBase = tick * 16L;

            ActionId bestAction = hardSurvival ? ActionId.Eat : ActionId.Idle;
            bestU = -1f;

            if (hardSurvival)
            {
                DecisionContext ctx = new DecisionContext(in c, in n, in k, darkRisk, 1f, 1f, 1f, 1f);
                EvalCandidate(ActionId.Eat, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Drink, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Forage, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.StealFood, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                bestReason = (bestAction == ActionId.Eat) ? DecisionReason.HungryDelay
                    : (bestAction == ActionId.Drink) ? DecisionReason.ThirstyDelay
                    : DecisionReason.NeedFood;
            }
            else
            {
                CausalUtility.ComputeWorkCausalModifiers(
                    in c, in n, tick, darkRisk,
                    out float workMod,
                    out float sleepMod,
                    out float socialMod,
                    out float patrolMod,
                    out DecisionReason workReason,
                    out DecisionReason sleepReason,
                    out DecisionReason skipReason);

                DecisionContext ctx = new DecisionContext(in c, in n, in k, darkRisk, workMod, sleepMod, socialMod, patrolMod);
                EvalCandidate(ActionId.Idle, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Work, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Eat, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Drink, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Forage, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.StealFood, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Sleep, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Socialize, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Gossip, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Patrol, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.PursueGoal, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Hide, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);
                EvalCandidate(ActionId.Flee, in c, in ctx, rngBase, tickBase, ref bestU, ref bestAction);

                bestReason = ResolveReason(bestAction, in c, in n, darkRisk, workReason, sleepReason);
                if (skipReason != DecisionReason.None && (bestAction == ActionId.Idle || bestAction == ActionId.Socialize || bestAction == ActionId.Gossip))
                {
                    bestReason = skipReason;
                }
            }

            if (bestU < 0f) bestU = 0f;
            return bestAction;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static DecisionReason ResolveReason(ActionId a, in CharacterRecord c, in WorldNodeRecord n, float darkRisk, DecisionReason workReason, DecisionReason sleepReason)
        {
            switch (a)
            {
                case ActionId.Work: return workReason;
                case ActionId.Eat: return DecisionReason.HungryDelay;
                case ActionId.Drink: return DecisionReason.ThirstyDelay;
                case ActionId.Forage: return DecisionReason.NeedFood;
                case ActionId.StealFood: return darkRisk >= 0.5f ? DecisionReason.NightOpportunity : DecisionReason.NeedFood;
                case ActionId.Sleep: return sleepReason;
                case ActionId.Socialize: return DecisionReason.SocialBond;
                case ActionId.Gossip: return DecisionReason.GossipRumor;
                case ActionId.Patrol:
                    return (n.PatrolIssuerId < 0)
                        ? DecisionReason.VacuumDrift
                        : ((n.UnpaidDays >= 2 && c.Ethics.Y < 0.5f) ? DecisionReason.RefusedOrder : DecisionReason.OrderedPatrol);
                case ActionId.PursueGoal:
                    return (c.Profession == (byte)ProfessionId.Outlaw && darkRisk >= 0.4f)
                        ? DecisionReason.NightOpportunity
                        : DecisionReason.NeedMoney;
                case ActionId.Hide:
                case ActionId.Flee:
                    return DecisionReason.FearEscape;
                default:
                    return DecisionReason.None;
            }
        }
    }
}
