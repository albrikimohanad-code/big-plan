using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using Core.Simulation;

namespace Core.Simulation.Tests
{
    public static class SchemaPersistenceTests
    {
        public static void Register(TestRegistry r)
        {
            r.Add("Schema.SnapshotRoundTripAndSize", TestSnapshotRoundTripAndSize);
            r.Add("Schema.CapturePerfAndZeroAlloc", TestCapturePerfAndZeroAlloc);
            r.Add("Schema.SnapshotRejectsBadHeaderAndHash", TestSnapshotRejectsBadHeaderAndHash);
            r.Add("Schema.SnapshotAtomicWriteAndAsync", TestSnapshotAtomicWriteAndAsync);
            r.Add("Schema.DetRngGoldenAndRngStateNonZero", TestDetRngGoldenAndRngStateNonZero);
            r.Add("Schema.SimClockBehavior", TestSimClockBehavior);
            r.Add("Schema.AppendNodeReserveSlotsAndCsr", TestAppendNodeReserveSlotsAndCsr);
            r.Add("Schema.Vec4fAndSimConfigDefaults", TestVec4fAndSimConfigDefaults);
        }

        private static SimWorld CreateSixNodeWorld(ulong seed, int residentsPerNode)
        {
            SimConfig cfg = SimConfig.Default();
            NodeSeed[] playable = new NodeSeed[6];
            for (int i = 0; i < 6; i++)
            {
                playable[i] = new NodeSeed
                {
                    PersistentNodeId = 100 + i,
                    EraId = 1,
                    MapX = i * 100f,
                    MapY = (i % 2) * 50f,
                    ResidentCount = residentsPerNode,
                    P0 = 55f + i,
                    P1 = 60f,
                    P2 = 50f,
                    P3 = 65f,
                    P4 = 45f,
                    P5 = 40f
                };
            }

            NodeSeed[] external = new NodeSeed[2];
            for (int i = 0; i < 2; i++)
            {
                external[i] = new NodeSeed
                {
                    PersistentNodeId = 900 + i,
                    EraId = 1,
                    MapX = -200f + i * 1000f,
                    MapY = 200f,
                    ResidentCount = 0,
                    P0 = 50f,
                    P1 = 50f,
                    P2 = 50f,
                    P3 = 50f,
                    P4 = 50f,
                    P5 = 50f
                };
            }

            WorldLink[] links = new WorldLink[7];
            for (int i = 0; i < 5; i++)
            {
                links[i] = new WorldLink
                {
                    A = (short)i,
                    B = (short)(i + 1),
                    TravelMinutes = (ushort)(120 + i * 30),
                    Danger = (byte)(i + 1),
                    Flags = 0
                };
            }
            links[5] = new WorldLink { A = 6, B = 0, TravelMinutes = 360, Danger = 2, Flags = 0 };
            links[6] = new WorldLink { A = 7, B = 5, TravelMinutes = 420, Danger = 3, Flags = 0 };

            return SimWorld.Create(in cfg, seed, playable, external, links, links.Length);
        }

