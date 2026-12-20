using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Core.Simulation
{
    public struct SnapshotLoadResult
    {
        public bool Success;
        public string Error;
    }

    public static class SnapshotStore
    {
        public static void WriteAtomic(string path, SnapshotBuffer b)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Path is null or empty.", "path");
            if (b == null) throw new ArgumentNullException("b");

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmpPath = path + ".tmp";
            string bakPath = path + ".bak";

            using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                using (BinaryWriter bw = new BinaryWriter(fs, Encoding.UTF8, true))
                {
                    SnapshotCodec.Write(bw, b);
                    bw.Flush();
                }
                fs.Flush(true);
            }

            if (File.Exists(path))
            {
                File.Replace(tmpPath, path, bakPath, true);
            }
            else
            {
                File.Move(tmpPath, path);
            }
        }

        public static Task SaveAsync(string path, SnapshotBuffer b)
        {
            return Task.Run(() => WriteAtomic(path, b));
        }

        public static bool TryLoad(string path, SimWorld into, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(path))
            {
                error = "Path is null or empty.";
                return false;
            }
            if (!File.Exists(path))
            {
                error = "Snapshot file not found: " + path;
                return false;
            }

            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader br = new BinaryReader(fs, Encoding.UTF8, false))
                {
                    return SnapshotCodec.TryRead(br, into, out error);
                }
            }
            catch (Exception ex)
            {
                error = "Failed to open snapshot: " + ex.Message;
                return false;
            }
        }

        public static bool TryLoadBuffer(string path, SnapshotBuffer into, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(path))
            {
                error = "Path is null or empty.";
                return false;
            }
            if (into == null)
            {
                error = "Target SnapshotBuffer is null.";
                return false;
            }
            if (!File.Exists(path))
            {
                error = "Snapshot file not found: " + path;
                return false;
            }

            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader br = new BinaryReader(fs, Encoding.UTF8, false))
                {
                    return SnapshotCodec.TryRead(br, into, out error);
                }
            }
            catch (Exception ex)
            {
                error = "Failed to open snapshot: " + ex.Message;
                return false;
            }
        }

        public static Task<SnapshotLoadResult> LoadBufferAsync(string path, SnapshotBuffer into)
        {
            return Task.Run(() =>
            {
                string err;
                bool ok = TryLoadBuffer(path, into, out err);
                return new SnapshotLoadResult { Success = ok, Error = err };
            });
        }

        public static byte[] ToBytes(SnapshotBuffer b)
        {
            if (b == null) throw new ArgumentNullException("b");
            using (MemoryStream ms = new MemoryStream(65536))
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                SnapshotCodec.Write(bw, b);
                bw.Flush();
                return ms.ToArray();
            }
        }

        public static ulong StateHash(SimWorld w)
        {
            if (w == null) throw new ArgumentNullException("w");

            ulong h = SnapshotCodec.FnvOffsetBasis;

            MixU64(ref h, w.Rng.WorldSeed);
            MixU64(ref h, w.Rng.Stream);
            MixI64(ref h, w.Clock.Tick);
            MixI64(ref h, w.Clock.JumpTarget);
            MixF64(ref h, w.Clock.Accum);
            MixF32(ref h, w.Clock.Scale);
            MixU8(ref h, (byte)w.Clock.Jump);

            MixI32(ref h, w.NodeCount);
            MixI32(ref h, w.LinkCount);
            MixI32(ref h, w.CharacterCount);
            MixI32(ref h, w.EdgeCount);
            MixI32(ref h, w.PacketHead);
            MixI32(ref h, w.CaravanCount);
            MixI32(ref h, w.OutsideReserve);
            MixI32(ref h, w.MoneySupply);

            for (int i = 0; i < w.NodeCount; i++)
            {
                ref WorldNodeRecord n = ref w.Nodes[i];
                MixI32(ref h, n.PersistentNodeId);
                MixU8(ref h, n.Type);
                MixU8(ref h, n.EraId);
                MixU8(ref h, n.Flags);
                MixU8(ref h, n.PlayableSlot);
                MixF32(ref h, n.Stability);
                MixI32(ref h, n.LeaderId);
                MixI32(ref h, n.VacuumMinutes);
                MixF32(ref h, n.P0);
                MixF32(ref h, n.P1);
                MixF32(ref h, n.P2);
                MixF32(ref h, n.P3);
                MixF32(ref h, n.P4);
                MixF32(ref h, n.P5);
                MixF32(ref h, n.RepTrust);
                MixF32(ref h, n.RepFear);
                MixBreach(ref h, in n.B0);
                MixBreach(ref h, in n.B1);
                MixBreach(ref h, in n.B2);
                MixF32(ref h, n.ExtMilitary);
                MixF32(ref h, n.ExtInfluence);
                MixF32(ref h, n.ExtEconomy);
                MixF32(ref h, n.ExtHostility);
                MixF32(ref h, n.MapX);
                MixF32(ref h, n.MapY);
                MixI32(ref h, n.CharBlockStart);
                MixI16(ref h, n.BorderGateNode);
                MixI16(ref h, n.SecuritySlotStart);
                MixI32(ref h, n.Treasury);
                MixI32(ref h, n.Till);
                MixU16(ref h, n.StockGrain);
                MixU16(ref h, n.StockBread);
                MixU16(ref h, n.StockOre);
                MixU16(ref h, n.StockTools);
                MixU16(ref h, n.StockRemedy);
                MixU16(ref h, n.StockMeal);
                MixU16(ref h, n.StockTimber);
                MixU16(ref h, n.StockSalt);
                MixU8(ref h, n.PriceGrain);
                MixU8(ref h, n.PriceBread);
                MixU8(ref h, n.PriceOre);
                MixU8(ref h, n.PriceTools);
                MixU8(ref h, n.PriceRemedy);
                MixU8(ref h, n.PriceMeal);
                MixU8(ref h, n.PriceTimber);
                MixU8(ref h, n.PriceSalt);
                MixU8(ref h, n.TaxPct);
                MixU8(ref h, n.UnpaidDays);
                MixI32(ref h, n.PatrolIssuerId);
                MixU8(ref h, n.PatrolZone);
                MixU8(ref h, n.PatrolReason);
                MixU8(ref h, n.PatrolUrgency);
                MixI64(ref h, n.PatrolExpiryTick);
            }

            for (int i = 0; i < w.CaravanCount; i++)
            {
                ref CaravanRecord cv = ref w.Caravans[i];
                MixI32(ref h, cv.CaravanId);
                MixU8(ref h, cv.LinkIdx);
                MixU8(ref h, cv.OriginNode);
                MixU8(ref h, cv.DestNode);
                MixU8(ref h, cv.GoodId);
                MixU8(ref h, cv.State);
                MixU8(ref h, cv.Flags);
                MixU16(ref h, cv.Qty);
                MixI32(ref h, cv.EscrowCoins);
                MixI64(ref h, cv.DepartTick);
                MixI64(ref h, cv.ArriveTick);
            }

            for (int i = 0; i < w.LinkCount; i++)
            {
                ref WorldLink l = ref w.Links[i];
                MixI16(ref h, l.A);
                MixI16(ref h, l.B);
                MixU16(ref h, l.TravelMinutes);
                MixU8(ref h, l.Danger);
                MixU8(ref h, l.Flags);
            }

            for (int i = 0; i < w.CharacterCount; i++)
            {
                ref CharacterRecord c = ref w.Characters[i];
                MixU64(ref h, c.PersistentGuid);
                MixI32(ref h, c.CharacterId);
                MixI16(ref h, c.HomeNode);
                MixI16(ref h, c.CurrentNode);
                MixU8(ref h, c.Life);
                MixU8(ref h, c.Ai);
                MixU8(ref h, c.Profession);
                MixU8(ref h, c.Flags);
                MixI32(ref h, c.AuthoredPackId);
                MixVec4(ref h, in c.Ethics);
                MixF32(ref h, c.CBase);
                MixI16(ref h, c.Trait0);
                MixI16(ref h, c.Trait1);
                MixU32(ref h, c.UniversalProf);
                MixI16(ref h, c.Skill0);
                MixI16(ref h, c.Skill1);
                MixI16(ref h, c.Skill2);
                MixI16(ref h, c.Passive);
                MixI16(ref h, c.ConsItem0);
                MixI16(ref h, c.ConsItem1);
                MixI16(ref h, c.ConsItem2);
                MixI16(ref h, c.ConsItem3);
                MixU8(ref h, c.ConsCount0);
                MixU8(ref h, c.ConsCount1);
                MixU8(ref h, c.ConsCount2);
                MixU8(ref h, c.ConsCount3);
                MixF32(ref h, c.Hunger);
                MixF32(ref h, c.Thirst);
                MixF32(ref h, c.Fear);
                MixF32(ref h, c.Stress);
                MixF32(ref h, c.Despair);
                MixI16(ref h, c.Zone);
                MixU16(ref h, c.CellX);
                MixU16(ref h, c.CellZ);
                MixU8(ref h, c.FamilyId);
                MixU8(ref h, c.CurrentAction);
                MixI32(ref h, c.Coins);
                MixU16(ref h, c.FoodPts);
                MixU16(ref h, c.WorkMin);
                MixU8(ref h, c.ToolDur);
                MixU8(ref h, c.JobSite);
                MixF32(ref h, c.Energy);
                MixU8(ref h, c.LastReason);
                MixU8(ref h, c.RumorCount);
                MixU8(ref h, c.MemoryCount);
                MixI32(ref h, c.DeprivedTicks);
                MixI64(ref h, c.LastSimTick);
            }

            for (int i = 0; i < w.CharacterCount; i++)
            {
                ref PlayerRelationRecord p = ref w.PlayerRelations[i];
                MixF32(ref h, p.IInit);
                MixF32(ref h, p.TDeep);
                MixF32(ref h, p.BFaith);
                MixF32(ref h, p.PPenalty);
                MixVec4(ref h, in p.PerceivedEthics);
                MixF32(ref h, p.LastSFriend);
                MixF32(ref h, p.LastKBetray);
                MixU16(ref h, p.SpamCounter);
                MixU8(ref h, p.Bond);
                MixU8(ref h, p.PlotProgress);
                MixI16(ref h, p.Clue0);
                MixI16(ref h, p.Clue1);
                MixI16(ref h, p.Clue2);
                MixI16(ref h, p.Clue3);
                MixI64(ref h, p.LastInteractionTick);
            }

            for (int i = 0; i < w.CharacterCount; i++)
            {
                ref BlockedGoal g = ref w.Goals[i];
                MixI32(ref h, g.GoalDefId);
                MixU8(ref h, g.Blocker);
                MixU8(ref h, g.Status);
                MixI16(ref h, g.TargetId);
                MixI32(ref h, g.FundsNeeded);
                MixI64(ref h, g.DeadlineTick);
                MixF32(ref h, g.Progress);
            }

            int rc = w.CharacterCount * SimWorld.RumorSlots;
            for (int i = 0; i < rc; i++)
            {
                ref TransientRumor rm = ref w.Rumors[i];
                MixI32(ref h, rm.PacketIndex);
                MixI32(ref h, rm.SubjectId);
                MixF32(ref h, rm.Confidence);
                MixI64(ref h, rm.HeardTick);
                MixU8(ref h, rm.EventType);
                MixU8(ref h, rm.Hops);
                MixI16(ref h, rm.Pad);
            }

            int mc = w.CharacterCount * SimWorld.MemorySlots;
            for (int i = 0; i < mc; i++)
            {
                ref PermanentMemory pm = ref w.Memories[i];
                MixI32(ref h, pm.EventId);
                MixI32(ref h, pm.SubjectId);
                MixI16(ref h, pm.Kind);
                MixI16(ref h, pm.Valence);
                MixI32(ref h, pm.Tick);
            }

            for (int i = 0; i < w.EdgeCount; i++)
            {
                ref RelationshipEdge e = ref w.Edges[i];
                MixI32(ref h, e.SourceId);
                MixI32(ref h, e.TargetId);
                MixU8(ref h, e.Type);
                MixU8(ref h, unchecked((byte)e.Pad));
                MixI16(ref h, e.Weight);
            }

            for (int i = 0; i <= w.CharacterCount; i++)
            {
                MixI32(ref h, w.EdgeStart[i]);
            }

            int sc = w.NodeCount * SimWorld.SecuritySlotsPerNode;
            for (int i = 0; i < sc; i++)
            {
                ref SecuritySlotState s = ref w.SecuritySlots[i];
                MixI16(ref h, s.Node);
                MixU8(ref h, s.SlotIndex);
                MixU8(ref h, s.Counters);
                MixU8(ref h, s.State);
                MixU8(ref h, s.Pad);
                MixI32(ref h, s.ReinforcementChar);
                MixI64(ref h, s.ActivatedTick);
            }

            int pc = w.Packets != null ? w.Packets.Length : 0;
            for (int i = 0; i < pc; i++)
            {
                ref InfoPacket p = ref w.Packets[i];
                MixI32(ref h, p.ActorId);
                MixI32(ref h, p.AttributedActorId);
                MixI32(ref h, p.VictimId);
                MixI16(ref h, p.Node);
                MixU8(ref h, p.EventType);
                MixU8(ref h, p.Hops);
                MixF32(ref h, p.Severity);
                MixF32(ref h, p.Alpha);
                MixF32(ref h, p.Confidence);
                MixVec4(ref h, in p.Action);
                MixI64(ref h, p.OriginTick);
            }

            if (w.Chronicle != null)
            {
                MixI32(ref h, w.Chronicle.EraId);
                MixI32(ref h, w.Chronicle.Head);
                MixI32(ref h, w.Chronicle.Count);
                MixU8(ref h, w.Chronicle.EndingId);
                int clen = w.Chronicle.Entries != null ? w.Chronicle.Entries.Length : 0;
                for (int i = 0; i < clen; i++)
                {
                    ref ChronicleEntry ce = ref w.Chronicle.Entries[i];
                    MixI64(ref h, ce.Tick);
                    MixU8(ref h, ce.Kind);
                    MixU8(ref h, ce.Pad);
                    MixI16(ref h, ce.Node);
                    MixI32(ref h, ce.SubjectId);
                    MixI32(ref h, ce.Value);
                }
            }

            return h;
        }

        private static void MixVec4(ref ulong h, in Vec4f v)
        {
            MixF32(ref h, v.X);
            MixF32(ref h, v.Y);
            MixF32(ref h, v.Z);
            MixF32(ref h, v.W);
        }

        private static void MixBreach(ref ulong h, in BreachReport b)
        {
            MixU8(ref h, b.Kind);
            MixU8(ref h, b.Pad);
            MixI16(ref h, b.Zone);
            MixI32(ref h, b.ByCharacterId);
            MixI64(ref h, b.Tick);
        }

        private static void MixU8(ref ulong h, byte v)
        {
            h ^= v;
            h *= SnapshotCodec.FnvPrime;
        }

        private static void MixU16(ref ulong h, ushort v)
        {
            MixU8(ref h, (byte)(v & 0xFF));
            MixU8(ref h, (byte)((v >> 8) & 0xFF));
        }

        private static void MixI16(ref ulong h, short v)
        {
            MixU16(ref h, unchecked((ushort)v));
        }

        private static void MixU32(ref ulong h, uint v)
        {
            MixU8(ref h, (byte)(v & 0xFF));
            MixU8(ref h, (byte)((v >> 8) & 0xFF));
            MixU8(ref h, (byte)((v >> 16) & 0xFF));
            MixU8(ref h, (byte)((v >> 24) & 0xFF));
        }

        private static void MixI32(ref ulong h, int v)
        {
            MixU32(ref h, unchecked((uint)v));
        }

        private static void MixU64(ref ulong h, ulong v)
        {
            MixU32(ref h, (uint)(v & 0xFFFFFFFFUL));
            MixU32(ref h, (uint)(v >> 32));
        }

        private static void MixI64(ref ulong h, long v)
        {
            MixU64(ref h, unchecked((ulong)v));
        }

        private static void MixF32(ref ulong h, float v)
        {
            if (v == 0f) v = 0f; // normalize -0.0f
            MixI32(ref h, BitConverter.SingleToInt32Bits(v));
        }

        private static void MixF64(ref ulong h, double v)
        {
            if (v == 0.0) v = 0.0; // normalize -0.0
            MixI64(ref h, BitConverter.DoubleToInt64Bits(v));
        }
    }
}
