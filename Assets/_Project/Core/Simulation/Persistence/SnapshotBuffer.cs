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
        public CaravanRecord[] Caravans;
        public ChronicleEntry[] ChronicleEntries;

        public int NodeCount;
        public int LinkCount;
        public int CharacterCount;
        public int EdgeCount;
        public int PacketHead;
        public int CaravanCount;
        public int OutsideReserve;
        public int MoneySupply;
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
            Caravans = new CaravanRecord[CaravanSystem.MaxCaravans];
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
            int cvc = w.CaravanCount;
            if (Caravans == null || Caravans.Length < cvc) Caravans = new CaravanRecord[cvc > CaravanSystem.MaxCaravans ? cvc : CaravanSystem.MaxCaravans];
            if (ChronicleEntries.Length < chronCap) ChronicleEntries = new ChronicleEntry[chronCap];

            NodeCount = nc;
            LinkCount = lc;
            CharacterCount = cc;
            EdgeCount = ec;
            PacketHead = w.PacketHead;
            CaravanCount = cvc;
            OutsideReserve = w.OutsideReserve;
            MoneySupply = w.MoneySupply;
            SecuritySlotCount = sc;
            if (cvc > 0 && w.Caravans != null)
            {
                Array.Copy(w.Caravans, 0, Caravans, 0, cvc);
            }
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

        public void EnsureCapacity(int nc, int lc, int cc, int ec, int sc, int pc, int chronCap)
        {
            if (Nodes == null || Nodes.Length < nc) Nodes = new WorldNodeRecord[nc];
            if (Links == null || Links.Length < lc) Links = new WorldLink[lc];
            if (Characters == null || Characters.Length < cc) Characters = new CharacterRecord[cc];
            if (PlayerRelations == null || PlayerRelations.Length < cc) PlayerRelations = new PlayerRelationRecord[cc];
            if (Goals == null || Goals.Length < cc) Goals = new BlockedGoal[cc];
            int rc = cc * SimWorld.RumorSlots;
            int mc = cc * SimWorld.MemorySlots;
            if (Rumors == null || Rumors.Length < rc) Rumors = new TransientRumor[rc];
            if (Memories == null || Memories.Length < mc) Memories = new PermanentMemory[mc];
            if (Edges == null || Edges.Length < ec) Edges = new RelationshipEdge[ec];
            if (EdgeStart == null || EdgeStart.Length < cc + 1) EdgeStart = new int[cc + 1];
            if (SecuritySlots == null || SecuritySlots.Length < sc) SecuritySlots = new SecuritySlotState[sc];
            if (Packets == null || Packets.Length < pc) Packets = new InfoPacket[pc];
            if (ChronicleEntries == null || ChronicleEntries.Length < chronCap) ChronicleEntries = new ChronicleEntry[chronCap];
        }

        public void RestoreInto(SimWorld into)
        {
            if (into == null)
            {
                throw new ArgumentNullException("into");
            }

            int nc = NodeCount;
            int lc = LinkCount;
            int cc = CharacterCount;
            int ec = EdgeCount;
            int sc = SecuritySlotCount;
            int pc = Packets != null ? Packets.Length : 0;
            int rc = cc * SimWorld.RumorSlots;
            int mc = cc * SimWorld.MemorySlots;

            into.EnsureCapacity(nc, lc, cc, ec);
            if (into.SecuritySlots.Length < sc)
            {
                into.SecuritySlots = new SecuritySlotState[sc];
            }
            if (into.Packets.Length < pc)
            {
                into.Packets = new InfoPacket[pc];
            }

            if (nc > 0) Array.Copy(Nodes, 0, into.Nodes, 0, nc);
            if (lc > 0) Array.Copy(Links, 0, into.Links, 0, lc);
            if (cc > 0)
            {
                Array.Copy(Characters, 0, into.Characters, 0, cc);
                Array.Copy(PlayerRelations, 0, into.PlayerRelations, 0, cc);
                Array.Copy(Goals, 0, into.Goals, 0, cc);
                Array.Copy(Rumors, 0, into.Rumors, 0, rc);
                Array.Copy(Memories, 0, into.Memories, 0, mc);
            }
            if (ec > 0) Array.Copy(Edges, 0, into.Edges, 0, ec);
            if (cc >= 0) Array.Copy(EdgeStart, 0, into.EdgeStart, 0, cc + 1);
            if (sc > 0) Array.Copy(SecuritySlots, 0, into.SecuritySlots, 0, sc);
            if (pc > 0) Array.Copy(Packets, 0, into.Packets, 0, pc);

            if (into.Chronicle == null)
            {
                into.Chronicle = new WorldChronicle(ChronicleCapacity);
            }
            else if (into.Chronicle.Entries == null || into.Chronicle.Entries.Length < ChronicleCapacity)
            {
                into.Chronicle.Entries = new ChronicleEntry[ChronicleCapacity];
            }

            into.Chronicle.EraId = ChronicleEraId;
            into.Chronicle.Head = ChronicleHead;
            into.Chronicle.Count = ChronicleCount;
            into.Chronicle.EndingId = ChronicleEndingId;
            if (ChronicleCapacity > 0 && ChronicleEntries != null)
            {
                Array.Copy(ChronicleEntries, 0, into.Chronicle.Entries, 0, ChronicleCapacity);
            }

            into.Rng = Rng;
            into.Clock = Clock;
            into.NodeCount = nc;
            into.LinkCount = lc;
            into.CharacterCount = cc;
            into.EdgeCount = ec;
            into.PacketHead = PacketHead;
            into.CaravanCount = CaravanCount;
            if (into.Caravans == null || into.Caravans.Length < CaravanCount)
            {
                into.Caravans = new CaravanRecord[CaravanCount > CaravanSystem.MaxCaravans ? CaravanCount : CaravanSystem.MaxCaravans];
            }
            if (CaravanCount > 0 && Caravans != null)
            {
                Array.Copy(Caravans, 0, into.Caravans, 0, CaravanCount);
            }
            into.OutsideReserve = OutsideReserve;
            into.MoneySupply = MoneySupply;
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
