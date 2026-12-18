using System;

namespace Core.Simulation
{
    public static class UtilityBrain
    {
        private const int ActionCount = 13; // ActionId.Idle (0) .. ActionId.Flee (12)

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
            float need = MathF.Max(c.Hunger, c.Thirst);
            bool hardSurvival = need >= k.SurvivalHardFloor;

            ActionId bestAction = hardSurvival ? ActionId.Eat : ActionId.Idle;
            bestU = -1f;

            int start = hardSurvival ? (int)ActionId.Eat : 0;
            int end = hardSurvival ? (int)ActionId.StealFood : ActionCount - 1;

            for (int i = start; i <= end; i++)
            {
                ActionId a = (ActionId)i;
                float u = Score(a, in c, in n, in k);
                if (u > 0f)
                {
                    float r = DetRng.Unit(seed, c.CharacterId, tick * 16L + i, DetRng.ChDecide);
                    float jitter = 1f + (r * 0.04f - 0.02f);
                    u *= jitter;
                }

                if (u > bestU)
                {
                    bestU = u;
                    bestAction = a;
                }
            }

            if (bestU < 0f)
            {
                bestU = 0f;
            }

            return bestAction;
        }
    }
}
