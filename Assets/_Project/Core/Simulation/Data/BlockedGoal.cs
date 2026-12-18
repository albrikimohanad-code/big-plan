namespace Core.Simulation
{
    public struct BlockedGoal
    {
        public int GoalDefId;
        public byte Blocker;
        public byte Status;
        public short TargetId;
        public int FundsNeeded;
        public long DeadlineTick;
        public float Progress;
    }
}
