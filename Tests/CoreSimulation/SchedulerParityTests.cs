using System;

namespace Core.Simulation.Tests
{
    public static class SchedulerParityTests
    {
        public static void Register(TestRegistry r)
        {
            r.Add("Scheduler.LodParity_3Days_ExactHash", LodParity3Days);
            r.Add("Scheduler.DefeatJump_12To24Hours", DefeatJumpRange);
            r.Add("Scheduler.ScaleZero_FreezesTicks", ScaleZeroFreezes);
            r.Add("Scheduler.Determinism_SameSeedEqual_DiffSeedDifferent", DeterminismCheck);
            r.Add("Scheduler.DeadNeverSteps", DeadNeverSteps);
            r.Add("Scheduler.RestJump_Clamped60To720", RestJumpClamped);
            r.Add("Scheduler.EventQueue_DeterministicOrdering", EventQueueOrdering);
            r.Add("Scheduler.DeathMidLoop_TerminatesCleanly", DeathMidLoopTerminates);
            r.Add("Scheduler.RumorSeedingAndUnknownBlameRoll", RumorSeedingAndBlameRoll);
            r.Add("Scheduler.GoalExecutingCompletes_AndUnassignedIgnored", GoalExecutingCompletes);
            r.Add("Scheduler.BetrayalTurnCoat_LogsOnceAndTransitionsHostile", BetrayalTurnCoatLogsOnce);
        }

        internal static SimWorld BuildWorld6Nodes(ulong seed, int residentsPerNode)
        {
            var playable = new NodeSeed[6];
            for (int n = 0; n < 6; n++)
            {
                playable[n] = new NodeSeed
                {
                    PersistentNodeId = 100 + n,
                    EraId = 1,
                    MapX = n * 100f,
                    MapY = (n % 2) * 80f,
                    ResidentCount = residentsPerNode,
                    P0 = 55f,
                    P1 = 50f,
                    P2 = 60f,
                    P3 = 55f,
                    P4 = 50f,
                    P5 = 45f
                };
            }

            var external = new NodeSeed[1];
            external[0] = new NodeSeed
            {
                PersistentNodeId = 900,
                EraId = 1,
                MapX = -200f,
                MapY = 0f,
                ResidentCount = 0,
                P0 = 50f,
                P1 = 50f,
                P2 = 50f,
                P3 = 50f,
                P4 = 50f,
                P5 = 50f
            };

            var links = new WorldLink[7];
            links[0] = new WorldLink { A = 0, B = 1, TravelMinutes = 120, Danger = 1 };
            links[1] = new WorldLink { A = 1, B = 2, TravelMinutes = 180, Danger = 2 };
            links[2] = new WorldLink { A = 2, B = 3, TravelMinutes = 90, Danger = 1 };
            links[3] = new WorldLink { A = 3, B = 4, TravelMinutes = 240, Danger = 3 };
            links[4] = new WorldLink { A = 4, B = 5, TravelMinutes = 150, Danger = 2 };
            links[5] = new WorldLink { A = 5, B = 0, TravelMinutes = 300, Danger = 2 };
            links[6] = new WorldLink { A = 6, B = 0, TravelMinutes = 480, Danger = 3 };

            return SimWorld.Create(SimConfig.Default(), seed, playable, external, links, links.Length);
        }

        private static void LodParity3Days()
        {
            const ulong seed = 0xCAFEBABE12345678UL;
            const long threeDays = 3L * 1440L;

            // World X: all Active, step strictly 1 tick at a time
            SimWorld wx = BuildWorld6Nodes(seed, 50);
            var sx = new SimScheduler(wx);
            for (int c = 0; c < wx.CharacterCount; c++)
            {
                sx.SetTier(c, LodTier.Active);
            }
            double secPerTick = 1.0 / wx.Config.GameMinutesPerSecond;
            for (long t = 0; t < threeDays; t++)
            {
                sx.Frame(secPerTick);
            }
            sx.AdvanceAllTo(threeDays);

            // World Y: randomized tiers + randomized CatchUp budgets (1..5000)
            SimWorld wy = BuildWorld6Nodes(seed, 50);
            var sy = new SimScheduler(wy);
            ulong rng = 0xDEADBEEFUL;
            for (int c = 0; c < wy.CharacterCount; c++)
            {
                int tier = (int)(DetRng.SplitMix64(ref rng) % 3UL);
                sy.SetTier(c, (LodTier)tier);
            }
            wy.Clock.RequestJump((int)threeDays, JumpReason.Rest);
            while (!sy.CatchUp(1 + (int)(DetRng.SplitMix64(ref rng) % 5000UL)))
            {
            }

            // Ensure both clocks have identical Tick/Accum before hashing
            wx.Clock.Tick = threeDays;
            wx.Clock.Accum = 0.0;
            wy.Clock.Tick = threeDays;
            wy.Clock.Accum = 0.0;

            ulong hx = SnapshotStore.StateHash(wx);
            ulong hy = SnapshotStore.StateHash(wy);
            Check.Eq((long)hx, (long)hy, "LOD parity StateHash must match exactly after 3 days");
        }