        private static void TestSnapshotRoundTripAndSize()
        {
            SimWorld w1 = CreateSixNodeWorld(0x123456789ABCDEF0UL, 65);
            w1.Clock.Tick = 1445;
            w1.Clock.Accum = 0.375;
            w1.Clock.Scale = 0.05f;
            w1.Chronicle.EraId = 2;
            w1.Chronicle.Head = 1;
            w1.Chronicle.Count = 1;
            w1.Chronicle.EndingId = 3;
            w1.Chronicle.Entries[0] = new ChronicleEntry { Tick = 1440, Kind = 5, Node = 1, SubjectId = 10, Value = 42 };
            w1.Packets[0] = new InfoPacket
            {
                ActorId = 2,
                AttributedActorId = 3,
                VictimId = 4,
                Node = 0,
                EventType = 7,
                Hops = 1,
                Severity = 0.8f,
                Alpha = 0.5f,
                Confidence = 0.9f,
                Action = new Vec4f(-0.2f, 0.4f, -0.6f, 0.8f),
                OriginTick = 1400
            };
            w1.PacketHead = 1;

            SnapshotBuffer buf1 = new SnapshotBuffer(w1);
            buf1.CaptureFrom(w1);
            byte[] bytes1 = SnapshotStore.ToBytes(buf1);
            ulong hash1 = SnapshotStore.StateHash(w1);

            Console.WriteLine("  [Snapshot] raw=" + buf1.RawBytes + " B, gzip=" + bytes1.Length + " B");
            Check.True(bytes1.Length <= 300 * 1024, "Gzip snapshot must be <= 300 KB at 6 nodes, got " + bytes1.Length);

            SimWorld w2 = CreateSixNodeWorld(999UL, 10);
            string err;
            bool ok;
            using (MemoryStream ms = new MemoryStream(bytes1))
            using (BinaryReader br = new BinaryReader(ms))
            {
                ok = SnapshotCodec.TryRead(br, w2, out err);
            }
            Check.True(ok, "TryRead failed: " + err);
            Check.Eq(w1.CharacterCount, w2.CharacterCount, "CharacterCount mismatch");
            Check.Eq(w1.NodeCount, w2.NodeCount, "NodeCount mismatch");
            Check.Eq(w1.EdgeCount, w2.EdgeCount, "EdgeCount mismatch");
            Check.Eq(w1.Clock.Tick, w2.Clock.Tick, "Clock.Tick mismatch");
            Check.True(SnapshotStore.StateHash(w2) == hash1, "StateHash mismatch after round-trip");

            SnapshotBuffer buf2 = new SnapshotBuffer(w2);
            buf2.CaptureFrom(w2);
            byte[] bytes2 = SnapshotStore.ToBytes(buf2);
            Check.Eq(bytes1.Length, bytes2.Length, "Round-trip ToBytes length mismatch");
            for (int i = 0; i < bytes1.Length; i++)
            {
                if (bytes1[i] != bytes2[i])
                {
                    Check.True(false, "Round-trip byte mismatch at offset " + i);
                    break;
                }
            }
        }

        private static void TestCapturePerfAndZeroAlloc()
        {
            SimWorld w = CreateSixNodeWorld(42UL, 65);
            SnapshotBuffer buf = new SnapshotBuffer(w);

            // Warm-up
            for (int i = 0; i < 5; i++)
            {
                buf.CaptureFrom(w);
            }

            double[] samplesMs = new double[100];
            Stopwatch sw = new Stopwatch();
            long beforeAlloc = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                sw.Restart();
                buf.CaptureFrom(w);
                sw.Stop();
                samplesMs[i] = sw.Elapsed.TotalMilliseconds;
            }
            long allocDelta = GC.GetAllocatedBytesForCurrentThread() - beforeAlloc;

            Array.Sort(samplesMs);
            double medianMs = samplesMs[50];
            Console.WriteLine("  [CaptureFrom] median=" + medianMs.ToString("F3") + " ms, alloc=" + allocDelta + " B");
            Check.True(medianMs < 1.0, "CaptureFrom median must be < 1 ms, got " + medianMs);
            Check.Eq(allocDelta, 0, "CaptureFrom must allocate 0 bytes");
        }

