using System;

namespace Core.Simulation
{
    public static class UtilityBrain
    {
        public static bool IsSurvival(ActionId a)
        {
            return a >= ActionId.Eat && a <= ActionId.StealFood;
        }

        public static float Score(ActionId a, in CharacterRecord c, in WorldNodeRecord n, in SimConfig k)
        {
            float hunger01 = SimMath.Clamp01(c.Hunger * 0.01f);
            float thirst01 = SimMath.Clamp01(c.Thirst * 0.01f);
            float fear01 = SimMath.Clamp01(c.Fear * 0.01f);
            float stress01 = SimMath.Clamp01(c.Stress * 0.01f);
            float need = MathF.Max(c.Hunger, c.Thirst);
            float fSurv01 = SimMath.Clamp01(SimMath.Pow25(need * 0.01f));

            float cEff = PsycheMath.EffectiveCourage(in c, 0f, in k);
            float gFearBase = cEff * 0.01f;

            bool isEscape = a == ActionId.Hide || a == ActionId.Flee;
            bool isSurv = IsSurvival(a);

            if (a == ActionId.StealFood && c.Ethics.X >= 0.85f && need < 95f)
            {
                return 0f;
            }

            float gFear;
            if (isEscape)
            {
                gFear = 1f;
            }
            else if (isSurv)
            {
                gFear = MathF.Max(gFearBase, fSurv01);
            }
            else
            {
                gFear = gFearBase;
            }

            float baseW;
            float curve;
            float personalityMod = 1f;
            float supply01 = SimMath.Clamp01(n.P2 * 0.01f);
            float stability01 = SimMath.Clamp01(n.Stability * 0.01f);

            switch (a)
            {
                case ActionId.Idle:
                    baseW = 10f;
                    curve = 0.5f + 0.5f * (1f - fear01);
                    break;
                case ActionId.Work:
                    baseW = 35f;
                    curve = (1f - 0.5f * hunger01) * (1f - 0.5f * thirst01) * (0.4f + 0.6f * stability01);
                    personalityMod = 1f + 0.25f * c.Ethics.Y;
                    break;
                case ActionId.Eat:
                    baseW = 85f;
                    curve = (0.05f + 0.95f * hunger01 * hunger01) * (0.4f + 0.6f * supply01);
                    break;
                case ActionId.Drink:
                    baseW = 90f;
                    curve = 0.05f + 0.95f * thirst01 * thirst01;
                    break;
                case ActionId.Forage:
                    baseW = 70f;
                    curve = 0.05f + 0.95f * MathF.Max(hunger01, thirst01);
                    personalityMod = 1f + 0.1f * c.Ethics.W;
                    break;
                case ActionId.StealFood:
                    baseW = 55f;
                    curve = 0.05f + 0.95f * hunger01 * hunger01;
                    personalityMod = SimMath.Clamp(0.8f - 0.5f * c.Ethics.Y - 0.4f * c.Ethics.Z, 0.15f, 1.5f);
                    break;
                case ActionId.Sleep:
                    baseW = 32f;
                    curve = 0.2f + 0.8f * stress01;
                    break;
                case ActionId.Socialize:
                    baseW = 30f;
                    curve = (1f - 0.5f * fear01) * (0.5f + 0.5f * stability01);
                    personalityMod = 1f + 0.3f * c.Ethics.W + 0.2f * c.Ethics.X;
                    break;
                case ActionId.Gossip:
                    baseW = 24f;
                    curve = 0.3f + 0.7f * (1f - fear01);
                    personalityMod = 1f - 0.25f * c.Ethics.Z;
                    break;
                case ActionId.Patrol:
                    baseW = 28f;
                    curve = 0.4f + 0.6f * (1f - stability01);
                    personalityMod = 1f + 0.3f * c.Ethics.Y;
                    break;
                case ActionId.PursueGoal:
                    baseW = 34f;
                    curve = 0.5f + 0.5f * (1f - stress01);
                    personalityMod = 1f + 0.15f * c.Ethics.Z;
                    break;
                case ActionId.Hide:
                    baseW = 60f;
                    curve = 0.02f + 0.98f * fear01 * fear01;
                    break;
                case ActionId.Flee:
                    baseW = 65f;
                    curve = 0.02f + 0.98f * fear01 * fear01 * (0.6f + 0.4f * (1f - cEff * 0.01f));
                    break;
                default:
                    return 0f;
            }

            if (personalityMod < 0.1f)
            {
                personalityMod = 0.1f;
            }

            float u = baseW * curve * personalityMod * gFear;

            if (isEscape && need >= k.SurvivalSoftFloor)
            {
                u *= 1f - fSurv01;
            }

            return u < 0f ? 0f : u;
        }

