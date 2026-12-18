namespace Core.Simulation
{
    public struct PlayerRelationRecord
    {
        public float IInit;
        public float TDeep;
        public float BFaith;
        public float PPenalty;
        public Vec4f PerceivedEthics;
        public float LastSFriend;
        public float LastKBetray;
        public ushort SpamCounter;
        public byte Bond;
        public byte PlotProgress;
        public short Clue0;
        public short Clue1;
        public short Clue2;
        public short Clue3;
        public long LastInteractionTick;
    }

    public struct RelationshipEdge
    {
        public int SourceId;
        public int TargetId;
        public byte Type;
        public sbyte Pad;
        public short Weight;
    }
}