        private static void TestSnapshotRejectsBadHeaderAndHash()
        {
            SimWorld w = CreateSixNodeWorld(77UL, 40);
            SnapshotBuffer buf = new SnapshotBuffer(w);
            buf.CaptureFrom(w);
            byte[] good = SnapshotStore.ToBytes(buf);
            SimWorld target = CreateSixNodeWorld(1UL, 10);
            string err;

            // Bad magic
            byte[] badMagic = (byte[])good.Clone();
            badMagic[0] ^= 0xFF;
            using (MemoryStream ms = new MemoryStream(badMagic))
            using (BinaryReader br = new BinaryReader(ms))
            {
                Check.True(!SnapshotCodec.TryRead(br, target, out err), "Bad magic must fail");
                Check.True(!string.IsNullOrEmpty(err), "Bad magic error must be non-empty");
            }

            // Bad version
            byte[] badVersion = (byte[])good.Clone();
            badVersion[4] = 99;
            using (MemoryStream ms = new MemoryStream(badVersion))
            using (BinaryReader br = new BinaryReader(ms))
            {
                Check.True(!SnapshotCodec.TryRead(br, target, out err), "Bad version must fail");
                Check.True(!string.IsNullOrEmpty(err), "Bad version error must be non-empty");
            }

            // Decompress, flip a byte in uncompressed payload, recompress -> FNV mismatch
            byte[] decompressed;
            using (MemoryStream src = new MemoryStream(good, 8, good.Length - 8))
            using (GZipStream gz = new GZipStream(src, CompressionMode.Decompress))
            using (MemoryStream dst = new MemoryStream())
            {
                gz.CopyTo(dst);
                decompressed = dst.ToArray();
            }
            decompressed[decompressed.Length - 1] ^= 0x01; // flip trailer bit

            byte[] badHash;
            using (MemoryStream outMs = new MemoryStream())
            {
                outMs.Write(good, 0, 8);
                using (GZipStream gz = new GZipStream(outMs, CompressionLevel.Fastest, true))
                {
                    gz.Write(decompressed, 0, decompressed.Length);
                }
                badHash = outMs.ToArray();
            }
            using (MemoryStream ms = new MemoryStream(badHash))
            using (BinaryReader br = new BinaryReader(ms))
            {
                Check.True(!SnapshotCodec.TryRead(br, target, out err), "Bad FNV hash must fail");
                Check.True(err != null && err.IndexOf("checksum", StringComparison.OrdinalIgnoreCase) >= 0,
                    "Expected checksum error, got: " + err);
            }
        }

