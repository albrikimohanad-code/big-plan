namespace Core.Simulation
{
    public struct TransientRumor
    {
        public int PacketIndex;
        public int SubjectId;
        public float Confidence;
        public long HeardTick;
        public byte EventType;
        public byte Hops;
        public short Pad;
    }

    public struct PermanentMemory
    {
        public int EventId;
        public int SubjectId;
        public short Kind;
        public short Valence;
        public int Tick;
    }
}
