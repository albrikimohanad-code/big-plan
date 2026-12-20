using System;
using System.IO;

namespace Core.Simulation.Tests
{
    public static class CausalRoutineTests
    {
        public static void Register(TestRegistry r)
        {
            r.Add("CausalRoutine.ExhaustionAndDarknessDriveSleep", ExhaustionAndDarknessDriveSleep);
            r.Add("CausalRoutine.BakerWakesEarlyForBreadShortage", BakerWakesEarlyForBreadShortage);
            r.Add("CausalRoutine.UnpaidStrikeAndBrokenToolAndUnsafeJob", UnpaidStrikeAndBrokenToolAndUnsafeJob);
            r.Add("CausalRoutine.CommandChainDirectivesAndObedience", CommandChainDirectivesAndObedience);
            r.Add("CausalRoutine.SnapshotV4RoundTrip", SnapshotV4RoundTrip);
        }

        private static void ExhaustionAndDarknessDriveSleep()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(101UL, 48);
            ref CharacterRecord c = ref w.Characters[w.Nodes[0].CharBlockStart + 2];
            c.Profession = (byte)ProfessionId.Farmer;
            c.Hunger = 10f; c.Thirst = 10f; c.Fear = 5f; c.Stress = 45f; c.CBase = 40f;
            c.Energy = 12f; // Exhausted
            long nightTick = 120L; // 02:00 dark
            ActionId act = UtilityBrain.Decide(in c, in w.Nodes[0], in w.Config, 101UL, nightTick, out _, out DecisionReason reason);
            Check.Eq((int)act, (int)ActionId.Sleep, "exhausted farmer sleeps in darkness");
            Check.Eq((int)reason, (int)DecisionReason.Exhausted, "sleep reason is Exhausted");

            // Outlaw treats darkness as opportunity instead of staying home to sleep
            c.Profession = (byte)ProfessionId.Outlaw;
            c.Energy = 90f; c.Ethics = new Vec4f(0.2f, 0.2f, 0.8f, 0.4f); c.Stress = 10f;
            float darkRisk = CausalUtility.ComputeDarkRisk(nightTick, in w.Nodes[0]);
            CausalUtility.ComputeWorkCausalModifiers(in c, in w.Nodes[0], nightTick, darkRisk, out float wMod, out float sMod, out _, out _, out DecisionReason wReason, out _, out _);
            Check.True(wMod > sMod, "well-rested outlaw favors night activity over sleep");
            Check.Eq((int)wReason, (int)DecisionReason.NightOpportunity, "outlaw reason is NightOpportunity");
        }