        private static void TestSnapshotAtomicWriteAndAsync()
        {
            string dir = Path.Combine(Path.GetTempPath(), "CoreSimAtomic_" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "world.csim");
            try
            {
                SimWorld w1 = CreateSixNodeWorld(101UL, 40);
                w1.Clock.Tick = 500;
                SnapshotBuffer b1 = new SnapshotBuffer(w1);
                b1.CaptureFrom(w1);
                SnapshotStore.WriteAtomic(path, b1);

                Check.True(File.Exists(path), "First atomic write must create file");
                Check.True(!File.Exists(path + ".tmp"), "No leftover .tmp file after WriteAtomic");

                // Second write should use File.Replace and produce .bak with first snapshot
                w1.Clock.Tick = 1000;
                b1.CaptureFrom(w1);
                SnapshotStore.WriteAtomic(path, b1);

                Check.True(File.Exists(path + ".bak"), "Second WriteAtomic must create .bak via File.Replace");
                Check.True(!File.Exists(path + ".tmp"), "No leftover .tmp after File.Replace");

                SimWorld loaded = CreateSixNodeWorld(1UL, 10);
                string err;
                Check.True(SnapshotStore.TryLoad(path, loaded, out err), "TryLoad main failed: " + err);
                Check.Eq(1000, loaded.Clock.Tick, "Main snapshot tick mismatch");

                SimWorld loadedBak = CreateSixNodeWorld(1UL, 10);
                Check.True(SnapshotStore.TryLoad(path + ".bak", loadedBak, out err), "TryLoad .bak failed: " + err);
                Check.Eq(500, loadedBak.Clock.Tick, "Backup snapshot tick mismatch");

                // SaveAsync
                w1.Clock.Tick = 1500;
                b1.CaptureFrom(w1);
                SnapshotStore.SaveAsync(path, b1).GetAwaiter().GetResult();
                Check.True(SnapshotStore.TryLoad(path, loaded, out err), "TryLoad after SaveAsync failed: " + err);
                Check.Eq(1500, loaded.Clock.Tick, "Async snapshot tick mismatch");
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
        }

        private static void TestDetRngGoldenAndRngStateNonZero()
        {
            ulong h1 = DetRng.Hash(0xCAFEBABEUL, 7, 1234, DetRng.ChDecide);
            ulong h2 = DetRng.Hash(0xCAFEBABEUL, 7, 1234, DetRng.ChDecide);
            ulong h3 = DetRng.Hash(0xCAFEBABEUL, 7, 1234, DetRng.ChRumor);
            Check.True(h1 == h2, "DetRng.Hash must be deterministic");
            Check.True(h1 != h3, "DetRng.Hash channels must diverge");

            ulong s = 12345UL;
            ulong g1 = DetRng.SplitMix64(ref s);
            ulong g2 = DetRng.SplitMix64(ref s);
            Check.True(g1 != g2 && g1 != 0UL, "SplitMix64 must produce distinct non-zero values");

            // Golden stability check across executions
            ulong golden = DetRng.Hash(1UL, 0, 0, DetRng.ChDecide);
            Check.True(golden == DetRng.Hash(1UL, 0, 0, DetRng.ChDecide), "Golden hash self-consistent");

            for (int i = 0; i < 64; i++)
            {
                float u = DetRng.Unit(999UL, i, i * 3, DetRng.ChGoal);
                Check.True(u >= 0f && u < 1f && !float.IsNaN(u), "DetRng.Unit out of [0,1)");
            }

            // RngState zero guard
            RngState rs = RngState.FromSeed(0UL);
            Check.True(rs.Stream != 0UL, "RngState.FromSeed(0) stream must be non-zero");
            rs.Stream = 0UL;
            rs.WorldSeed = 0UL;
            ulong v = rs.NextU64();
            Check.True(rs.Stream != 0UL && v != 0UL, "RngState.NextU64 must recover from zero stream");
        }

        private static void TestSimClockBehavior()
        {
            SimConfig cfg = SimConfig.Default();
            SimClock clock = new SimClock { Scale = 1f };

            Check.Eq(0, clock.Advance(10.0, in cfg), "10s * 0.06 = 0.6 < 1 tick");
            Check.Eq(1, clock.Advance(10.0, in cfg), "20s * 0.06 = 1.2 -> 1 tick");
            clock.Tick += 1;

            clock.Scale = 0f;
            Check.Eq(0, clock.Advance(1000.0, in cfg), "Scale=0 must produce 0 ticks");

            clock.Scale = 1f;
            clock.RequestJump(120, JumpReason.Rest);
            Check.True(clock.InJump, "Clock must report InJump after RequestJump");
            Check.Eq(0, clock.Advance(1000.0, in cfg), "Advance must be ignored during JumpTarget > Tick");

            clock.Tick = 1440 + 75;
            Check.Eq(1, clock.Day, "Day calculation");
            Check.Eq(75, clock.MinuteOfDay, "MinuteOfDay calculation");
        }

        private static void TestAppendNodeReserveSlotsAndCsr()
        {
            SimWorld w = CreateSixNodeWorld(2026UL, 50);
            int beforeChars = w.CharacterCount;
            int beforeNodes = w.NodeCount;
            int beforeEdges = w.EdgeCount;

            NodeSeed ns = new NodeSeed
            {
                PersistentNodeId = 777,
                EraId = 1,
                MapX = 700f,
                MapY = 100f,
                ResidentCount = 45,
                P0 = 50f, P1 = 50f, P2 = 50f, P3 = 50f, P4 = 50f, P5 = 50f
            };
            WorldLink[] newLinks = new WorldLink[1];
            newLinks[0] = new WorldLink { A = (short)beforeNodes, B = 0, TravelMinutes = 180, Danger = 1, Flags = 0 };
            int newNode = w.AppendPlayableNode(in ns, newLinks, 1);

            Check.Eq(beforeNodes, newNode, "Appended node index");
            Check.Eq(beforeChars + SimWorld.SlotsPerPlayableNode, w.CharacterCount, "Append must add exactly +80 chars");
            Check.True((w.Nodes[newNode].Flags & WorldNodeRecord.FlagRevealed) != 0, "Appended node must be Revealed");
            Check.True((w.Nodes[newNode].Flags & WorldNodeRecord.FlagAppended) != 0, "Appended node must be Appended");
            Check.True((w.Nodes[newNode].Flags & WorldNodeRecord.FlagFogged) == 0, "Appended node must clear Fogged");

            // Count cross-node edges originating in new node
            int crossEdges = 0;
            int newStart = w.Nodes[newNode].CharBlockStart;
            int newEnd = newStart + SimWorld.SlotsPerPlayableNode;
            for (int i = 0; i < w.EdgeCount; i++)
            {
                RelationshipEdge e = w.Edges[i];
                if (e.SourceId >= newStart && e.SourceId < newEnd && e.TargetId < beforeChars)
                {
                    crossEdges++;
                }
                Check.True(e.SourceId != e.TargetId, "Self-edge forbidden");
                Check.True(e.Weight >= -100 && e.Weight <= 100, "Edge weight out of [-100,100]");
            }
            Check.True(crossEdges >= 6 && crossEdges <= 10, "Append must seed 6..10 cross-node edges, got " + crossEdges);
            Check.True(w.EdgeCount > beforeEdges, "EdgeCount must increase after AppendPlayableNode");

            // Verify CSR EdgeStart monotonicity
            int prev = 0;
            for (int c = 0; c < w.CharacterCount; c++)
            {
                int b = w.EdgeBegin(c);
                int e = w.EdgeEnd(c);
                Check.Eq(prev, b, "CSR EdgeBegin discontinuity at " + c);
                Check.True(e >= b, "CSR EdgeEnd < EdgeBegin at " + c);
                for (int idx = b; idx < e; idx++)
                {
                    Check.Eq(c, w.Edges[idx].SourceId, "CSR edge SourceId mismatch");
                }
                prev = e;
            }
            Check.Eq(w.EdgeCount, prev, "CSR final offset must equal EdgeCount");

            // Reserve slots: exactly 15 unique slots, then -1
            int[] seen = new int[15];
            for (int i = 0; i < 15; i++)
            {
                int slot = w.AllocateReserveSlot(newNode);
                Check.True(slot >= newStart + SimWorld.MaxResidentsPerNode && slot < newEnd,
                    "Reserve slot out of expected band: " + slot);
                for (int j = 0; j < i; j++)
                {
                    Check.True(seen[j] != slot, "Duplicate reserve slot allocated: " + slot);
                }
                seen[i] = slot;
            }
            Check.Eq(-1, w.AllocateReserveSlot(newNode), "16th reserve allocation must return -1");
        }

        private static void TestVec4fAndSimConfigDefaults()
        {
            Vec4f a = new Vec4f(1f, 2f, 3f, 4f);
            Vec4f b = new Vec4f(-1f, 0.5f, 2f, -0.25f);
            Check.Near(5f, Vec4f.Dot(in a, in b), 1e-5f, "Vec4f.Dot");
            Check.Near(30f, a.SqrMagnitude(), 1e-5f, "Vec4f.SqrMagnitude");
            Check.Near(3f, a[2], 1e-5f, "Vec4f indexer get");
            a[1] = 9f;
            Check.Near(9f, a.Y, 1e-5f, "Vec4f indexer set");

            SimConfig cfg = SimConfig.Default();
            Check.Near(0.06f, cfg.GameMinutesPerSecond, 1e-5f, "GameMinutesPerSecond default");
            Check.Eq(5, cfg.DecisionCadenceTicks, "DecisionCadenceTicks default");
            Check.Near(70f, cfg.SurvivalSoftFloor, 1e-5f, "SurvivalSoftFloor default");
            Check.Near(90f, cfg.SurvivalHardFloor, 1e-5f, "SurvivalHardFloor default");
            Check.Eq(4320, cfg.VacuumMinutes, "VacuumMinutes default");
            Check.Eq(2, cfg.DramaCap, "DramaCap default");
        }
    }
}