        private static void DefeatJumpRange()
        {
            SimWorld w = BuildWorld6Nodes(777UL, 40);
            var s = new SimScheduler(w);
            BreachReport br = new BreachReport { Kind = (byte)BreachKind.Sewer, Zone = 2, ByCharacterId = -2, Tick = 100 };
            SimCommands.PlayerDefeated(s, 0, in br);
            long jumpDelta = w.Clock.JumpTarget - w.Clock.Tick;
            Check.True(jumpDelta >= 720 && jumpDelta <= 1440, "Defeat jump must be in [720,1440] minutes, got " + jumpDelta);
            Check.Eq((long)w.Clock.Jump, (long)JumpReason.Defeat, "JumpReason must be Defeat");
        }

        private static void ScaleZeroFreezes()
        {
            SimWorld w = BuildWorld6Nodes(888UL, 40);
            var s = new SimScheduler(w);
            SimCommands.SetTimeMode(s, 0f);
            for (int i = 0; i < 100; i++)
            {
                s.Frame(10.0);
            }
            Check.Eq(w.Clock.Tick, 0L, "Scale=0 must freeze Clock.Tick");
        }

        private static void DeterminismCheck()
        {
            SimWorld w1 = BuildWorld6Nodes(12345UL, 45);
            SimWorld w2 = BuildWorld6Nodes(12345UL, 45);
            SimWorld w3 = BuildWorld6Nodes(54321UL, 45);

            var sim = new HeadlessWorldSimulator();
            HeadlessReport r1 = sim.Run(w1, 5, true);
            HeadlessReport r2 = sim.Run(w2, 5, true);
            HeadlessReport r3 = sim.Run(w3, 5, true);

            Check.Eq((long)r1.StateHash, (long)r2.StateHash, "Same seed must yield identical StateHash");
            Check.True(r1.StateHash != r3.StateHash, "Different seeds must yield different StateHash");
        }

        private static void DeadNeverSteps()
        {
            SimWorld w = BuildWorld6Nodes(999UL, 40);
            var q = new EventQueue(64);
            int target = w.Nodes[0].CharBlockStart;
            w.Characters[target].Life = (byte)LifeState.Dead;
            long prevTick = w.Characters[target].LastSimTick;
            float prevHunger = w.Characters[target].Hunger;

            for (int i = 0; i < 100; i++)
            {
                CharacterStepper.StepOne(w, q, target);
            }

            Check.Eq(w.Characters[target].LastSimTick, prevTick, "Dead character LastSimTick must not advance");
            Check.Near(w.Characters[target].Hunger, prevHunger, 0f, "Dead character Hunger must not change");
        }

        private static void RestJumpClamped()
        {
            SimWorld w = BuildWorld6Nodes(1010UL, 40);
            var s = new SimScheduler(w);
            SimCommands.Rest(s, 10);
            Check.Eq(w.Clock.JumpTarget - w.Clock.Tick, 60L, "Rest below 60 must clamp to 60");
            w.Clock.JumpTarget = 0;
            w.Clock.Jump = JumpReason.None;
            SimCommands.Rest(s, 5000);
            Check.Eq(w.Clock.JumpTarget - w.Clock.Tick, 720L, "Rest above 720 must clamp to 720");
        }

        private static void EventQueueOrdering()
        {
            var q = new EventQueue(32);
            q.Push(new SimEvent { Tick = 10, SourceId = 2, LocalSeq = 0, Kind = 1 });
            q.Push(new SimEvent { Tick = 10, SourceId = 1, LocalSeq = 1, Kind = 2 });
            q.Push(new SimEvent { Tick = 10, SourceId = 1, LocalSeq = 0, Kind = 3 });
            q.Push(new SimEvent { Tick = 5, SourceId = 9, LocalSeq = 0, Kind = 4 });

            SimEvent e;
            Check.True(q.TryPopUntil(10, out e), "Pop 1");
            Check.Eq(e.Kind, 4, "Tick 5 must come first");
            Check.True(q.TryPopUntil(10, out e), "Pop 2");
            Check.Eq(e.Kind, 3, "(10,1,0) must come second");
            Check.True(q.TryPopUntil(10, out e), "Pop 3");
            Check.Eq(e.Kind, 2, "(10,1,1) must come third");
            Check.True(q.TryPopUntil(10, out e), "Pop 4");
            Check.Eq(e.Kind, 1, "(10,2,0) must come fourth");
            Check.True(!q.TryPopUntil(10, out e), "Queue must be empty");
        }

