namespace Core.Simulation
{
    public struct ChronicleEntry
    {
        public long Tick;
        public byte Kind;
        public byte Pad;
        public short Node;
        public int SubjectId;
        public int Value;
    }

    public sealed class WorldChronicle
    {
        public int EraId;
        public int Head;
        public int Count;
        public byte EndingId;
        public ChronicleEntry[] Entries;

        public WorldChronicle()
        {
            Entries = new ChronicleEntry[SimWorld.ChronicleCapacity];
        }

        public WorldChronicle(int capacity)
        {
            Entries = new ChronicleEntry[capacity];
        }
    }
}
