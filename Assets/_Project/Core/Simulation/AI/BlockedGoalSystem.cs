namespace Core.Simulation
{
    public static class BlockedGoalSystem
    {
        public static BlockerType Evaluate(in CharacterRecord c, in BlockedGoal g, in WorldNodeRecord n, long tick)
        {
            if (g.Status == (byte)GoalStatus.Done || g.Status == (byte)GoalStatus.Failed)
            {
                return (BlockerType)g.Blocker;
            }

            BlockerType blocker = (BlockerType)g.Blocker;
            if (blocker == BlockerType.None)
            {
                return BlockerType.None;
            }

            if (blocker == BlockerType.Fear && c.Fear < 40f)
            {
                return BlockerType.None;
            }

            if (blocker == BlockerType.Timing && g.DeadlineTick > 0 && tick >= g.DeadlineTick)
            {
                return BlockerType.None;
            }

            return blocker;
        }

        public static float ResolveBlocker(ref BlockedGoal g, ref PlayerRelationRecord r, BlockerType removed, ulong seed, int charId, long tick, in SimConfig k)
        {
            if (removed == BlockerType.None || g.Blocker != (byte)removed)
            {
                return 0f;
            }

            g.Blocker = (byte)BlockerType.None;
            g.Status = (byte)GoalStatus.Executing;

            float tGain = SimMath.Lerp(k.GoalTrustMin, k.GoalTrustMax, DetRng.Unit(seed, charId, tick, DetRng.ChGoal));
            r.TDeep = SimMath.Clamp(r.TDeep + tGain, -100f, 100f);
            return tGain;
        }
    }
}