        private static void DeathMidLoopTerminates()
        {
            SimWorld w = BuildWorld6Nodes(7777UL, 40);
            var s = new SimScheduler(w);
            int target = w.Nodes[0].CharBlockStart;
            // Starve target so Physiology.StepMinute kills it mid-loop
            w.Characters[target].Hunger = 100f;
            w.Characters[target].Thirst = 100f;
            w.Characters[target].DeprivedTicks = w.Config.StarveTicks - 2;

            s.EnsureAt(target, 50);
            Check.Eq((long)w.Characters[target].Life, (long)LifeState.Dead, "Starving char must die mid-loop");

            // Also verify AdvanceAllTo and CatchUp terminate cleanly with another dying char
            int target2 = target + 1;
            w.Characters[target2].Hunger = 100f;
            w.Characters[target2].Thirst = 100f;
            w.Characters[target2].DeprivedTicks = w.Config.StarveTicks - 2;
            s.AdvanceAllTo(100);
            Check.Eq((long)w.Characters[target2].Life, (long)LifeState.Dead, "Second starving char must die without hanging AdvanceAllTo");

            int target3 = target + 2;
            w.Characters[target3].Hunger = 100f;
            w.Characters[target3].Thirst = 100f;
            w.Characters[target3].DeprivedTicks = w.Config.StarveTicks - 2;
            w.Clock.RequestJump(120, JumpReason.Rest);
            while (!s.CatchUp(5000)) { }
            Check.Eq((long)w.Characters[target3].Life, (long)LifeState.Dead, "Third starving char must die without hanging CatchUp");
        }

        private static void RumorSeedingAndBlameRoll()
        {
            SimWorld w = BuildWorld6Nodes(2468UL, 40);
            var s = new SimScheduler(w);
            int witness = w.Nodes[0].CharBlockStart;
            w.Nodes[0].RepTrust = -100f; // BlameProbability == BlameMax (0.7)
            int rBase = SimWorld.RumorBase(witness);
            Check.Eq(w.Characters[witness].RumorCount, 0L, "Witness starts with 0 rumors");

            Vec4f bad = new Vec4f { X = -1f, Y = -1f, Z = -1f, W = -1f };
            bool anyBlamed = false;
            float prevFaith = w.PlayerRelations[witness].BFaith;
            for (int i = 0; i < 20; i++)
            {
                w.Clock.Tick = i * 60L;
                SimCommands.ReportPlayerAction(s, 0, witness, in bad, 0.3f, 0.8f, false);
                if (w.PlayerRelations[witness].BFaith < prevFaith)
                {
                    anyBlamed = true;
                }
            }

            Check.True(w.Characters[witness].RumorCount > 0, "ReportPlayerAction must seed witness TransientRumor");
            Check.True(w.Rumors[rBase].PacketIndex >= 0, "Seeded rumor must reference a valid PacketIndex");
            Check.True(anyBlamed, "With RepTrust=-100 unknown crime must blame player on some DetRng rolls");
        }

        private static void GoalExecutingCompletes()
        {
            SimWorld w = BuildWorld6Nodes(1357UL, 40);
            var q = new EventQueue(64);
            var barriers = new BarrierSystems(w);

            int activeChar = w.Nodes[0].CharBlockStart;
            int unassignedChar = activeChar + 1;

            w.Goals[activeChar] = new BlockedGoal
            {
                GoalDefId = 7,
                Blocker = (byte)BlockerType.None,
                Status = (byte)GoalStatus.Executing,
                TargetId = -1,
                FundsNeeded = 0,
                DeadlineTick = 99999L,
                Progress = 85f
            };
            Check.Eq(w.Goals[unassignedChar].GoalDefId, -1L, "Unassigned goal must have GoalDefId == -1");
            byte prevUnassignedStatus = w.Goals[unassignedChar].Status;

            w.Clock.Tick = 1440;
            barriers.Day(w, q);

            Check.Eq((long)w.Goals[activeChar].Status, (long)GoalStatus.Done, "Executing goal at 85% must finish to Done");
            Check.Near(w.Goals[activeChar].Progress, 100f, 0.001f, "Finished goal Progress must be 100");
            Check.Eq((long)w.Goals[unassignedChar].Status, (long)prevUnassignedStatus, "Unassigned GoalDefId=-1 must be untouched");
        }

        private static void BetrayalTurnCoatLogsOnce()
        {
            SimWorld w = BuildWorld6Nodes(9753UL, 40);
            var q = new EventQueue(64);
            var barriers = new BarrierSystems(w);

            int c = w.Nodes[0].CharBlockStart;
            w.Characters[c].Ai = (byte)AiState.Simulated;
            w.Characters[c].Ethics = new Vec4f(-1f, -1f, -1f, -1f); // high (-e3)
            w.PlayerRelations[c].Bond = (byte)BondState.Compromised;
            w.PlayerRelations[c].PlotProgress = 98;
            w.PlayerRelations[c].TDeep = -50f;
            w.PlayerRelations[c].IInit = -50f;
            w.Nodes[0].RepFear = 100f;

            for (int day = 1; day <= 5; day++)
            {
                w.Clock.Tick = day * 1440L;
                barriers.Day(w, q);
            }

            int turnCoatLogs = 0;
            for (int i = 0; i < w.Chronicle.Count; i++)
            {
                if (w.Chronicle.Entries[i].Kind == ChronicleKind.BetrayalTurnCoat && w.Chronicle.Entries[i].SubjectId == w.Characters[c].CharacterId)
                {
                    turnCoatLogs++;
                }
            }
            Check.Eq(turnCoatLogs, 1L, "BetrayalTurnCoat must log exactly once");
            Check.Eq((long)w.PlayerRelations[c].Bond, (long)BondState.Hostile, "Turn-coat must transition to Hostile");
        }
    }
}
