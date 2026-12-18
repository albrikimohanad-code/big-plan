using System;
using System.IO;

namespace Core.Simulation.Tests
{
    public static class SnapshotAndDefeatTests
    {
        public static void Register(TestRegistry r)
        {
            r.Add("Snapshot.BufferRoundTrip_ExactStateHash", BufferRoundTripExactHash);
            r.Add("Snapshot.TryLoadBuffer_RejectsBadMagicVersionAndChecksum", RejectsBadHeaderAndChecksum);
            r.Add("Defeat.CompanionEscapeCapture_ZeroOffScreenDeaths", CompanionEscapeCaptureRolls);
            r.Add("Defeat.RequestDefeatJumpHours_Clamped12To24", DefeatJumpHoursClamped);
        }

        private static void BufferRoundTripExactHash()
        {
            SimWorld src = SchedulerParityTests.BuildWorld6Nodes(90210UL, 48);
            SimScheduler sched = new SimScheduler(src);
            src.Clock.RequestJump(180, JumpReason.Rest);
            while (!sched.CatchUp(src.Config.CatchUpStepsPerFrame)) { }

            SnapshotBuffer saveBuf = new SnapshotBuffer(src);
            saveBuf.CaptureFrom(src);
            ulong expectedHash = SnapshotStore.StateHash(src);

            string tmpDir = Path.Combine(Path.GetTempPath(), "CoreSimP3Tests_" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(tmpDir, "village1.save.gz");
            try
            {
                SnapshotStore.WriteAtomic(path, saveBuf);
                long fileBytes = new FileInfo(path).Length;
                Check.True(fileBytes > 0 && fileBytes < 300 * 1024, "Saved .gz must be < 300 KB, got " + fileBytes);

                SimWorld dst = SchedulerParityTests.BuildWorld6Nodes(1UL, 48);
                SnapshotBuffer loadBuf = new SnapshotBuffer(dst);
                string err;
                bool ok = SnapshotStore.TryLoadBuffer(path, loadBuf, out err);
                Check.True(ok, "TryLoadBuffer failed: " + err);

                loadBuf.RestoreInto(dst);
                ulong restoredHash = SnapshotStore.StateHash(dst);
                Check.True(restoredHash == expectedHash,
                    "Buffer round-trip must preserve exact StateHash: expected 0x" + expectedHash.ToString("X16") + ", got 0x" + restoredHash.ToString("X16"));
            }
            finally
            {
                if (Directory.Exists(tmpDir))
                {
                    Directory.Delete(tmpDir, true);
                }
            }
        }

        private static void RejectsBadHeaderAndChecksum()
        {
            SimWorld src = SchedulerParityTests.BuildWorld6Nodes(424242UL, 48);
            SnapshotBuffer saveBuf = new SnapshotBuffer(src);
            saveBuf.CaptureFrom(src);
            byte[] validBytes = SnapshotStore.ToBytes(saveBuf);

            SnapshotBuffer loadBuf = new SnapshotBuffer(src);
            long sentinelTick = 777L;
            loadBuf.Clock.Tick = sentinelTick;

            // 1. Bad magic
            byte[] badMagic = (byte[])validBytes.Clone();
            badMagic[0] ^= 0xFF;
            CheckRejected(badMagic, loadBuf, "bad magic");
            Check.Eq(loadBuf.Clock.Tick, sentinelTick, "Rejected bad magic must not mutate buffer");

            // 2. Bumped SchemaVersion (bytes 4..5 little-endian ushort)
            byte[] badVer = (byte[])validBytes.Clone();
            badVer[4] = (byte)(SnapshotCodec.Version + 1);
            badVer[5] = 0;
            CheckRejected(badVer, loadBuf, "bumped version");
            Check.Eq(loadBuf.Clock.Tick, sentinelTick, "Rejected bumped version must not mutate buffer");

            // 3. Corrupted payload / checksum
            byte[] badBody = (byte[])validBytes.Clone();
            badBody[badBody.Length - 1] ^= 0x5A;
            CheckRejected(badBody, loadBuf, "corrupted body");
            Check.Eq(loadBuf.Clock.Tick, sentinelTick, "Rejected corrupt body must not mutate buffer");
        }

        private static void CheckRejected(byte[] bytes, SnapshotBuffer dst, string label)
        {
            using (MemoryStream ms = new MemoryStream(bytes))
            using (BinaryReader br = new BinaryReader(ms))
            {
                string err;
                bool ok = SnapshotCodec.TryRead(br, dst, out err);
                Check.True(!ok, "Expected rejection for " + label);
                Check.True(!string.IsNullOrEmpty(err), "Expected error message for " + label);
            }
        }

        private static void CompanionEscapeCaptureRolls()
        {
            SimWorld w1 = SchedulerParityTests.BuildWorld6Nodes(555111UL, 48);
            SimScheduler s1 = new SimScheduler(w1);
            SimWorld w2 = SchedulerParityTests.BuildWorld6Nodes(555111UL, 48);
            SimScheduler s2 = new SimScheduler(w2);

            int[] comps = new int[] { 0, 1 };
            w1.Characters[0].Life = (byte)LifeState.Alive;
            w1.Characters[1].Life = (byte)LifeState.Dying;
            w2.Characters[0].Life = (byte)LifeState.Alive;
            w2.Characters[1].Life = (byte)LifeState.Dying;

            int esc1, cap1, esc2, cap2;
            SimCommands.ResolveCompanionDefeatRolls(s1, 65f, comps, 2, out esc1, out cap1);
            SimCommands.ResolveCompanionDefeatRolls(s2, 65f, comps, 2, out esc2, out cap2);

            Check.Eq(esc1 + cap1, 2, "Every living/dying companion must either escape or be captured");
            Check.Eq(esc1, esc2, "Companion escape roll must be deterministic");
            Check.Eq(cap1, cap2, "Companion capture roll must be deterministic");
            for (int i = 0; i < comps.Length; i++)
            {
                byte life = w1.Characters[comps[i]].Life;
                Check.True(life == (byte)LifeState.Alive || life == (byte)LifeState.Captured,
                    "Companion must never die off-screen on defeat, got LifeState=" + life);
            }
        }

        private static void DefeatJumpHoursClamped()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(777888UL, 48);
            SimScheduler s = new SimScheduler(w);
            BreachReport br = new BreachReport { Kind = (byte)BreachKind.Lockpick, Zone = 2, ByCharacterId = -2, Tick = 0 };

            int hLow = SimCommands.RequestDefeatJumpHours(s, 0, in br, 4);
            Check.Eq(hLow, 12, "Jump hours below 12 must clamp to 12");
            Check.Eq(w.Clock.JumpTarget, 12L * 60L, "12h jump target must be 720 ticks");

            w.Clock.JumpTarget = 0;
            w.Clock.Jump = JumpReason.None;
            int hMid = SimCommands.RequestDefeatJumpHours(s, 0, in br, 18);
            Check.Eq(hMid, 18, "Hospital jump must stay 18h");
            Check.Eq(w.Clock.JumpTarget, 18L * 60L, "18h jump target must be 1080 ticks");

            w.Clock.JumpTarget = 0;
            w.Clock.Jump = JumpReason.None;
            int hHigh = SimCommands.RequestDefeatJumpHours(s, 0, in br, 48);
            Check.Eq(hHigh, 24, "Jump hours above 24 must clamp to 24");
            Check.Eq(w.Clock.JumpTarget, 24L * 60L, "24h jump target must be 1440 ticks");
        }
    }
}