        public static ActionId Decide(in CharacterRecord c, in WorldNodeRecord n, in SimConfig k, ulong seed, long tick, out float bestU)
        {
            float hunger01 = SimMath.Clamp01(c.Hunger * 0.01f);
            float thirst01 = SimMath.Clamp01(c.Thirst * 0.01f);
            float fear01 = SimMath.Clamp01(c.Fear * 0.01f);
            float stress01 = SimMath.Clamp01(c.Stress * 0.01f);
            float need = MathF.Max(c.Hunger, c.Thirst);
            float fSurv01 = SimMath.Clamp01(SimMath.Pow25(need * 0.01f));

            float cEff = PsycheMath.EffectiveCourage(in c, 0f, in k);
            float gFearBase = cEff * 0.01f;
            float gFearSurv = MathF.Max(gFearBase, fSurv01);

            float supply01 = SimMath.Clamp01(n.P2 * 0.01f);
            float hungerSq = hunger01 * hunger01;
            float thirstSq = thirst01 * thirst01;

            ulong rngBase = seed
                ^ (unchecked((ulong)c.CharacterId) * 0x9E3779B97F4A7C15UL)
                ^ unchecked((ulong)DetRng.ChDecide);
            long tickBase = tick * 16L;

            bool hardSurvival = need >= k.SurvivalHardFloor;
            ActionId bestAction = hardSurvival ? ActionId.Eat : ActionId.Idle;
            bestU = -1f;
            float u;

            if (!hardSurvival)
            {
                float stability01 = SimMath.Clamp01(n.Stability * 0.01f);
                float fearSq = fear01 * fear01;

                int minOfDay = (int)(tick % 1440L);
                if (minOfDay < 0) { minOfDay += 1440; }
                bool isNight = (minOfDay >= 1320 || minOfDay < 330);   // 22:00 - 05:30
                bool isDay = (minOfDay >= 420 && minOfDay < 960);      // 07:00 - 16:00
                bool isEvening = (minOfDay >= 960 && minOfDay < 1320); // 16:00 - 22:00

                float workTimeMod = isNight ? 0.25f : (isDay ? 2.75f : 0.70f);
                float sleepTimeMod = isNight ? 2.60f : (isDay ? 0.45f : 0.85f);
                float socialTimeMod = isNight ? 0.35f : (isEvening ? 1.75f : 0.90f);
                float gossipTimeMod = isNight ? 0.30f : (isEvening ? 1.60f : 0.95f);
                float goalTimeMod = isNight ? 0.45f : (isEvening ? 1.35f : 1.05f);
                float mealTimeMod = (isDay && need >= 55f) ? 1.25f : (isDay ? 0.65f : 1.0f);

                // 0: Idle
                u = 10f * (0.5f + 0.5f * (1f - fear01)) * gFearBase;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 0) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Idle; }

                bool brokeNoFood = (c.FoodPts == 0 && c.Coins < 10);
                float eatAffordMod = brokeNoFood ? 0.35f : 1.0f;
                float workNeedMod = brokeNoFood ? 1.35f : 1.0f;
                float hustleNeedMod = brokeNoFood ? 1.40f : 1.0f;

