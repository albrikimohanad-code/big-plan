using System;

namespace Core.Simulation
{
    public sealed class SnapshotBuffer
    {
        public WorldNodeRecord[] Nodes;
        public WorldLink[] Links;
        public CharacterRecord[] Characters;
        public PlayerRelationRecord[] PlayerRelations;
        public BlockedGoal[] Goals;
        public TransientRumor[] Rumors;
        public PermanentMemory[] Memories;
        public RelationshipEdge[] Edges;
        public int[] EdgeStart;
        public SecuritySlotState[] SecuritySlots;
        public InfoPacket[] Packets;
        public ChronicleEntry[] ChronicleEntries;

        public int NodeCount;
        public int LinkCount;
        public int CharacterCount;
        public int EdgeCount;
        public int PacketHead;
        public int SecuritySlotCount;
        public int ChronicleCapacity;

        public RngState Rng;
        public SimClock Clock;
        public int ChronicleEraId;
        public int ChronicleHead;
        public int ChronicleCount;
        public byte ChronicleEndingId;
        public ushort Flags;

        public int RawBytes { get; private set; }

        public SnapshotBuffer(SimWorld sizedFrom)
        {
            if (sizedFrom == null)
            {
                throw new ArgumentNullException("sizedFrom");
            }

            Nodes = new WorldNodeRecord[sizedFrom.Nodes.Length];
            Links = new WorldLink[sizedFrom.Links.Length];
            Characters = new CharacterRecord[sizedFrom.Characters.Length];
            PlayerRelations = new PlayerRelationRecord[sizedFrom.PlayerRelations.Length];
            Goals = new BlockedGoal[sizedFrom.Goals.Length];
            Rumors = new TransientRumor[sizedFrom.Rumors.Length];
            Memories = new PermanentMemory[sizedFrom.Memories.Length];
            Edges = new RelationshipEdge[sizedFrom.Edges.Length];
            EdgeStart = new int[sizedFrom.EdgeStart.Length];
            SecuritySlots = new SecuritySlotState[sizedFrom.SecuritySlots.Length];
            Packets = new InfoPacket[sizedFrom.Packets.Length];
            int chronCap = sizedFrom.Chronicle != null && sizedFrom.Chronicle.Entries != null
                ? sizedFrom.Chronicle.Entries.Length
                : SimWorld.ChronicleCapacity;
            ChronicleEntries = new ChronicleEntry[chronCap];
            ChronicleCapacity = chronCap;
        }

        public void CaptureFrom(SimWorld w)
        {
            if (w == null)
            {
                throw new ArgumentNullException("w");
            }

            int nc = w.NodeCount;
            int lc = w.LinkCount;
            int cc = w.CharacterCount;
            int ec = w.EdgeCount;
            int sc = nc * SimWorld.SecuritySlotsPerNode;
            int rc = cc * SimWorld.RumorSlots;
            int mc = cc * SimWorld.MemorySlots;
            int pc = w.Packets != null ? w.Packets.Length : SimWorld.InfoPacketCapacity;
            int chronCap = w.Chronicle != null && w.Chronicle.Entries != null
                ? w.Chronicle.Entries.Length
                : 0;

            if (Nodes.Length < nc) Nodes = new WorldNodeRecord[nc];
            if (Links.Length < lc) Links = new WorldLink[lc];
            if (Characters.Length < cc) Characters = new CharacterRecord[cc];
            if (PlayerRelations.Length < cc) PlayerRelations = new PlayerRelationRecord[cc];
            if (Goals.Length < cc) Goals = new BlockedGoal[cc];
            if (Rumors.Length < rc) Rumors = new TransientRumor[rc];
            if (Memories.Length < mc) Memories = new PermanentMemory[mc];
            if (Edges.Length < ec) Edges = new RelationshipEdge[ec];
            if (EdgeStart.Length < cc + 1) EdgeStart = new int[cc + 1];
            if (SecuritySlots.Length < sc) SecuritySlots = new SecuritySlotState[sc];
            if (Packets.Length < pc) Packets = new InfoPacket[pc];
            if (ChronicleEntries.Length < chronCap) ChronicleEntries = new ChronicleEntry[chronCap];

            NodeCount = nc;
            LinkCount = lc;
            CharacterCount = cc;
            EdgeCount = ec;
            PacketHead = w.PacketHead;
            SecuritySlotCount = sc;
            ChronicleCapacity = chronCap;
            Flags = 0;

            Rng = w.Rng;
            Clock = w.Clock;

            if (w.Chronicle != null)
            {
                ChronicleEraId = w.Chronicle.EraId;
                ChronicleHead = w.Chronicle.Head;
                ChronicleCount = w.Chronicle.Count;
                ChronicleEndingId = w.Chronicle.EndingId;
                if (chronCap > 0)
                {
                    Array.Copy(w.Chronicle.Entries, 0, ChronicleEntries, 0, chronCap);
                }
            }
            else
            {
                ChronicleEraId = 0;
                ChronicleHead = 0;
                ChronicleCount = 0;
                ChronicleEndingId = 0;
            }

            if (nc > 0) Array.Copy(w.Nodes, 0, Nodes, 0, nc);
            if (lc > 0) Array.Copy(w.Links, 0, Links, 0, lc);
            if (cc > 0)
            {
                Array.Copy(w.Characters, 0, Characters, 0, cc);
                Array.Copy(w.PlayerRelations, 0, PlayerRelations, 0, cc);
                Array.Copy(w.Goals, 0, Goals, 0, cc);
                Array.Copy(w.Rumors, 0, Rumors, 0, rc);
                Array.Copy(w.Memories, 0, Memories, 0, mc);
            }
            if (ec > 0) Array.Copy(w.Edges, 0, Edges, 0, ec);
            if (cc >= 0) Array.Copy(w.EdgeStart, 0, EdgeStart, 0, cc + 1);
            if (sc > 0) Array.Copy(w.SecuritySlots, 0, SecuritySlots, 0, sc);
            if (pc > 0 && w.Packets != null) Array.Copy(w.Packets, 0, Packets, 0, pc);

            RawBytes = ComputeRawBytes(nc, lc, cc, ec, sc, pc, chronCap);
        }

        private static int ComputeRawBytes(int nc, int lc, int cc, int ec, int sc, int pc, int chronCap)
        {
            // Outer header (8) + payload header (81) + FNV trailer (8)
            int bytes = 8 + 81 + 8;
            bytes += nc * 132;                         // WorldNodeRecord serialized bytes
            bytes += lc * 8;                           // WorldLink
            bytes += cc * 112;                         // CharacterRecord
            bytes += cc * 60;                          // PlayerRelationRecord
            bytes += cc * 24;                          // BlockedGoal
            bytes += cc * SimWorld.RumorSlots * 24;    // TransientRumor
            bytes += cc * SimWorld.MemorySlots * 16;   // PermanentMemory
            bytes += ec * 12;                          // RelationshipEdge
            bytes += (cc + 1) * 4;                     // EdgeStart
            bytes += sc * 18;                          // SecuritySlotState
            bytes += pc * 52;                          // InfoPacket
            bytes += 17 + chronCap * 20;               // WorldChronicle
            return bytes;
        }
    }
}
