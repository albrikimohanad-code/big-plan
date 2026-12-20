using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Core.Simulation
{
    public static class SnapshotCodec
    {
        public const uint Magic = 0x4D495343U;
        public const ushort Version = 4;

        internal const ulong FnvOffsetBasis = 14695981039346656037UL;
        internal const ulong FnvPrime = 1099511628211UL;

        public static void Write(BinaryWriter w, SnapshotBuffer b)
        {
            if (w == null) throw new ArgumentNullException("w");
            if (b == null) throw new ArgumentNullException("b");

            // Outer header (uncompressed envelope for instant magic/version validation).
            w.Write(Magic);
            w.Write(Version);
            w.Write(b.Flags);
            w.Flush();

            using (GZipStream gz = new GZipStream(w.BaseStream, CompressionLevel.Fastest, true))
            {
                FnvWriteStream hashStream = new FnvWriteStream(gz);
                using (BinaryWriter pw = new BinaryWriter(hashStream, Encoding.UTF8, true))
                {
                    // Payload header
                    pw.Write(b.Clock.Tick);
                    pw.Write(b.Rng.WorldSeed);
                    pw.Write(b.Rng.Stream);

                    pw.Write(b.Clock.Tick);
                    pw.Write(b.Clock.JumpTarget);
                    pw.Write(b.Clock.Accum);
                    pw.Write(b.Clock.Scale);
                    pw.Write((byte)b.Clock.Jump);

                    pw.Write(b.NodeCount);
                    pw.Write(b.LinkCount);
                    pw.Write(b.CharacterCount);
                    pw.Write(b.EdgeCount);
                    pw.Write(b.PacketHead);
                    pw.Write(b.OutsideReserve);
                    pw.Write(b.MoneySupply);
                    pw.Write(b.CaravanCount);
                    pw.Write(b.SecuritySlotCount);
                    int packetCap = b.Packets != null ? b.Packets.Length : 0;
                    pw.Write(packetCap);

                    // Nodes
                    for (int i = 0; i < b.NodeCount; i++)
                    {
                        WriteNode(pw, in b.Nodes[i]);
                    }

                    // Links
                    for (int i = 0; i < b.LinkCount; i++)
                    {
                        WorldLink l = b.Links[i];
                        pw.Write(l.A);
                        pw.Write(l.B);
                        pw.Write(l.TravelMinutes);
                        pw.Write(l.Danger);
                        pw.Write(l.Flags);
                    }

                    // Characters
                    for (int i = 0; i < b.CharacterCount; i++)
                    {
                        WriteCharacter(pw, in b.Characters[i]);
                    }

                    // PlayerRelations
                    for (int i = 0; i < b.CharacterCount; i++)
                    {
                        WritePlayerRelation(pw, in b.PlayerRelations[i]);
                    }

                    // Goals
                    for (int i = 0; i < b.CharacterCount; i++)
                    {
                        BlockedGoal g = b.Goals[i];
                        pw.Write(g.GoalDefId);
                        pw.Write(g.Blocker);
                        pw.Write(g.Status);
                        pw.Write(g.TargetId);
                        pw.Write(g.FundsNeeded);
                        pw.Write(g.DeadlineTick);
                        pw.Write(g.Progress);
                    }

                    // Rumors
                    int rumorCount = b.CharacterCount * SimWorld.RumorSlots;
                    for (int i = 0; i < rumorCount; i++)
                    {
                        TransientRumor rm = b.Rumors[i];
                        pw.Write(rm.PacketIndex);
                        pw.Write(rm.SubjectId);
                        pw.Write(rm.Confidence);
                        pw.Write(rm.HeardTick);
                        pw.Write(rm.EventType);
                        pw.Write(rm.Hops);
                        pw.Write(rm.Pad);
                    }

                    // Memories
                    int memCount = b.CharacterCount * SimWorld.MemorySlots;
                    for (int i = 0; i < memCount; i++)
                    {
                        PermanentMemory pm = b.Memories[i];
                        pw.Write(pm.EventId);
                        pw.Write(pm.SubjectId);
                        pw.Write(pm.Kind);
                        pw.Write(pm.Valence);
                        pw.Write(pm.Tick);
                    }

                    // Edges
                    for (int i = 0; i < b.EdgeCount; i++)
                    {
                        RelationshipEdge e = b.Edges[i];
                        pw.Write(e.SourceId);
                        pw.Write(e.TargetId);
                        pw.Write(e.Type);
                        pw.Write(e.Pad);
                        pw.Write(e.Weight);
                    }

                    // EdgeStart
                    int edgeStartLen = b.CharacterCount + 1;
                    for (int i = 0; i < edgeStartLen; i++)
                    {
                        pw.Write(b.EdgeStart[i]);
                    }

                    // SecuritySlots
                    for (int i = 0; i < b.SecuritySlotCount; i++)
                    {
                        SecuritySlotState s = b.SecuritySlots[i];
                        pw.Write(s.Node);
                        pw.Write(s.SlotIndex);
                        pw.Write(s.Counters);
                        pw.Write(s.State);
                        pw.Write(s.Pad);
                        pw.Write(s.ReinforcementChar);
                        pw.Write(s.ActivatedTick);
                    }

                    // Caravans
                    for (int i = 0; i < b.CaravanCount; i++)
                    {
                        CaravanRecord cv = b.Caravans[i];
                        pw.Write(cv.CaravanId);
                        pw.Write(cv.LinkIdx);
                        pw.Write(cv.OriginNode);
                        pw.Write(cv.DestNode);
                        pw.Write(cv.GoodId);
                        pw.Write(cv.State);
                        pw.Write(cv.Flags);
                        pw.Write(cv.Qty);
                        pw.Write(cv.EscrowCoins);
                        pw.Write(cv.DepartTick);
                        pw.Write(cv.ArriveTick);
                    }

                    // Packets
                    for (int i = 0; i < packetCap; i++)
                    {
                        InfoPacket p = b.Packets[i];
                        pw.Write(p.ActorId);
                        pw.Write(p.AttributedActorId);
                        pw.Write(p.VictimId);
                        pw.Write(p.Node);
                        pw.Write(p.EventType);
                        pw.Write(p.Hops);
                        pw.Write(p.Severity);
                        pw.Write(p.Alpha);
                        pw.Write(p.Confidence);
                        WriteVec4(pw, in p.Action);
                        pw.Write(p.OriginTick);
                    }

                    // Chronicle
                    pw.Write(b.ChronicleEraId);
                    pw.Write(b.ChronicleHead);
                    pw.Write(b.ChronicleCount);
                    pw.Write(b.ChronicleEndingId);
                    pw.Write(b.ChronicleCapacity);
                    for (int i = 0; i < b.ChronicleCapacity; i++)
                    {
                        ChronicleEntry ce = b.ChronicleEntries[i];
                        pw.Write(ce.Tick);
                        pw.Write(ce.Kind);
                        pw.Write(ce.Pad);
                        pw.Write(ce.Node);
                        pw.Write(ce.SubjectId);
                        pw.Write(ce.Value);
                    }

                    pw.Flush();
                }

                // Trailer: FNV-1a-64 of uncompressed payload (outside hashStream).
                WriteUInt64LittleEndian(gz, hashStream.Hash);
                gz.Flush();
            }
        }

        public static bool TryRead(BinaryReader r, SimWorld into, out string error)
        {
            error = null;
            if (r == null)
            {
                error = "BinaryReader is null.";
                return false;
            }
            if (into == null)
            {
                error = "Target SimWorld is null.";
                return false;
            }

            try
            {
                uint magic = r.ReadUInt32();
                if (magic != Magic)
                {
                    error = "Bad snapshot magic: 0x" + magic.ToString("X8");
                    return false;
                }

                ushort version = r.ReadUInt16();
                if (version != Version)
                {
                    error = "Unsupported snapshot version: " + version;
                    return false;
                }

                r.ReadUInt16(); // Flags

                using (GZipStream gz = new GZipStream(r.BaseStream, CompressionMode.Decompress, true))
                {
                    FnvReadStream hashStream = new FnvReadStream(gz);
                    using (BinaryReader pr = new BinaryReader(hashStream, Encoding.UTF8, true))
                    {
                        long headerTick = pr.ReadInt64();
                        RngState rng;
                        rng.WorldSeed = pr.ReadUInt64();
                        rng.Stream = pr.ReadUInt64();

                        SimClock clock;
                        clock.Tick = pr.ReadInt64();
                        clock.JumpTarget = pr.ReadInt64();
                        clock.Accum = pr.ReadDouble();
                        clock.Scale = pr.ReadSingle();
                        clock.Jump = (JumpReason)pr.ReadByte();

                        int nodeCount = pr.ReadInt32();
                        int linkCount = pr.ReadInt32();
                        int charCount = pr.ReadInt32();
                        int edgeCount = pr.ReadInt32();
                        int packetHead = pr.ReadInt32();
                        int outsideReserve = pr.ReadInt32();
                        int moneySupply = pr.ReadInt32();
                        int caravanCount = pr.ReadInt32();
                        int secSlotCount = pr.ReadInt32();
                        int packetCap = pr.ReadInt32();

                        if (nodeCount < 0 || linkCount < 0 || charCount < 0 || edgeCount < 0 ||
                            secSlotCount < 0 || packetCap < 0 || nodeCount > 1024 || charCount > 1000000)
                        {
                            error = "Snapshot header counts out of valid range.";
                            return false;
                        }

                        if (clock.Tick != headerTick)
                        {
                            error = "Snapshot tick header mismatch.";
                            return false;
                        }

                        into.EnsureCapacity(nodeCount, linkCount, charCount, edgeCount);
                        if (into.SecuritySlots.Length < secSlotCount)
                        {
                            into.SecuritySlots = new SecuritySlotState[secSlotCount];
                        }
                        if (into.Packets.Length < packetCap)
                        {
                            into.Packets = new InfoPacket[packetCap];
                        }

                        // Nodes
                        for (int i = 0; i < nodeCount; i++)
                        {
                            into.Nodes[i] = ReadNode(pr);
                        }

                        // Links
                        for (int i = 0; i < linkCount; i++)
                        {
                            WorldLink l;
                            l.A = pr.ReadInt16();
                            l.B = pr.ReadInt16();
                            l.TravelMinutes = pr.ReadUInt16();
                            l.Danger = pr.ReadByte();
                            l.Flags = pr.ReadByte();
                            into.Links[i] = l;
                        }

                        // Characters
                        for (int i = 0; i < charCount; i++)
                        {
                            into.Characters[i] = ReadCharacter(pr);
                        }

                        // PlayerRelations
                        for (int i = 0; i < charCount; i++)
                        {
                            into.PlayerRelations[i] = ReadPlayerRelation(pr);
                        }

                        // Goals
                        for (int i = 0; i < charCount; i++)
                        {
                            BlockedGoal g;
                            g.GoalDefId = pr.ReadInt32();
                            g.Blocker = pr.ReadByte();
                            g.Status = pr.ReadByte();
                            g.TargetId = pr.ReadInt16();
                            g.FundsNeeded = pr.ReadInt32();
                            g.DeadlineTick = pr.ReadInt64();
                            g.Progress = pr.ReadSingle();
                            into.Goals[i] = g;
                        }

                        // Rumors
                        int rumorCount = charCount * SimWorld.RumorSlots;
                        for (int i = 0; i < rumorCount; i++)
                        {
                            TransientRumor rm;
                            rm.PacketIndex = pr.ReadInt32();
                            rm.SubjectId = pr.ReadInt32();
                            rm.Confidence = pr.ReadSingle();
                            rm.HeardTick = pr.ReadInt64();
                            rm.EventType = pr.ReadByte();
                            rm.Hops = pr.ReadByte();
                            rm.Pad = pr.ReadInt16();
                            into.Rumors[i] = rm;
                        }

                        // Memories
                        int memCount = charCount * SimWorld.MemorySlots;
                        for (int i = 0; i < memCount; i++)
                        {
                            PermanentMemory pm;
                            pm.EventId = pr.ReadInt32();
                            pm.SubjectId = pr.ReadInt32();
                            pm.Kind = pr.ReadInt16();
                            pm.Valence = pr.ReadInt16();
                            pm.Tick = pr.ReadInt32();
                            into.Memories[i] = pm;
                        }

                        // Edges
                        for (int i = 0; i < edgeCount; i++)
                        {
                            RelationshipEdge e;
                            e.SourceId = pr.ReadInt32();
                            e.TargetId = pr.ReadInt32();
                            e.Type = pr.ReadByte();
                            e.Pad = pr.ReadSByte();
                            e.Weight = pr.ReadInt16();
                            into.Edges[i] = e;
                        }

                        // EdgeStart
                        int edgeStartLen = charCount + 1;
                        for (int i = 0; i < edgeStartLen; i++)
                        {
                            into.EdgeStart[i] = pr.ReadInt32();
                        }

                        // SecuritySlots
                        for (int i = 0; i < secSlotCount; i++)
                        {
                            SecuritySlotState s;
                            s.Node = pr.ReadInt16();
                            s.SlotIndex = pr.ReadByte();
                            s.Counters = pr.ReadByte();
                            s.State = pr.ReadByte();
                            s.Pad = pr.ReadByte();
                            s.ReinforcementChar = pr.ReadInt32();
                            s.ActivatedTick = pr.ReadInt64();
                            into.SecuritySlots[i] = s;
                        }

                        // Caravans
                        if (into.Caravans == null || into.Caravans.Length < caravanCount)
                        {
                            into.Caravans = new CaravanRecord[caravanCount > CaravanSystem.MaxCaravans ? caravanCount : CaravanSystem.MaxCaravans];
                        }
                        for (int i = 0; i < caravanCount; i++)
                        {
                            CaravanRecord cv;
                            cv.CaravanId = pr.ReadInt32();
                            cv.LinkIdx = pr.ReadByte();
                            cv.OriginNode = pr.ReadByte();
                            cv.DestNode = pr.ReadByte();
                            cv.GoodId = pr.ReadByte();
                            cv.State = pr.ReadByte();
                            cv.Flags = pr.ReadByte();
                            cv.Qty = pr.ReadUInt16();
                            cv.EscrowCoins = pr.ReadInt32();
                            cv.DepartTick = pr.ReadInt64();
                            cv.ArriveTick = pr.ReadInt64();
                            into.Caravans[i] = cv;
                        }

                        // Packets
                        for (int i = 0; i < packetCap; i++)
                        {
                            InfoPacket p;
                            p.ActorId = pr.ReadInt32();
                            p.AttributedActorId = pr.ReadInt32();
                            p.VictimId = pr.ReadInt32();
                            p.Node = pr.ReadInt16();
                            p.EventType = pr.ReadByte();
                            p.Hops = pr.ReadByte();
                            p.Severity = pr.ReadSingle();
                            p.Alpha = pr.ReadSingle();
                            p.Confidence = pr.ReadSingle();
                            p.Action = ReadVec4(pr);
                            p.OriginTick = pr.ReadInt64();
                            into.Packets[i] = p;
                        }

                        // Chronicle
                        int chronEraId = pr.ReadInt32();
                        int chronHead = pr.ReadInt32();
                        int chronCount = pr.ReadInt32();
                        byte chronEndingId = pr.ReadByte();
                        int chronCap = pr.ReadInt32();
                        if (chronCap < 0 || chronCap > 100000)
                        {
                            error = "Snapshot chronicle capacity out of range.";
                            return false;
                        }

                        if (into.Chronicle == null)
                        {
                            into.Chronicle = new WorldChronicle(chronCap);
                        }
                        else if (into.Chronicle.Entries == null || into.Chronicle.Entries.Length < chronCap)
                        {
                            into.Chronicle.Entries = new ChronicleEntry[chronCap];
                        }

                        into.Chronicle.EraId = chronEraId;
                        into.Chronicle.Head = chronHead;
                        into.Chronicle.Count = chronCount;
                        into.Chronicle.EndingId = chronEndingId;
                        for (int i = 0; i < chronCap; i++)
                        {
                            ChronicleEntry ce;
                            ce.Tick = pr.ReadInt64();
                            ce.Kind = pr.ReadByte();
                            ce.Pad = pr.ReadByte();
                            ce.Node = pr.ReadInt16();
                            ce.SubjectId = pr.ReadInt32();
                            ce.Value = pr.ReadInt32();
                            into.Chronicle.Entries[i] = ce;
                        }

                        // Verify FNV-1a-64 trailer before committing scalar headers.
                        ulong expectedHash = ReadUInt64LittleEndian(gz);
                        ulong actualHash = hashStream.Hash;
                        if (actualHash != expectedHash)
                        {
                            error = "Snapshot checksum mismatch: expected 0x" + expectedHash.ToString("X16")
                                + ", got 0x" + actualHash.ToString("X16");
                            return false;
                        }

                        into.Rng = rng;
                        into.Clock = clock;
                        into.NodeCount = nodeCount;
                        into.LinkCount = linkCount;
                        into.CharacterCount = charCount;
                        into.EdgeCount = edgeCount;
                        into.PacketHead = packetHead;
                        into.CaravanCount = caravanCount;
                        into.OutsideReserve = outsideReserve;
                        into.MoneySupply = moneySupply;
                    }
                }

                return true;
            }
            catch (EndOfStreamException ex)
            {
                error = "Truncated snapshot stream: " + ex.Message;
                return false;
            }
            catch (InvalidDataException ex)
            {
                error = "Corrupt gzip snapshot data: " + ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = "Snapshot read error: " + ex.Message;
                return false;
            }
        }

        public static bool TryRead(BinaryReader r, SnapshotBuffer into, out string error)
        {
            error = null;
            if (r == null)
            {
                error = "BinaryReader is null.";
                return false;
            }
            if (into == null)
            {
                error = "Target SnapshotBuffer is null.";
                return false;
            }

            try
            {
                uint magic = r.ReadUInt32();
                if (magic != Magic)
                {
                    error = "Bad snapshot magic: 0x" + magic.ToString("X8");
                    return false;
                }

                ushort version = r.ReadUInt16();
                if (version != Version)
                {
                    error = "Unsupported snapshot version: " + version;
                    return false;
                }

                ushort flags = r.ReadUInt16();

                using (GZipStream gz = new GZipStream(r.BaseStream, CompressionMode.Decompress, true))
                {
                    FnvReadStream hashStream = new FnvReadStream(gz);
                    using (BinaryReader pr = new BinaryReader(hashStream, Encoding.UTF8, true))
                    {
                        long headerTick = pr.ReadInt64();
                        RngState rng;
                        rng.WorldSeed = pr.ReadUInt64();
                        rng.Stream = pr.ReadUInt64();

                        SimClock clock;
                        clock.Tick = pr.ReadInt64();
                        clock.JumpTarget = pr.ReadInt64();
                        clock.Accum = pr.ReadDouble();
                        clock.Scale = pr.ReadSingle();
                        clock.Jump = (JumpReason)pr.ReadByte();

                        int nodeCount = pr.ReadInt32();
                        int linkCount = pr.ReadInt32();
                        int charCount = pr.ReadInt32();
                        int edgeCount = pr.ReadInt32();
                        int packetHead = pr.ReadInt32();
                        int outsideReserve = pr.ReadInt32();
                        int moneySupply = pr.ReadInt32();
                        int caravanCount = pr.ReadInt32();
                        int secSlotCount = pr.ReadInt32();
                        int packetCap = pr.ReadInt32();

                        if (nodeCount < 0 || linkCount < 0 || charCount < 0 || edgeCount < 0 ||
                            secSlotCount < 0 || packetCap < 0 || nodeCount > 1024 || charCount > 1000000)
                        {
                            error = "Snapshot header counts out of valid range.";
                            return false;
                        }

                        if (clock.Tick != headerTick)
                        {
                            error = "Snapshot tick header mismatch.";
                            return false;
                        }

                        into.EnsureCapacity(nodeCount, linkCount, charCount, edgeCount, secSlotCount, packetCap, 0);

                        for (int i = 0; i < nodeCount; i++)
                        {
                            into.Nodes[i] = ReadNode(pr);
                        }

                        for (int i = 0; i < linkCount; i++)
                        {
                            WorldLink l;
                            l.A = pr.ReadInt16();
                            l.B = pr.ReadInt16();
                            l.TravelMinutes = pr.ReadUInt16();
                            l.Danger = pr.ReadByte();
                            l.Flags = pr.ReadByte();
                            into.Links[i] = l;
                        }

                        for (int i = 0; i < charCount; i++)
                        {
                            into.Characters[i] = ReadCharacter(pr);
                        }

                        for (int i = 0; i < charCount; i++)
                        {
                            into.PlayerRelations[i] = ReadPlayerRelation(pr);
                        }

                        for (int i = 0; i < charCount; i++)
                        {
                            BlockedGoal g;
                            g.GoalDefId = pr.ReadInt32();
                            g.Blocker = pr.ReadByte();
                            g.Status = pr.ReadByte();
                            g.TargetId = pr.ReadInt16();
                            g.FundsNeeded = pr.ReadInt32();
                            g.DeadlineTick = pr.ReadInt64();
                            g.Progress = pr.ReadSingle();
                            into.Goals[i] = g;
                        }

                        int rumorCount = charCount * SimWorld.RumorSlots;
                        for (int i = 0; i < rumorCount; i++)
                        {
                            TransientRumor rm;
                            rm.PacketIndex = pr.ReadInt32();
                            rm.SubjectId = pr.ReadInt32();
                            rm.Confidence = pr.ReadSingle();
                            rm.HeardTick = pr.ReadInt64();
                            rm.EventType = pr.ReadByte();
                            rm.Hops = pr.ReadByte();
                            rm.Pad = pr.ReadInt16();
                            into.Rumors[i] = rm;
                        }

                        int memCount = charCount * SimWorld.MemorySlots;
                        for (int i = 0; i < memCount; i++)
                        {
                            PermanentMemory pm;
                            pm.EventId = pr.ReadInt32();
                            pm.SubjectId = pr.ReadInt32();
                            pm.Kind = pr.ReadInt16();
                            pm.Valence = pr.ReadInt16();
                            pm.Tick = pr.ReadInt32();
                            into.Memories[i] = pm;
                        }

                        for (int i = 0; i < edgeCount; i++)
                        {
                            RelationshipEdge e;
                            e.SourceId = pr.ReadInt32();
                            e.TargetId = pr.ReadInt32();
                            e.Type = pr.ReadByte();
                            e.Pad = pr.ReadSByte();
                            e.Weight = pr.ReadInt16();
                            into.Edges[i] = e;
                        }

                        int edgeStartLen = charCount + 1;
                        for (int i = 0; i < edgeStartLen; i++)
                        {
                            into.EdgeStart[i] = pr.ReadInt32();
                        }

                        for (int i = 0; i < secSlotCount; i++)
                        {
                            SecuritySlotState s;
                            s.Node = pr.ReadInt16();
                            s.SlotIndex = pr.ReadByte();
                            s.Counters = pr.ReadByte();
                            s.State = pr.ReadByte();
                            s.Pad = pr.ReadByte();
                            s.ReinforcementChar = pr.ReadInt32();
                            s.ActivatedTick = pr.ReadInt64();
                            into.SecuritySlots[i] = s;
                        }

                        if (into.Caravans == null || into.Caravans.Length < caravanCount)
                        {
                            into.Caravans = new CaravanRecord[caravanCount > CaravanSystem.MaxCaravans ? caravanCount : CaravanSystem.MaxCaravans];
                        }
                        for (int i = 0; i < caravanCount; i++)
                        {
                            CaravanRecord cv;
                            cv.CaravanId = pr.ReadInt32();
                            cv.LinkIdx = pr.ReadByte();
                            cv.OriginNode = pr.ReadByte();
                            cv.DestNode = pr.ReadByte();
                            cv.GoodId = pr.ReadByte();
                            cv.State = pr.ReadByte();
                            cv.Flags = pr.ReadByte();
                            cv.Qty = pr.ReadUInt16();
                            cv.EscrowCoins = pr.ReadInt32();
                            cv.DepartTick = pr.ReadInt64();
                            cv.ArriveTick = pr.ReadInt64();
                            into.Caravans[i] = cv;
                        }

                        for (int i = 0; i < packetCap; i++)
                        {
                            InfoPacket p;
                            p.ActorId = pr.ReadInt32();
                            p.AttributedActorId = pr.ReadInt32();
                            p.VictimId = pr.ReadInt32();
                            p.Node = pr.ReadInt16();
                            p.EventType = pr.ReadByte();
                            p.Hops = pr.ReadByte();
                            p.Severity = pr.ReadSingle();
                            p.Alpha = pr.ReadSingle();
                            p.Confidence = pr.ReadSingle();
                            p.Action = ReadVec4(pr);
                            p.OriginTick = pr.ReadInt64();
                            into.Packets[i] = p;
                        }

                        int chronEraId = pr.ReadInt32();
                        int chronHead = pr.ReadInt32();
                        int chronCount = pr.ReadInt32();
                        byte chronEndingId = pr.ReadByte();
                        int chronCap = pr.ReadInt32();
                        if (chronCap < 0 || chronCap > 100000)
                        {
                            error = "Snapshot chronicle capacity out of range.";
                            return false;
                        }

                        if (into.ChronicleEntries == null || into.ChronicleEntries.Length < chronCap)
                        {
                            into.ChronicleEntries = new ChronicleEntry[chronCap];
                        }

                        for (int i = 0; i < chronCap; i++)
                        {
                            ChronicleEntry ce;
                            ce.Tick = pr.ReadInt64();
                            ce.Kind = pr.ReadByte();
                            ce.Pad = pr.ReadByte();
                            ce.Node = pr.ReadInt16();
                            ce.SubjectId = pr.ReadInt32();
                            ce.Value = pr.ReadInt32();
                            into.ChronicleEntries[i] = ce;
                        }

                        ulong expectedHash = ReadUInt64LittleEndian(gz);
                        ulong actualHash = hashStream.Hash;
                        if (actualHash != expectedHash)
                        {
                            error = "Snapshot checksum mismatch: expected 0x" + expectedHash.ToString("X16")
                                + ", got 0x" + actualHash.ToString("X16");
                            return false;
                        }

                        into.Flags = flags;
                        into.Rng = rng;
                        into.Clock = clock;
                        into.NodeCount = nodeCount;
                        into.LinkCount = linkCount;
                        into.CharacterCount = charCount;
                        into.EdgeCount = edgeCount;
                        into.PacketHead = packetHead;
                        into.CaravanCount = caravanCount;
                        into.OutsideReserve = outsideReserve;
                        into.MoneySupply = moneySupply;
                        into.SecuritySlotCount = secSlotCount;
                        into.ChronicleEraId = chronEraId;
                        into.ChronicleHead = chronHead;
                        into.ChronicleCount = chronCount;
                        into.ChronicleEndingId = chronEndingId;
                        into.ChronicleCapacity = chronCap;
                    }
                }

                return true;
            }
            catch (EndOfStreamException ex)
            {
                error = "Truncated snapshot stream: " + ex.Message;
                return false;
            }
            catch (InvalidDataException ex)
            {
                error = "Corrupt gzip snapshot data: " + ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = "Snapshot read error: " + ex.Message;
                return false;
            }
        }

        private static void WriteVec4(BinaryWriter w, in Vec4f v)
        {
            w.Write(v.X);
            w.Write(v.Y);
            w.Write(v.Z);
            w.Write(v.W);
        }

        private static Vec4f ReadVec4(BinaryReader r)
        {
            Vec4f v;
            v.X = r.ReadSingle();
            v.Y = r.ReadSingle();
            v.Z = r.ReadSingle();
            v.W = r.ReadSingle();
            return v;
        }

        private static void WriteBreach(BinaryWriter w, in BreachReport br)
        {
            w.Write(br.Kind);
            w.Write(br.Pad);
            w.Write(br.Zone);
            w.Write(br.ByCharacterId);
            w.Write(br.Tick);
        }

        private static BreachReport ReadBreach(BinaryReader r)
        {
            BreachReport br;
            br.Kind = r.ReadByte();
            br.Pad = r.ReadByte();
            br.Zone = r.ReadInt16();
            br.ByCharacterId = r.ReadInt32();
            br.Tick = r.ReadInt64();
            return br;
        }

        private static void WriteNode(BinaryWriter w, in WorldNodeRecord n)
        {
            w.Write(n.PersistentNodeId);
            w.Write(n.Type);
            w.Write(n.EraId);
            w.Write(n.Flags);
            w.Write(n.PlayableSlot);
            w.Write(n.Stability);
            w.Write(n.LeaderId);
            w.Write(n.VacuumMinutes);
            w.Write(n.P0);
            w.Write(n.P1);
            w.Write(n.P2);
            w.Write(n.P3);
            w.Write(n.P4);
            w.Write(n.P5);
            w.Write(n.RepTrust);
            w.Write(n.RepFear);
            WriteBreach(w, in n.B0);
            WriteBreach(w, in n.B1);
            WriteBreach(w, in n.B2);
            w.Write(n.ExtMilitary);
            w.Write(n.ExtInfluence);
            w.Write(n.ExtEconomy);
            w.Write(n.ExtHostility);
            w.Write(n.MapX);
            w.Write(n.MapY);
            w.Write(n.CharBlockStart);
            w.Write(n.BorderGateNode);
            w.Write(n.SecuritySlotStart);
            w.Write(n.Treasury);
            w.Write(n.Till);
            w.Write(n.StockGrain);
            w.Write(n.StockBread);
            w.Write(n.StockOre);
            w.Write(n.StockTools);
            w.Write(n.StockRemedy);
            w.Write(n.StockMeal);
            w.Write(n.StockTimber);
            w.Write(n.StockSalt);
            w.Write(n.PriceGrain);
            w.Write(n.PriceBread);
            w.Write(n.PriceOre);
            w.Write(n.PriceTools);
            w.Write(n.PriceRemedy);
            w.Write(n.PriceMeal);
            w.Write(n.PriceTimber);
            w.Write(n.PriceSalt);
            w.Write(n.TaxPct);
            w.Write(n.UnpaidDays);
            w.Write(n.PatrolIssuerId);
            w.Write(n.PatrolZone);
            w.Write(n.PatrolReason);
            w.Write(n.PatrolUrgency);
            w.Write(n.PatrolExpiryTick);
        }

        private static WorldNodeRecord ReadNode(BinaryReader r)
        {
            WorldNodeRecord n;
            n.PersistentNodeId = r.ReadInt32();
            n.Type = r.ReadByte();
            n.EraId = r.ReadByte();
            n.Flags = r.ReadByte();
            n.PlayableSlot = r.ReadByte();
            n.Stability = r.ReadSingle();
            n.LeaderId = r.ReadInt32();
            n.VacuumMinutes = r.ReadInt32();
            n.P0 = r.ReadSingle();
            n.P1 = r.ReadSingle();
            n.P2 = r.ReadSingle();
            n.P3 = r.ReadSingle();
            n.P4 = r.ReadSingle();
            n.P5 = r.ReadSingle();
            n.RepTrust = r.ReadSingle();
            n.RepFear = r.ReadSingle();
            n.B0 = ReadBreach(r);
            n.B1 = ReadBreach(r);
            n.B2 = ReadBreach(r);
            n.ExtMilitary = r.ReadSingle();
            n.ExtInfluence = r.ReadSingle();
            n.ExtEconomy = r.ReadSingle();
            n.ExtHostility = r.ReadSingle();
            n.MapX = r.ReadSingle();
            n.MapY = r.ReadSingle();
            n.CharBlockStart = r.ReadInt32();
            n.BorderGateNode = r.ReadInt16();
            n.SecuritySlotStart = r.ReadInt16();
            n.Treasury = r.ReadInt32();
            n.Till = r.ReadInt32();
            n.StockGrain = r.ReadUInt16();
            n.StockBread = r.ReadUInt16();
            n.StockOre = r.ReadUInt16();
            n.StockTools = r.ReadUInt16();
            n.StockRemedy = r.ReadUInt16();
            n.StockMeal = r.ReadUInt16();
            n.StockTimber = r.ReadUInt16();
            n.StockSalt = r.ReadUInt16();
            n.PriceGrain = r.ReadByte();
            n.PriceBread = r.ReadByte();
            n.PriceOre = r.ReadByte();
            n.PriceTools = r.ReadByte();
            n.PriceRemedy = r.ReadByte();
            n.PriceMeal = r.ReadByte();
            n.PriceTimber = r.ReadByte();
            n.PriceSalt = r.ReadByte();
            n.TaxPct = r.ReadByte();
            n.UnpaidDays = r.ReadByte();
            n.PatrolIssuerId = r.ReadInt32();
            n.PatrolZone = r.ReadByte();
            n.PatrolReason = r.ReadByte();
            n.PatrolUrgency = r.ReadByte();
            n.PatrolExpiryTick = r.ReadInt64();
            return n;
        }

        private static void WriteCharacter(BinaryWriter w, in CharacterRecord c)
        {
            w.Write(c.PersistentGuid);
            w.Write(c.CharacterId);
            w.Write(c.HomeNode);
            w.Write(c.CurrentNode);
            w.Write(c.Life);
            w.Write(c.Ai);
            w.Write(c.Profession);
            w.Write(c.Flags);
            w.Write(c.AuthoredPackId);
            WriteVec4(w, in c.Ethics);
            w.Write(c.CBase);
            w.Write(c.Trait0);
            w.Write(c.Trait1);
            w.Write(c.UniversalProf);
            w.Write(c.Skill0);
            w.Write(c.Skill1);
            w.Write(c.Skill2);
            w.Write(c.Passive);
            w.Write(c.ConsItem0);
            w.Write(c.ConsItem1);
            w.Write(c.ConsItem2);
            w.Write(c.ConsItem3);
            w.Write(c.ConsCount0);
            w.Write(c.ConsCount1);
            w.Write(c.ConsCount2);
            w.Write(c.ConsCount3);
            w.Write(c.Hunger);
            w.Write(c.Thirst);
            w.Write(c.Fear);
            w.Write(c.Stress);
            w.Write(c.Despair);
            w.Write(c.Zone);
            w.Write(c.CellX);
            w.Write(c.CellZ);
            w.Write(c.FamilyId);
            w.Write(c.CurrentAction);
            w.Write(c.Coins);
            w.Write(c.FoodPts);
            w.Write(c.WorkMin);
            w.Write(c.ToolDur);
            w.Write(c.JobSite);
            w.Write(c.Energy);
            w.Write(c.LastReason);
            w.Write(c.RumorCount);
            w.Write(c.MemoryCount);
            w.Write(c.DeprivedTicks);
            w.Write(c.LastSimTick);
        }

        private static CharacterRecord ReadCharacter(BinaryReader r)
        {
            CharacterRecord c;
            c.PersistentGuid = r.ReadUInt64();
            c.CharacterId = r.ReadInt32();
            c.HomeNode = r.ReadInt16();
            c.CurrentNode = r.ReadInt16();
            c.Life = r.ReadByte();
            c.Ai = r.ReadByte();
            c.Profession = r.ReadByte();
            c.Flags = r.ReadByte();
            c.AuthoredPackId = r.ReadInt32();
            c.Ethics = ReadVec4(r);
            c.CBase = r.ReadSingle();
            c.Trait0 = r.ReadInt16();
            c.Trait1 = r.ReadInt16();
            c.UniversalProf = r.ReadUInt32();
            c.Skill0 = r.ReadInt16();
            c.Skill1 = r.ReadInt16();
            c.Skill2 = r.ReadInt16();
            c.Passive = r.ReadInt16();
            c.ConsItem0 = r.ReadInt16();
            c.ConsItem1 = r.ReadInt16();
            c.ConsItem2 = r.ReadInt16();
            c.ConsItem3 = r.ReadInt16();
            c.ConsCount0 = r.ReadByte();
            c.ConsCount1 = r.ReadByte();
            c.ConsCount2 = r.ReadByte();
            c.ConsCount3 = r.ReadByte();
            c.Hunger = r.ReadSingle();
            c.Thirst = r.ReadSingle();
            c.Fear = r.ReadSingle();
            c.Stress = r.ReadSingle();
            c.Despair = r.ReadSingle();
            c.Zone = r.ReadInt16();
            c.CellX = r.ReadUInt16();
            c.CellZ = r.ReadUInt16();
            c.FamilyId = r.ReadByte();
            c.CurrentAction = r.ReadByte();
            c.Coins = r.ReadInt32();
            c.FoodPts = r.ReadUInt16();
            c.WorkMin = r.ReadUInt16();
            c.ToolDur = r.ReadByte();
            c.JobSite = r.ReadByte();
            c.Energy = r.ReadSingle();
            c.LastReason = r.ReadByte();
            c.RumorCount = r.ReadByte();
            c.MemoryCount = r.ReadByte();
            c.DeprivedTicks = r.ReadInt32();
            c.LastSimTick = r.ReadInt64();
            return c;
        }

        private static void WritePlayerRelation(BinaryWriter w, in PlayerRelationRecord p)
        {
            w.Write(p.IInit);
            w.Write(p.TDeep);
            w.Write(p.BFaith);
            w.Write(p.PPenalty);
            WriteVec4(w, in p.PerceivedEthics);
            w.Write(p.LastSFriend);
            w.Write(p.LastKBetray);
            w.Write(p.SpamCounter);
            w.Write(p.Bond);
            w.Write(p.PlotProgress);
            w.Write(p.Clue0);
            w.Write(p.Clue1);
            w.Write(p.Clue2);
            w.Write(p.Clue3);
            w.Write(p.LastInteractionTick);
        }

        private static PlayerRelationRecord ReadPlayerRelation(BinaryReader r)
        {
            PlayerRelationRecord p;
            p.IInit = r.ReadSingle();
            p.TDeep = r.ReadSingle();
            p.BFaith = r.ReadSingle();
            p.PPenalty = r.ReadSingle();
            p.PerceivedEthics = ReadVec4(r);
            p.LastSFriend = r.ReadSingle();
            p.LastKBetray = r.ReadSingle();
            p.SpamCounter = r.ReadUInt16();
            p.Bond = r.ReadByte();
            p.PlotProgress = r.ReadByte();
            p.Clue0 = r.ReadInt16();
            p.Clue1 = r.ReadInt16();
            p.Clue2 = r.ReadInt16();
            p.Clue3 = r.ReadInt16();
            p.LastInteractionTick = r.ReadInt64();
            return p;
        }

        private static void WriteUInt64LittleEndian(Stream s, ulong v)
        {
            for (int i = 0; i < 8; i++)
            {
                s.WriteByte((byte)((v >> (i * 8)) & 0xFFUL));
            }
        }

        private static ulong ReadUInt64LittleEndian(Stream s)
        {
            ulong result = 0UL;
            for (int i = 0; i < 8; i++)
            {
                int b = s.ReadByte();
                if (b < 0)
                {
                    throw new EndOfStreamException("Unexpected end of stream reading trailer.");
                }
                result |= ((ulong)b) << (i * 8);
            }
            return result;
        }

        private sealed class FnvWriteStream : Stream
        {
            private readonly Stream _inner;
            public ulong Hash;

            public FnvWriteStream(Stream inner)
            {
                _inner = inner;
                Hash = FnvOffsetBasis;
            }

            public override bool CanRead { get { return false; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return true; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override void Flush()
            {
                _inner.Flush();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                ulong h = Hash;
                int end = offset + count;
                for (int i = offset; i < end; i++)
                {
                    h ^= buffer[i];
                    h *= FnvPrime;
                }
                Hash = h;
                _inner.Write(buffer, offset, count);
            }
        }

        private sealed class FnvReadStream : Stream
        {
            private readonly Stream _inner;
            public ulong Hash;

            public FnvReadStream(Stream inner)
            {
                _inner = inner;
                Hash = FnvOffsetBasis;
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override void Flush()
            {
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int read = _inner.Read(buffer, offset, count);
                if (read > 0)
                {
                    ulong h = Hash;
                    int end = offset + read;
                    for (int i = offset; i < end; i++)
                    {
                        h ^= buffer[i];
                        h *= FnvPrime;
                    }
                    Hash = h;
                }
                return read;
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }
        }
    }
}
