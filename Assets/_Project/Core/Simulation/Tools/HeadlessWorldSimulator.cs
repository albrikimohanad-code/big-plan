using System.Diagnostics;

namespace Core.Simulation
{
    public struct HeadlessReport
    {
        public int Days;
        public long Ticks;
        public double ElapsedMs;
        public int Deaths;
        public int Compromised;
        public int Friends;
        public int VacuumsResolved;
        public int NaNs;
        public int InvariantViolations;
        public ulong StateHash;
    }

    public sealed class HeadlessWorldSimulator
    {
        public HeadlessReport Run(SimWorld w, int days, bool chaosMonkey)
        {
            var scheduler = new SimScheduler(w);
            var report = new HeadlessReport { Days = days };
            var sw = Stopwatch.StartNew();

            long totalTicks = (long)days * 1440L;
            int initialDead = CountDeadActualChars(w);
            int vacuumsResolved = 0;
            var prevLeaders = new int[w.NodeCount];
            for (int n = 0; n < w.NodeCount; n++)
            {
                prevLeaders[n] = w.Nodes[n].LeaderId;
            }

            for (int day = 1; day <= days; day++)
            {
                if (chaosMonkey)
                {
                    if (day == 3)
                    {
                        // Kill node 0's leader to exercise LeadershipVacuum
                        int leaderId = w.Nodes[0].LeaderId;
                        int start = w.Nodes[0].CharBlockStart;
                        if (start >= 0)
                        {
                            int end = start + SimWorld.SlotsPerPlayableNode;
                            for (int c = start; c < end && c < w.CharacterCount; c++)
                            {
                                if (w.Characters[c].CharacterId == leaderId || (leaderId < 0 && w.Characters[c].Life == (byte)LifeState.Alive))
                                {
                                    w.Characters[c].Life = (byte)LifeState.Dead;
                                    w.Nodes[0].VacuumMinutes = w.Config.VacuumMinutes;
                                    w.Nodes[0].LeaderId = -1;
                                    prevLeaders[0] = -1;
                                    break;
                                }
                            }
                        }
                    }

                    // Daily crime rumor at node 0
                    Vec4f badAct = new Vec4f { X = -0.7f, Y = -0.6f, Z = -0.8f, W = -0.4f };
                    int witness = w.Nodes[0].CharBlockStart >= 0 ? w.Nodes[0].CharBlockStart : 0;
                    SimCommands.ReportPlayerAction(scheduler, 0, witness, in badAct, 0.25f, 0.65f, (day % 2) == 0);

                    if (day == 10)
                    {
                        BreachReport br = new BreachReport
                        {
                            Kind = (byte)BreachKind.Rooftop,
                            Pad = 0,
                            Zone = 1,
                            ByCharacterId = SimCommands.PlayerActorId,
                            Tick = w.Clock.Tick
                        };
                        SimCommands.PlayerDefeated(scheduler, 0, in br);
                        while (!scheduler.CatchUp(w.Config.CatchUpStepsPerFrame)) { }
                    }
                }

                // Advance remainder of this day in 1-day jump chunks
                long dayTarget = (long)day * 1440L;
                if (w.Clock.Tick < dayTarget)
                {
                    int delta = (int)(dayTarget - w.Clock.Tick);
                    w.Clock.RequestJump(delta, JumpReason.Rest);
                    while (!scheduler.CatchUp(w.Config.CatchUpStepsPerFrame)) { }
                }

                for (int n = 0; n < w.NodeCount; n++)
                {
                    int curLeader = w.Nodes[n].LeaderId;
                    if (prevLeaders[n] < 0 && curLeader >= 0)
                    {
                        vacuumsResolved++;
                    }
                    prevLeaders[n] = curLeader;
                }

                CheckDailyInvariants(w, dayTarget, ref report);
            }

            sw.Stop();
            report.Ticks = w.Clock.Tick;
            report.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            report.Deaths = CountDeadActualChars(w) - initialDead;
            report.VacuumsResolved = vacuumsResolved;

            for (int c = 0; c < w.CharacterCount; c++)
            {
                if (w.Characters[c].Life == (byte)LifeState.Dead)
                {
                    continue;
                }
                byte bond = w.PlayerRelations[c].Bond;
                if (bond == (byte)BondState.Compromised)
                {
                    report.Compromised++;
                }
                else if (bond == (byte)BondState.Friend)
                {
                    report.Friends++;
                }
            }

            report.StateHash = SnapshotStore.StateHash(w);
            return report;
        }

        private static int CountDeadActualChars(SimWorld w)
        {
            int dead = 0;
            for (int c = 0; c < w.CharacterCount; c++)
            {
                if (w.Characters[c].CharacterId >= 0 && w.Characters[c].Life == (byte)LifeState.Dead)
                {
                    dead++;
                }
            }
            return dead;
        }

        private static void CheckDailyInvariants(SimWorld w, long expectedTick, ref HeadlessReport report)
        {
            for (int c = 0; c < w.CharacterCount; c++)
            {
                ref readonly CharacterRecord ch = ref w.Characters[c];
                if (ch.Life == (byte)LifeState.Dead)
                {
                    continue;
                }

                if (ch.Life == (byte)LifeState.Alive && ch.LastSimTick != expectedTick)
                {
                    report.InvariantViolations++;
                }

                if (BadRange(ch.Hunger, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(ch.Thirst, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(ch.Fear, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(ch.Stress, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(ch.Despair, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(ch.Ethics.X, -1f, 1f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(ch.Ethics.Y, -1f, 1f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(ch.Ethics.Z, -1f, 1f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(ch.Ethics.W, -1f, 1f, ref report.NaNs)) report.InvariantViolations++;

                ref readonly PlayerRelationRecord rel = ref w.PlayerRelations[c];
                if (BadRange(rel.LastSFriend, -100f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(rel.BFaith, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (rel.PlotProgress > 100) report.InvariantViolations++;
            }

            for (int n = 0; n < w.NodeCount; n++)
            {
                ref readonly WorldNodeRecord node = ref w.Nodes[n];
                if (BadRange(node.P0, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(node.P1, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(node.P2, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(node.P3, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(node.P4, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(node.P5, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(node.RepTrust, -100f, 100f, ref report.NaNs)) report.InvariantViolations++;
                if (BadRange(node.RepFear, 0f, 100f, ref report.NaNs)) report.InvariantViolations++;
            }
        }

        private static bool BadRange(float value, float min, float max, ref int nanCount)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                nanCount++;
                return true;
            }
            return value < min - 0.001f || value > max + 0.001f;
        }
    }
}
