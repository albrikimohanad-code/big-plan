namespace Core.Simulation
{
    public struct InfoPacket
    {
        public int ActorId;
        public int AttributedActorId;
        public int VictimId;
        public short Node;
        public byte EventType;
        public byte Hops;
        public float Severity;
        public float Alpha;
        public float Confidence;
        public Vec4f Action;
        public long OriginTick;
    }
}