                // 1: Work
                float pMod = 1f + 0.25f * c.Ethics.Y;
                if (pMod < 0.1f) { pMod = 0.1f; }
                u = 35f * ((1f - 0.5f * hunger01) * (1f - 0.5f * thirst01) * (0.4f + 0.6f * stability01)) * pMod * gFearBase * workTimeMod * workNeedMod;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 1) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Work; }

                // 2: Eat
                u = 85f * ((0.05f + 0.95f * hungerSq) * (0.4f + 0.6f * supply01)) * gFearSurv * mealTimeMod * eatAffordMod;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 2) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Eat; }

                // 3: Drink
                u = 90f * (0.05f + 0.95f * thirstSq) * gFearSurv * mealTimeMod;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 3) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Drink; }

                // 4: Forage
                pMod = 1f + 0.1f * c.Ethics.W;
                if (pMod < 0.1f) { pMod = 0.1f; }
                u = 70f * (0.05f + 0.95f * MathF.Max(hunger01, thirst01)) * pMod * gFearSurv * mealTimeMod * hustleNeedMod;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 4) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Forage; }

                // 5: StealFood
                if (c.Ethics.X >= 0.85f && need < 95f)
                {
                    u = 0f;
                }
                else
                {
                    pMod = SimMath.Clamp(0.8f - 0.5f * c.Ethics.Y - 0.4f * c.Ethics.Z, 0.15f, 1.5f);
                    u = 55f * (0.05f + 0.95f * hungerSq) * pMod * gFearSurv * hustleNeedMod;
                    if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 5) * 0.04f - 0.02f); }
                    else { u = 0f; }
                }
                if (u > bestU) { bestU = u; bestAction = ActionId.StealFood; }

                // 6: Sleep
                u = 32f * (0.2f + 0.8f * stress01) * gFearBase * sleepTimeMod;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 6) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Sleep; }

                // 7: Socialize
                pMod = 1f + 0.3f * c.Ethics.W + 0.2f * c.Ethics.X;
                if (pMod < 0.1f) { pMod = 0.1f; }
                u = 30f * ((1f - 0.5f * fear01) * (0.5f + 0.5f * stability01)) * pMod * gFearBase * socialTimeMod;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 7) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Socialize; }

                // 8: Gossip
                pMod = 1f - 0.25f * c.Ethics.Z;
                if (pMod < 0.1f) { pMod = 0.1f; }
                u = 24f * (0.3f + 0.7f * (1f - fear01)) * pMod * gFearBase * gossipTimeMod;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 8) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Gossip; }

                // 9: Patrol
                pMod = 1f + 0.3f * c.Ethics.Y;
                if (pMod < 0.1f) { pMod = 0.1f; }
                u = 28f * (0.4f + 0.6f * (1f - stability01)) * pMod * gFearBase;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 9) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Patrol; }

                // 10: PursueGoal
                pMod = 1f + 0.15f * c.Ethics.Z;
                if (pMod < 0.1f) { pMod = 0.1f; }
                u = 34f * (0.5f + 0.5f * (1f - stress01)) * pMod * gFearBase * goalTimeMod;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 10) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.PursueGoal; }

                bool softFloor = need >= k.SurvivalSoftFloor;
                float escapeFactor = 1f - fSurv01;

                // 11: Hide
                u = 60f * (0.02f + 0.98f * fearSq);
                if (softFloor) { u *= escapeFactor; }
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 11) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Hide; }

                // 12: Flee
                u = 65f * (0.02f + 0.98f * fearSq * (0.6f + 0.4f * (1f - cEff * 0.01f)));
                if (softFloor) { u *= escapeFactor; }
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 12) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Flee; }
            }
            else
            {
                // Hard survival: only Eat (2), Drink (3), Forage (4), StealFood (5)
                // 2: Eat
                u = 85f * ((0.05f + 0.95f * hungerSq) * (0.4f + 0.6f * supply01)) * gFearSurv;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 2) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Eat; }

                // 3: Drink
                u = 90f * (0.05f + 0.95f * thirstSq) * gFearSurv;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 3) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Drink; }

                // 4: Forage
                float pMod = 1f + 0.1f * c.Ethics.W;
                if (pMod < 0.1f) { pMod = 0.1f; }
                u = 70f * (0.05f + 0.95f * MathF.Max(hunger01, thirst01)) * pMod * gFearSurv;
                if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 4) * 0.04f - 0.02f); }
                else { u = 0f; }
                if (u > bestU) { bestU = u; bestAction = ActionId.Forage; }

                // 5: StealFood
                if (c.Ethics.X >= 0.85f && need < 95f)
                {
                    u = 0f;
                }
                else
                {
                    pMod = SimMath.Clamp(0.8f - 0.5f * c.Ethics.Y - 0.4f * c.Ethics.Z, 0.15f, 1.5f);
                    u = 55f * (0.05f + 0.95f * hungerSq) * pMod * gFearSurv;
                    if (u > 0f) { u *= 1f + (DetRng.UnitFromBase(rngBase, tickBase + 5) * 0.04f - 0.02f); }
                    else { u = 0f; }
                }
                if (u > bestU) { bestU = u; bestAction = ActionId.StealFood; }
            }

            if (bestU < 0f)
            {
                bestU = 0f;
            }

            return bestAction;
        }
    }
}