        private static void BakerWakesEarlyForBreadShortage()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(202UL, 48);
            ref WorldNodeRecord n = ref w.Nodes[0];
            ref CharacterRecord baker = ref w.Characters[n.CharBlockStart + 1];
            baker.Profession = (byte)ProfessionId.Baker;
            baker.Energy = 78f; baker.Hunger = 10f; baker.Thirst = 10f; baker.Fear = 0f; baker.Stress = 10f;
            n.StockBread = 5; n.PriceBread = 18;
            float dark = CausalUtility.ComputeDarkRisk(300L, in n); // 05:00 pre-dawn
            float demandHigh = CausalUtility.ComputeWorkDemand(in baker, in n, 300L, dark, out DecisionReason rHigh);
            n.StockBread = 180; n.PriceBread = 6;
            float demandLow = CausalUtility.ComputeWorkDemand(in baker, in n, 300L, dark, out _);
            Check.True(demandHigh > demandLow + 0.5f, "bread shortage pulls baker strongly");
            Check.Eq((int)rHigh, (int)DecisionReason.DemandUrgency, "reason is DemandUrgency");
        }

        private static void UnpaidStrikeAndBrokenToolAndUnsafeJob()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(303UL, 48);
            ref WorldNodeRecord n = ref w.Nodes[0];
            ref CharacterRecord ch = ref w.Characters[n.CharBlockStart + 3];
            ch.Profession = (byte)ProfessionId.Miner;
            ch.JobSite = SimZones.ZoneMine;
            ch.Energy = 85f; ch.ToolDur = 10; ch.Ethics = new Vec4f(0.4f, 0.3f, 0.5f, 0.5f);
            n.UnpaidDays = 2;
            float dark = CausalUtility.ComputeDarkRisk(600L, in n);
            CausalUtility.ComputeWorkCausalModifiers(in ch, in n, 600L, dark, out float wStrike, out _, out _, out _, out DecisionReason rStrike, out _, out _);
            Check.Eq((int)rStrike, (int)DecisionReason.UnpaidStrike, "unpaid miner strikes");
            Check.True(wStrike < 0.5f, "strike sharply cuts work pull");

            n.UnpaidDays = 0; ch.ToolDur = 0;
            CausalUtility.ComputeWorkCausalModifiers(in ch, in n, 600L, dark, out float wTool, out _, out _, out _, out DecisionReason rTool, out _, out _);
            Check.Eq((int)rTool, (int)DecisionReason.NoTool, "broken tool flagged");
            Check.True(wTool < 1.0f, "broken tool reduces work pull");

            ch.ToolDur = 10; ch.CBase = 40f; ch.Fear = 30f;
            n.B0 = new BreachReport { Kind = 1, Zone = SimZones.ZoneMine, ByCharacterId = 999, Tick = 550L };
            CausalUtility.ComputeWorkCausalModifiers(in ch, in n, 600L, dark, out float wUnsafe, out _, out _, out _, out DecisionReason rUnsafe, out _, out _);
            Check.Eq((int)rUnsafe, (int)DecisionReason.JobUnsafe, "breach at job site deters worker");
            Check.True(wUnsafe < 0.7f, "unsafe job sharply lowers work pull");
        }

        private static void CommandChainDirectivesAndObedience()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(404UL, 48);
            ref WorldNodeRecord n = ref w.Nodes[0];
            n.B0 = new BreachReport { Kind = 2, Zone = SimZones.ZoneMarketSell, ByCharacterId = 777, Tick = 500L };
            CommandChain.EvaluateNode(w, 0, 520L);
            Check.Eq(n.PatrolZone, (byte)SimZones.ZoneMarketSell, "leader directs guards to breached zone");
            Check.Eq(n.PatrolReason, (byte)DirectiveReason.RecentBreach, "reason is RecentBreach");
            Check.True(n.PatrolIssuerId >= 0, "directive has valid issuer");

            ref CharacterRecord guard = ref w.Characters[n.CharBlockStart + 4];
            guard.Profession = (byte)ProfessionId.Guard;
            guard.Ethics = new Vec4f(0.5f, 0.8f, 0.5f, 0.5f);
            guard.Energy = 80f; guard.Fear = 5f;
            n.UnpaidDays = 0;
            int z = CommandChain.ResolvePatrolZone(in guard, in n, 520L, out DecisionReason rObey);
            Check.Eq(z, SimZones.ZoneMarketSell, "paid loyal guard obeys");
            Check.Eq((int)rObey, (int)DecisionReason.OrderedPatrol, "obey reason set");

            // Unpaid & low lawfulness -> refuses order
            n.UnpaidDays = 3;
            guard.Ethics = new Vec4f(0.5f, 0.1f, 0.5f, 0.5f);
            int zRefuse = CommandChain.ResolvePatrolZone(in guard, in n, 520L, out DecisionReason rRefuse);
            Check.Eq(zRefuse, SimZones.ZoneRestInn, "unpaid disloyal guard refuses");
            Check.Eq((int)rRefuse, (int)DecisionReason.RefusedOrder, "refuse reason set");

            // No leader & no alive guards -> VacuumSelfDefense
            int start = n.CharBlockStart;
            int end = start + SimWorld.SlotsPerPlayableNode;
            n.LeaderId = -1;
            for (int c = start; c < end; c++)
            {
                if (w.Characters[c].Profession == (byte)ProfessionId.Guard)
                    w.Characters[c].Life = (byte)LifeState.Dead;
            }
            CommandChain.EvaluateNode(w, 0, 560L);
            Check.Eq(n.PatrolIssuerId, -1, "no issuer under vacuum");
            Check.Eq(n.PatrolReason, (byte)DirectiveReason.VacuumSelfDefense, "vacuum reason set");
        }

        private static void SnapshotV4RoundTrip()
        {
            SimWorld src = SchedulerParityTests.BuildWorld6Nodes(505UL, 48);
            src.Nodes[0].B0 = new BreachReport { Kind = 1, Zone = SimZones.ZoneBakery, ByCharacterId = 55, Tick = 100L };
            CommandChain.EvaluateNode(src, 0, 120L);
            src.Characters[src.Nodes[0].CharBlockStart].Energy = 37.5f;
            src.Characters[src.Nodes[0].CharBlockStart].LastReason = (byte)DecisionReason.UnpaidStrike;

            ulong hBefore = SnapshotStore.StateHash(src);
            SnapshotBuffer buf = new SnapshotBuffer(src);
            buf.CaptureFrom(src);
            byte[] bytes = SnapshotStore.ToBytes(buf);

            SimWorld dst = SchedulerParityTests.BuildWorld6Nodes(1UL, 48);
            using (var ms = new MemoryStream(bytes))
            using (var br = new BinaryReader(ms))
            {
                bool ok = SnapshotCodec.TryRead(br, dst, out string err);
                Check.True(ok, "TryRead failed: " + err);
            }
            ulong hAfter = SnapshotStore.StateHash(dst);
            Check.True(hBefore == hAfter, "Snapshot v4 hash exact");
            Check.True(Math.Abs(dst.Characters[dst.Nodes[0].CharBlockStart].Energy - 37.5f) < 0.001f, "Energy preserved");
            Check.Eq(dst.Characters[dst.Nodes[0].CharBlockStart].LastReason, (byte)DecisionReason.UnpaidStrike, "LastReason preserved");
            Check.Eq(dst.Nodes[0].PatrolZone, (byte)SimZones.ZoneBakery, "PatrolZone preserved");
            Check.Eq(dst.Nodes[0].PatrolReason, (byte)DirectiveReason.RecentBreach, "PatrolReason preserved");
        }
    }
}
