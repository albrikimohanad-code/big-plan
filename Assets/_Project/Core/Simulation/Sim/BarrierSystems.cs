namespace Core.Simulation
{
    public static class NodeFlagBits
    {
        public const byte Revealed = WorldNodeRecord.FlagRevealed;
        public const byte Fogged = WorldNodeRecord.FlagFogged;
        public const byte Appended = WorldNodeRecord.FlagAppended;
        public const byte LeakActive = 1 << 3;
    }

    public static class ChronicleKind
    {
        public const byte None = 0;
        public const byte Death = 1;
        public const byte LeaderLost = 2;
        public const byte LeaderElected = 3;
        public const byte BetrayalClue = 4;
        public const byte BetrayalTurnCoat = 5;
        public const byte Migration = 6;
        public const byte PlayerDefeat = 7;
    }

    public sealed class BarrierSystems
    {
        private ImpulseDamper _impulse;
        private int _impulseCap;
        private readonly int[] _topScratch;
        private readonly EconomySystem _economy;

        public BarrierSystems(SimWorld w)
        {
            int maxChars = SimWorld.MaxNodes * SimWorld.SlotsPerPlayableNode;
            if (w.CharacterCount > maxChars)
            {
                maxChars = w.CharacterCount;
            }
            _impulseCap = maxChars;
            _impulse = new ImpulseDamper(maxChars);
            _topScratch = new int[4];
            _economy = new EconomySystem();
        }

        public void Hour(SimWorld w, EventQueue q)
        {
            long now = w.Clock.Tick;
            SimEvent ev;
            while (q.TryPopUntil(now, out ev))
            {
                HandleEvent(w, in ev);
            }

            RumorPropagation.HourStep(w);
            _economy.Hour(w);
            CaravanSystem.Hour(w);
            CommandChain.EvaluateAll(w, now);
        }

        public void Day(SimWorld w, EventQueue q)
        {
            long now = w.Clock.Tick;
            SimEvent ev;
            while (q.TryPopUntil(now, out ev))
            {
                HandleEvent(w, in ev);
            }

            int clueEvery = w.Config.ClueEvery > 0 ? w.Config.ClueEvery : 25;
            _economy.Day(w);

            // Clear LeakActive on all playable nodes up front so travelers in earlier nodes don't get wiped
            for (int n = 0; n < w.NodeCount; n++)
            {
                if (w.Nodes[n].Type == (byte)NodeType.Playable)
                {
                    w.Nodes[n].Flags = (byte)(w.Nodes[n].Flags & ~NodeFlagBits.LeakActive);
                }
            }

            // Fixed barrier order: node index, then character index
            for (int n = 0; n < w.NodeCount; n++)
            {
                ref WorldNodeRecord node = ref w.Nodes[n];
                if (node.Type != (byte)NodeType.Playable || node.CharBlockStart < 0)
                {
                    continue;
                }

                int blockStart = node.CharBlockStart;
                int blockEnd = blockStart + SimWorld.SlotsPerPlayableNode;
                if (blockEnd > w.CharacterCount)
                {
                    blockEnd = w.CharacterCount;
                }

                int aliveCount = 0;
                for (int c = blockStart; c < blockEnd; c++)
                {
                    ref CharacterRecord ch = ref w.Characters[c];
                    if (ch.Life == (byte)LifeState.Dead)
                    {
                        continue;
                    }

                    if (ch.Life == (byte)LifeState.Alive)
                    {
                        aliveCount++;
                    }

                    ref PlayerRelationRecord rel = ref w.PlayerRelations[c];

                    int curNodeIdx = ch.CurrentNode >= 0 && ch.CurrentNode < w.NodeCount ? ch.CurrentNode : n;
                    ref WorldNodeRecord curNode = ref w.Nodes[curNodeIdx];

                    // Spam decay (prevents permanent interaction lockout)
                    FriendshipModel.DailyDecay(ref rel, in w.Config);

                    // Save previous bond before EvaluateBond downgrades Friend -> Acquainted/Hostile
                    BondState prevBond = (BondState)rel.Bond;
                    rel.Bond = (byte)FriendshipModel.EvaluateBond(in ch, ref rel, curNode.RepTrust, in w.Config);

                    // Blocked goal check (GoalDefId >= 0 excludes unassigned -1; include Executing to complete)
                    ref BlockedGoal goal = ref w.Goals[c];
                    if (goal.GoalDefId >= 0 &&
                        (goal.Status == (byte)GoalStatus.Pending ||
                         goal.Status == (byte)GoalStatus.Blocked ||
                         goal.Status == (byte)GoalStatus.Executing))
                    {
                        BlockerType blocker = BlockedGoalSystem.Evaluate(in ch, in goal, in curNode, now);
                        goal.Blocker = (byte)blocker;
                        if (blocker == BlockerType.None)
                        {
                            goal.Status = (byte)GoalStatus.Executing;
                            goal.Progress = SimMath.Clamp(goal.Progress + 20f, 0f, 100f);
                            if (goal.Progress >= 100f)
                            {
                                goal.Status = (byte)GoalStatus.Done;
                            }
                        }
                        else
                        {
                            goal.Status = (byte)GoalStatus.Blocked;
                        }
                    }

                    // Betrayal evaluation: only bonded Friends (before EvaluateBond downgrade) or already Compromised.
                    // Neutral Strangers never drift passively into Compromised.
                    // PlotProgress & LeakActive continue even while PlayerControlled; CanTurnCoat blocks coup while PlayerControlled.
                    bool eligibleForBetrayal =
                        (prevBond == BondState.Friend && rel.LastSFriend < w.Config.BondExitS) ||
                        rel.Bond == (byte)BondState.Compromised;

                    if (eligibleForBetrayal)
                    {
                        float enemyPressure = SimMath.Clamp(curNode.RepFear * 0.5f, 0f, 100f);
                        float kBetray = BetrayalModel.Propensity(in ch, rel.LastSFriend, enemyPressure, 0f, in w.Config);
                        rel.LastKBetray = SimMath.Clamp(kBetray, 0f, 200f);

                        if (kBetray >= w.Config.BetrayThreshold && rel.Bond != (byte)BondState.Compromised)
                        {
                            rel.Bond = (byte)BondState.Compromised;
                        }

                        if (rel.Bond == (byte)BondState.Compromised)
                        {
                            int prevProgress = rel.PlotProgress;
                            byte stage = (byte)(prevProgress / clueEvery);
                            short nextClueId = (short)((ch.CharacterId * 4 + stage) & 0x7FFF);
                            bool spawned = BetrayalModel.DailyPlotStep(ref rel, kBetray, nextClueId, in w.Config);
                            if (spawned)
                            {
                                RecordChronicle(w, now, ChronicleKind.BetrayalClue, (short)curNodeIdx, ch.CharacterId, rel.PlotProgress);
                            }

                            if (rel.PlotProgress >= 50 && rel.PlotProgress < 100)
                            {
                                curNode.Flags |= NodeFlagBits.LeakActive;
                            }
                            else if (rel.PlotProgress >= 100 && BetrayalModel.CanTurnCoat(in ch, in rel, false))
                            {
                                RecordChronicle(w, now, ChronicleKind.BetrayalTurnCoat, (short)curNodeIdx, ch.CharacterId, 100);
                                rel.Bond = (byte)BondState.Hostile;
                            }
                        }
                    }
                }

                // Leadership vacuum resolution
                int prevLeader = node.LeaderId;
                LeadershipVacuum.DailyStep(w, n);
                if (node.LeaderId != prevLeader && node.LeaderId >= 0)
                {
                    RecordChronicle(w, now, ChronicleKind.LeaderElected, (short)n, node.LeaderId, 0);
                }

                // Ghost-village refill into reserve slots when alive population drops low
                if (aliveCount < 20)
                {
                    int slot = w.AllocateReserveSlot(n);
                    if (slot >= 0)
                    {
                        ref CharacterRecord newcomer = ref w.Characters[slot];
                        newcomer.Life = (byte)LifeState.Alive;
                        newcomer.Ai = (byte)AiState.Simulated;
                        newcomer.HomeNode = (short)n;
                        newcomer.CurrentNode = (short)n;
                        newcomer.Hunger = 10f;
                        newcomer.Thirst = 10f;
                        newcomer.Fear = 10f;
                        newcomer.Stress = 10f;
                        newcomer.Despair = 0f;
                        newcomer.Energy = 80f;
                        newcomer.LastReason = (byte)DecisionReason.None;
                        newcomer.DeprivedTicks = 0;
                        newcomer.CBase = 40f + (float)(w.Rng.NextU64() % 40UL);
                        newcomer.LastSimTick = now;
                        RecordChronicle(w, now, ChronicleKind.Migration, (short)n, newcomer.CharacterId, slot);
                    }
                }
            }

            EnemyAdaptation.DailyStep(w);
        }

        private void HandleEvent(SimWorld w, in SimEvent ev)
        {
            switch (ev.Kind)
            {
                case SimEventKind.CharacterDied:
                {
                    int nodeIdx = ev.A;
                    int charIdx = ev.B;
                    if (nodeIdx >= 0 && nodeIdx < w.NodeCount)
                    {
                        ref WorldNodeRecord node = ref w.Nodes[nodeIdx];
                        if (node.LeaderId == ev.SourceId && node.VacuumMinutes < 0)
                        {
                            node.VacuumMinutes = w.Config.VacuumMinutes;
                            node.LeaderId = -1;
                            RecordChronicle(w, ev.Tick, ChronicleKind.LeaderLost, (short)nodeIdx, ev.SourceId, node.VacuumMinutes);
                        }
                        else
                        {
                            RecordChronicle(w, ev.Tick, ChronicleKind.Death, (short)nodeIdx, ev.SourceId, 0);
                        }
                    }

                    if (charIdx >= 0 && charIdx < w.CharacterCount)
                    {
                        if (w.CharacterCount > _impulseCap)
                        {
                            _impulseCap = w.CharacterCount;
                            _impulse = new ImpulseDamper(_impulseCap);
                        }
                        int top1, top2;
                        _impulse.Propagate(w, charIdx, ev.Value > 0f ? ev.Value : 30f, out top1, out top2);
                        _topScratch[0] = top1;
                        _topScratch[1] = top2;
                    }
                    break;
                }
                case SimEventKind.CrimeWitnessed:
                {
                    int nodeIdx = ev.A;
                    if (nodeIdx >= 0 && nodeIdx < w.NodeCount)
                    {
                        InfoPacket pkt = new InfoPacket
                        {
                            ActorId = ev.SourceId,
                            AttributedActorId = ev.SourceId,
                            VictimId = -1,
                            Node = (short)nodeIdx,
                            EventType = SimEventKind.CrimeWitnessed,
                            Hops = 0,
                            Severity = SimMath.Clamp01(ev.Value),
                            Alpha = 0.25f,
                            Confidence = 0.8f,
                            Action = new Vec4f { X = -0.3f, Y = -0.5f, Z = -0.4f, W = -0.1f },
                            OriginTick = ev.Tick
                        };
                        int packetIdx = RumorPropagation.Emit(w, in pkt);
                        if (ev.B >= 0 && ev.B < w.CharacterCount)
                        {
                            SimCommands.SeedRumorSlot(w, ev.B, packetIdx, in pkt);
                        }
                    }
                    break;
                }
                case SimEventKind.Gossip:
                {
                    // Gossip gently propagates fear/rumor pressure inside the hour barrier via RumorPropagation.HourStep
                    break;
                }
                default:
                    break;
            }
        }

        internal static void RecordChronicle(SimWorld w, long tick, byte kind, short node, int subjectId, int value)
        {
            ChronicleEntry[] entries = w.Chronicle.Entries;
            if (entries == null || entries.Length == 0)
            {
                return;
            }

            int head = w.Chronicle.Head;
            if (head < 0 || head >= entries.Length)
            {
                head = 0;
            }

            entries[head] = new ChronicleEntry
            {
                Tick = tick,
                Kind = kind,
                Pad = 0,
                Node = node,
                SubjectId = subjectId,
                Value = value
            };

            w.Chronicle.Head = (head + 1) % entries.Length;
            if (w.Chronicle.Count < entries.Length)
            {
                w.Chronicle.Count++;
            }
        }
    }
}
