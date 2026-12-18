using System;

namespace Core.Simulation
{
    public static class BetrayalModel
    {
        public static float Propensity(in CharacterRecord c, float sFriend, float enemyPressure, float deceptionDelta, in SimConfig k)
        {
            float e3 = SimMath.Clamp(c.Ethics.Z, -1f, 1f);
            float sClamped = SimMath.Clamp(sFriend, -100f, 100f);
            float fEnemy = SimMath.Clamp(enemyPressure, 0f, 100f);
            float dDecep = deceptionDelta < 0f ? 0f : deceptionDelta;
            float prop = 0.4f * (100f - sClamped) + 30f * (-e3) + 0.3f * fEnemy + 25f * dDecep;
            return prop;
        }

        public static bool DailyPlotStep(ref PlayerRelationRecord r, float k, short nextClueId, in SimConfig cfg)
        {
            r.LastKBetray = k;
            if (r.Bond != (byte)BondState.Compromised)
            {
                if (r.Bond != (byte)BondState.Friend || k < cfg.BetrayThreshold)
                {
                    return false;
                }
                r.Bond = (byte)BondState.Compromised;
            }

            int prev = r.PlotProgress;
            float dPlot = SimMath.Clamp(5f + 0.1f * (k - cfg.BetrayThreshold), 2f, 15f);
            int nextInt = (int)MathF.Round(SimMath.Clamp(prev + dPlot, 0f, 100f));
            if (nextInt <= prev && prev < 100)
            {
                nextInt = prev + 1;
            }
            if (nextInt > 100)
            {
                nextInt = 100;
            }
            r.PlotProgress = (byte)nextInt;

            int step = cfg.ClueEvery > 0 ? cfg.ClueEvery : 25;
            int prevBucket = prev / step;
            int nextBucket = nextInt / step;

            if (nextBucket > prevBucket)
            {
                if (r.Clue0 < 0) { r.Clue0 = nextClueId; return true; }
                if (r.Clue1 < 0) { r.Clue1 = nextClueId; return true; }
                if (r.Clue2 < 0) { r.Clue2 = nextClueId; return true; }
                if (r.Clue3 < 0) { r.Clue3 = nextClueId; return true; }
            }

            return false;
        }

        public static bool CanTurnCoat(in CharacterRecord c, in PlayerRelationRecord r, bool atConfrontation)
        {
            if (c.Ai == (byte)AiState.PlayerControlled)
            {
                return false;
            }
            if (r.PlotProgress < 100)
            {
                return false;
            }
            return r.Bond == (byte)BondState.Compromised;
        }
    }
}
