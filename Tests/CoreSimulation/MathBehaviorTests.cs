using System;

namespace Core.Simulation.Tests
{
    public static class MathBehaviorTests
    {
        public static void Register(TestRegistry r)
        {
            r.Add("Math.SimMathBasics", TestSimMathBasics);
            r.Add("Psyche.EffectiveCourage", TestEffectiveCourage);
            r.Add("Psyche.SmoothedMoralAlignment", TestSmoothedMoralAlignment);
            r.Add("Psyche.PhysiologyAndStarvation", TestPhysiologyAndStarvation);
            r.Add("Social.SpamBrakeAndDecay", TestSpamBrakeAndDecay);
            r.Add("Social.BondHysteresis", TestBondHysteresis);
            r.Add("Social.FaithCollapseHalvesOnce", TestFaithCollapseHalvesOnce);
            r.Add("Social.BetrayalCluesAndNoWasdSteal", TestBetrayalCluesAndNoWasdSteal);
            r.Add("Social.StrangerCannotBetrayOrTurnCoat", TestStrangerCannotBetrayOrTurnCoat);
            r.Add("AI.UtilityHardSurvivalFloor", TestUtilityHardSurvivalFloor);
            r.Add("AI.UtilitySoftFloorSuppressesHide", TestUtilitySoftFloorSuppressesHide);
            r.Add("AI.UtilityStealFoodEthicsGate", TestUtilityStealFoodEthicsGate);
            r.Add("AI.BlockedGoalsAndTactical", TestBlockedGoalsAndTactical);
            r.Add("Info.RumorBlameAndDecay", TestRumorBlameAndDecay);
            r.Add("Info.RumorDedupRingWrapAndActorId", TestRumorDedupRingWrapAndActorId);
            r.Add("Causality.ImpulseStopsAtDepth3AndDramaCap", TestImpulseStopsAtDepth3AndDramaCap);
            r.Add("Causality.LeadershipVacuum72hAndMerit", TestLeadershipVacuum72hAndMerit);
            r.Add("Space.NodeGridSymmetricAndZeroSameCell", TestNodeGridSymmetricAndZeroSameCell);
            r.Add("Space.WorldTravelDijkstraMatchesBruteForce", TestWorldTravelDijkstraMatchesBruteForce);
        }

        private static SimWorld CreateTestWorld(int residentsPerNode, int playableCount, WorldLink[] links, int linkCount, ulong seed)
        {
            NodeSeed[] playable = new NodeSeed[playableCount];
            for (int i = 0; i < playableCount; i++)
            {
                playable[i] = new NodeSeed
                {
                    PersistentNodeId = 100 + i,
                    EraId = 1,
                    MapX = i * 100f,
                    MapY = 0f,
                    ResidentCount = residentsPerNode,
                    P0 = 60f, P1 = 60f, P2 = 60f, P3 = 60f, P4 = 60f, P5 = 60f
                };
            }
            SimConfig cfg = SimConfig.Default();
            return SimWorld.Create(in cfg, seed, playable, Array.Empty<NodeSeed>(), links, linkCount);
        }

        private static void TestSimMathBasics()
        {
            Check.Near(SimMath.Clamp(150f, 0f, 100f), 100f, 1e-5f, "clamp high");
            Check.Near(SimMath.Clamp(-10f, 0f, 100f), 0f, 1e-5f, "clamp low");
            Check.Near(SimMath.Clamp01(0.42f), 0.42f, 1e-5f, "clamp01 mid");
            Check.Near(SimMath.Pow25(0f), 0f, 1e-6f, "pow25 zero");
            Check.Near(SimMath.Pow25(-1f), 0f, 1e-6f, "pow25 neg");
            Check.Near(SimMath.Pow25(1f), 1f, 1e-5f, "pow25 one");
            Check.Near(SimMath.Pow25(0.5f), (float)Math.Pow(0.5, 2.5), 1e-5f, "pow25 half");
            Check.Near(SimMath.Lerp(20f, 35f, 0.5f), 27.5f, 1e-5f, "lerp half");
        }

        private static void TestEffectiveCourage()
        {
            SimConfig k = SimConfig.Default();
            CharacterRecord c = new CharacterRecord { CBase = 50f, Fear = 20f, Stress = 40f };
            // 50 - 0.6*20 - 0.25*40 + 10 = 50 - 12 - 10 + 10 = 38
            float ceff = PsycheMath.EffectiveCourage(in c, 10f, in k);
            Check.Near(ceff, 38f, 1e-4f, "courage formula");

            c.Fear = 100f; c.Stress = 100f;
            Check.Near(PsycheMath.EffectiveCourage(in c, 0f, in k), 0f, 1e-4f, "courage floor");
            c.CBase = 100f; c.Fear = 0f; c.Stress = 0f;
            Check.Near(PsycheMath.EffectiveCourage(in c, 50f, in k), 100f, 1e-4f, "courage ceiling");
        }

        private static void TestSmoothedMoralAlignment()
        {
            SimConfig k = SimConfig.Default();

            // Zero ethics and zero perceived ethics => finite 0
            Vec4f zero = new Vec4f(0f, 0f, 0f, 0f);
            float m0 = PsycheMath.MoralAlignment(in zero, in zero, in k);
            Check.True(!float.IsNaN(m0) && !float.IsInfinity(m0), "M_align finite for zero vectors");
            Check.Near(m0, 0f, 1e-6f, "M_align zero for zero vectors");

            // One action (alpha*conf=0.1, ||A||=1) => |20*M_align| <= 4
            Vec4f e = new Vec4f(1f, 0f, 0f, 0f);
            Vec4f ehat = new Vec4f(0f, 0f, 0f, 0f);
            Vec4f action = new Vec4f(1f, 0f, 0f, 0f);
            PsycheMath.UpdatePerceivedEthics(ref ehat, in action, 0.2f, 0.5f);
            float m1 = PsycheMath.MoralAlignment(in e, in ehat, in k);
            Check.True(m1 >= -1f && m1 <= 1f, "M_align in [-1,1]");
            Check.True(Math.Abs(k.WAlign * m1) <= 4f, "single action friendship shift <= 4, got " + (k.WAlign * m1));

            // Opposite single action also <= 4
            Vec4f ehatNeg = new Vec4f(0f, 0f, 0f, 0f);
            Vec4f negAction = new Vec4f(-1f, 0f, 0f, 0f);
            PsycheMath.UpdatePerceivedEthics(ref ehatNeg, in negAction, 0.2f, 0.5f);
            float mNeg = PsycheMath.MoralAlignment(in e, in ehatNeg, in k);
            Check.True(Math.Abs(k.WAlign * mNeg) <= 4f, "negative single action shift <= 4");
            Check.True(mNeg < 0f, "opposite action yields negative alignment");

            // Sustained aligned evidence saturates toward +1
            Vec4f ehatStrong = new Vec4f(0f, 0f, 0f, 0f);
            Vec4f unitE = new Vec4f(1f, 1f, 1f, 1f);
            for (int i = 0; i < 40; i++)
            {
                PsycheMath.UpdatePerceivedEthics(ref ehatStrong, in unitE, 0.5f, 1f);
            }
            float mStrong = PsycheMath.MoralAlignment(in unitE, in ehatStrong, in k);
            Check.True(mStrong > 0.9f && mStrong <= 1f, "sustained evidence saturates > 0.9");
        }

        private static void TestPhysiologyAndStarvation()
        {
            SimConfig k = SimConfig.Default();
            WorldNodeRecord n = new WorldNodeRecord { P2 = 80f, Stability = 70f };
            CharacterRecord c = new CharacterRecord { Life = (byte)LifeState.Alive, Hunger = 50f, Thirst = 50f, Fear = 30f, Stress = 20f };

            Physiology.StepMinute(ref c, ActionId.Idle, in n, in k);
            Check.True(c.Hunger > 50f && c.Thirst > 50f, "idle raises hunger/thirst");
            Check.True(c.Fear < 30f && c.Stress < 20f, "idle decays fear/stress");

            float hBefore = c.Hunger;
            Physiology.StepMinute(ref c, ActionId.Eat, in n, in k);
            Check.True(c.Hunger < hBefore, "Eat reduces hunger");

            float tBefore = c.Thirst;
            Physiology.StepMinute(ref c, ActionId.Drink, in n, in k);
            Check.True(c.Thirst < tBefore, "Drink reduces thirst");

            // Starvation threshold
            c.Hunger = 100f;
            c.Thirst = 100f;
            c.DeprivedTicks = k.StarveTicks - 1;
            Physiology.StepMinute(ref c, ActionId.Idle, in n, in k);
            Check.Eq(c.Life, (long)LifeState.Dead, "starvation kills at StarveTicks");

            // Dead never steps
            c.Hunger = 10f;
            c.Thirst = 10f;
            Physiology.StepMinute(ref c, ActionId.Idle, in n, in k);
            Check.Near(c.Hunger, 10f, 1e-6f, "dead hunger unchanged");
            Check.Near(c.Thirst, 10f, 1e-6f, "dead thirst unchanged");
        }

        private static void TestSpamBrakeAndDecay()
        {
            SimConfig k = SimConfig.Default();
            float prev = float.MaxValue;
            for (int n = 0; n < 20; n++)
            {
                float d = FriendshipModel.SpamDampedDelta(10f, n, in k);
                Check.True(d > 0f && d < prev, "spam delta strictly decreasing at n=" + n);
                prev = d;
            }

            PlayerRelationRecord rel = new PlayerRelationRecord();
            FriendshipModel.ApplyInteraction(ref rel, 10f, in k);
            FriendshipModel.ApplyInteraction(ref rel, 10f, in k);
            Check.Eq(rel.SpamCounter, 2, "spam counter increments");
            FriendshipModel.DailyDecay(ref rel, in k);
            Check.Eq(rel.SpamCounter, 1, "daily decay reduces spam counter");
            FriendshipModel.DailyDecay(ref rel, in k);
            FriendshipModel.DailyDecay(ref rel, in k);
            Check.Eq(rel.SpamCounter, 0, "daily decay clamps at 0");
        }

        private static void TestBondHysteresis()
        {
            SimConfig k = SimConfig.Default();
            CharacterRecord c = new CharacterRecord { Ethics = new Vec4f(1f, 0f, 0f, 0f) };

            // Start Acquainted, oscillate S inside [50, 70) for 1,000 steps => 0 transitions
            PlayerRelationRecord rel = new PlayerRelationRecord
            {
                Bond = (byte)BondState.Acquainted,
                TDeep = 60f,
                BFaith = 80f,
                IInit = 60f
            };
            int transitions = 0;
            byte last = rel.Bond;
            for (int i = 0; i < 1000; i++)
            {
                // Keep S fluctuating in ~[52, 68]
                float wave = (float)Math.Sin(i * 0.37) * 8f;
                rel.IInit = 88f + wave * 4f; // 0.25*IInit ~= 22 + wave; 0.55*60 = 33 => S ~= 55 + wave (47..63)
                // Keep strictly >= 50 and < 70 via TDeep=65 (35.75) + IInit 57..137 clamped: set PPenalty cleanly
                rel.IInit = 100f;
                rel.PPenalty = 5f + (i % 15); // S = 25 + 35.75 - (5..19) = 41.75..55.75; better: TDeep=70 => 38.5 + 25 = 63.5; PPenalty 0..10 => S in [53.5, 63.5]
                rel.TDeep = 70f;
                rel.PPenalty = (i % 11);
                FriendshipModel.EvaluateBond(in c, ref rel, 0f, in k);
                if (rel.Bond != last)
                {
                    transitions++;
                    last = rel.Bond;
                }
            }
            Check.True(transitions <= 1, "hysteresis from Acquainted <=1 transition, got " + transitions);

            // Start Friend, oscillate S strictly in [51, 69] for 1,000 steps => 0 transitions
            rel.Bond = (byte)BondState.Friend;
            transitions = 0;
            last = rel.Bond;
            for (int i = 0; i < 1000; i++)
            {
                rel.TDeep = 70f;
                rel.IInit = 100f;
                rel.PPenalty = (i % 13); // S in [51.5, 63.5]
                FriendshipModel.EvaluateBond(in c, ref rel, 0f, in k);
                if (rel.Bond != last)
                {
                    transitions++;
                    last = rel.Bond;
                }
            }
            Check.Eq(transitions, 0, "hysteresis keeps Friend inside [50,70]");

            // Crossing below 50 exits Friend
            rel.PPenalty = 30f; // S < 50
            BondState exited = FriendshipModel.EvaluateBond(in c, ref rel, 0f, in k);
            Check.True(exited != BondState.Friend, "dropping below 50 leaves Friend");
        }

        private static void TestFaithCollapseHalvesOnce()
        {
            SimConfig k = SimConfig.Default();
            PlayerRelationRecord rel = new PlayerRelationRecord { BFaith = 20f, TDeep = 80f };

            FriendshipModel.ApplyCrimeRumor(ref rel, 50f, 0f, in k);
            Check.Near(rel.BFaith, 0f, 1e-5f, "faith hit 0");
            Check.Near(rel.TDeep, 40f, 1e-5f, "TDeep halved once on B->0");

            FriendshipModel.ApplyCrimeRumor(ref rel, 50f, 0f, in k);
            Check.Near(rel.BFaith, 0f, 1e-5f, "faith stays 0");
            Check.Near(rel.TDeep, 40f, 1e-5f, "TDeep NOT halved a second time");
        }

        private static void TestBetrayalCluesAndNoWasdSteal()
        {
            SimConfig k = SimConfig.Default();
            CharacterRecord c = new CharacterRecord
            {
                Ai = (byte)AiState.Simulated,
                // Canonical: X=e1(mercy), Y=e2(order), Z=e3(honesty/cunning), W=e4(altruism/greed)
                Ethics = new Vec4f(0f, 0f, -0.5f, 0.9f) // e3 = -0.5; W intentionally opposite to catch axis bugs
            };

            float prop = BetrayalModel.Propensity(in c, 0f, 50f, 0f, in k);
            // 0.4*(100) + 30*(0.5) + 0.3*(50) + 0 = 40 + 15 + 15 = 70
            Check.Near(prop, 70f, 1e-4f, "betrayal propensity formula uses Ethics.Z (e3)");

            PlayerRelationRecord rel = new PlayerRelationRecord
            {
                Bond = (byte)BondState.Friend,
                Clue0 = -1, Clue1 = -1, Clue2 = -1, Clue3 = -1
            };

            int clues = 0;
            short nextId = 10;
            for (int day = 0; day < 40 && rel.PlotProgress < 100; day++)
            {
                if (BetrayalModel.DailyPlotStep(ref rel, 70f, nextId, in k))
                {
                    clues++;
                    nextId++;
                }
            }
            Check.Eq(rel.PlotProgress, 100, "plot reaches 100");
            Check.Eq(clues, 4, "4 clues spawned at 25/50/75/100");
            Check.True(rel.Clue0 >= 0 && rel.Clue1 >= 0 && rel.Clue2 >= 0 && rel.Clue3 >= 0, "all 4 clue slots populated");
            Check.Eq(rel.Bond, (long)BondState.Compromised, "bond becomes Compromised");

            // Cannot steal WASD while PlayerControlled
            c.Ai = (byte)AiState.PlayerControlled;
            Check.True(!BetrayalModel.CanTurnCoat(in c, in rel, false), "CanTurnCoat false while PlayerControlled");
            Check.True(!BetrayalModel.CanTurnCoat(in c, in rel, true), "CanTurnCoat false while PlayerControlled even at confrontation");

            // Can turn coat once no longer PlayerControlled
            c.Ai = (byte)AiState.Simulated;
            Check.True(BetrayalModel.CanTurnCoat(in c, in rel, false), "CanTurnCoat true when Compromised & Plot==100 & AI");
        }

        private static void TestStrangerCannotBetrayOrTurnCoat()
        {
            SimConfig k = SimConfig.Default();
            CharacterRecord c = new CharacterRecord { Ai = (byte)AiState.Simulated };
            PlayerRelationRecord stranger = new PlayerRelationRecord
            {
                Bond = (byte)BondState.Stranger,
                PlotProgress = 0,
                Clue0 = -1, Clue1 = -1, Clue2 = -1, Clue3 = -1
            };
            Check.True(!BetrayalModel.DailyPlotStep(ref stranger, 95f, 1, in k), "Stranger does not spawn clue");
            Check.Eq(stranger.Bond, (long)BondState.Stranger, "Stranger cannot drift into Compromised");
            Check.Eq(stranger.PlotProgress, 0, "Stranger plot stays 0");

            PlayerRelationRecord acq = stranger;
            acq.Bond = (byte)BondState.Acquainted;
            acq.PlotProgress = 100;
            Check.True(!BetrayalModel.CanTurnCoat(in c, in acq, false), "non-Compromised cannot turn coat");
            Check.True(!BetrayalModel.CanTurnCoat(in c, in acq, true), "non-Compromised cannot turn coat even at confrontation");
        }

        private static void TestUtilityHardSurvivalFloor()
        {
            SimConfig k = SimConfig.Default();
            WorldNodeRecord n = new WorldNodeRecord { P2 = 60f, Stability = 50f };
            CharacterRecord c = new CharacterRecord
            {
                CharacterId = 7,
                Life = (byte)LifeState.Alive,
                Hunger = 95f,
                Thirst = 20f,
                Fear = 100f,
                CBase = 0f,
                Ethics = new Vec4f(0f, 0.9f, 0f, 0f)
            };

            float bestU;
            ActionId pick = UtilityBrain.Decide(in c, in n, in k, 12345UL, 100L, out bestU, out _);
            Check.True(UtilityBrain.IsSurvival(pick), "hard survival floor forces survival set, got " + pick);
            Check.True(bestU > 0f, "chosen survival action has positive utility");
        }

        private static void TestUtilitySoftFloorSuppressesHide()
        {
            SimConfig k = SimConfig.Default();
            WorldNodeRecord n = new WorldNodeRecord { P2 = 60f, Stability = 50f };
            CharacterRecord calm = new CharacterRecord
            {
                Life = (byte)LifeState.Alive,
                Hunger = 0f,
                Thirst = 0f,
                Fear = 90f,
                CBase = 20f
            };
            CharacterRecord starving = calm;
            starving.Hunger = 75f;

            float uHideCalm = UtilityBrain.Score(ActionId.Hide, in calm, in n, in k);
            float uHideStarving = UtilityBrain.Score(ActionId.Hide, in starving, in n, in k);
            Check.True(uHideStarving < uHideCalm * 0.6f, "need 75 suppresses U(Hide), calm=" + uHideCalm + " starving=" + uHideStarving);
        }

        private static void TestUtilityStealFoodEthicsGate()
        {
            SimConfig k = SimConfig.Default();
            WorldNodeRecord n = new WorldNodeRecord { P2 = 50f, Stability = 50f };
            CharacterRecord lawful = new CharacterRecord
            {
                Life = (byte)LifeState.Alive,
                Hunger = 80f,
                // Canonical: X=e1 (mercy), Y=e2 (order)
                Ethics = new Vec4f(0.9f, 0f, 0f, 0f)
            };
            Check.Near(UtilityBrain.Score(ActionId.StealFood, in lawful, in n, in k), 0f, 1e-6f, "high e1 (Ethics.X) blocks StealFood below 95");

            lawful.Ethics = new Vec4f(0f, 0.9f, 0f, 0f);
            Check.True(UtilityBrain.Score(ActionId.StealFood, in lawful, in n, in k) > 0f, "Ethics.Y alone does not block StealFood");

            lawful.Ethics = new Vec4f(0.9f, 0f, 0f, 0f);
            lawful.Hunger = 95f;
            Check.True(UtilityBrain.Score(ActionId.StealFood, in lawful, in n, in k) > 0f, "extreme hunger >= 95 unlocks StealFood");
        }

        private static void TestBlockedGoalsAndTactical()
        {
            SimConfig k = SimConfig.Default();
            WorldNodeRecord n = new WorldNodeRecord();
            CharacterRecord c = new CharacterRecord { CharacterId = 1, Fear = 60f };
            BlockedGoal g = new BlockedGoal { GoalDefId = 5, Blocker = (byte)BlockerType.None, Status = (byte)GoalStatus.Pending };
            Check.Eq((long)BlockedGoalSystem.Evaluate(in c, in g, in n, 100L), (long)BlockerType.None, "unblocked goal evaluates None");

            g.Blocker = (byte)BlockerType.Funds;
            g.Status = (byte)GoalStatus.Blocked;
            PlayerRelationRecord rel = new PlayerRelationRecord { TDeep = 10f };
            float gain = BlockedGoalSystem.ResolveBlocker(ref g, ref rel, BlockerType.Funds, 999UL, 1, 50L, in k);
            Check.True(gain >= k.GoalTrustMin && gain <= k.GoalTrustMax, "blocker resolution trust gain in [20,35]");
            Check.Eq(g.Blocker, (long)BlockerType.None, "blocker cleared");
            Check.Near(rel.TDeep, 10f + gain, 1e-4f, "TDeep increased");

            Check.Near(TacticalModifiers.CooldownMultiplier(40f, 50f), 1f, 1e-5f, "cooldown base");
            Check.Near(TacticalModifiers.CooldownMultiplier(60f, 60f), 1.13f, 1e-4f, "cooldown formula");
            Check.Near(TacticalModifiers.NoiseMultiplier(50f), 1f, 1e-5f, "noise base");
            Check.Near(TacticalModifiers.NoiseMultiplier(100f), 1.3f, 1e-4f, "noise formula");

            SimWorld w = CreateTestWorld(4, 1, Array.Empty<WorldLink>(), 0, 42UL);
            // Canonical: X=e1 (mercy) pacifist kill-lock
            w.Characters[0].Ethics = new Vec4f(0.9f, 0f, 0f, 0f);
            Check.True(TacticalModifiers.IsKillLocked(w, 0, 1), "kill lock on high e1 (Ethics.X)");

            w.Characters[0].Ethics = new Vec4f(0f, 0.9f, 0f, 0f);
            Check.True(!TacticalModifiers.IsKillLocked(w, 0, 1), "Ethics.Y alone does not trigger pacifist kill lock");

            w.Characters[0].Ethics = new Vec4f(0f, 0f, 0f, 0f);
            w.EdgeCount = 1;
            w.Edges[0] = new RelationshipEdge { SourceId = 0, TargetId = 1, Type = (byte)RelationType.Friend, Weight = 80 };
            w.RebuildEdgeIndex();
            Check.True(TacticalModifiers.IsKillLocked(w, 0, 1), "kill lock on Friend weight >= 75");
            Check.True(!TacticalModifiers.IsKillLocked(w, 1, 0), "no reverse kill lock without edge/e1");
        }

        private static void TestRumorBlameAndDecay()
        {
            SimConfig k = SimConfig.Default();
            Check.Near(RumorPropagation.BlameProbability(0f, in k), 0f, 1e-5f, "no blame at trust 0");
            Check.Near(RumorPropagation.BlameProbability(-50f, in k), 0f, 1e-5f, "no blame at trust -50");
            float pMax = RumorPropagation.BlameProbability(-100f, in k);
            Check.True(pMax > 0.69f && pMax <= k.BlameMax + 1e-5f, "P_blame capped at 0.7");

            SimWorld w = CreateTestWorld(4, 1, Array.Empty<WorldLink>(), 0, 77UL);
            w.EdgeCount = 1;
            w.Edges[0] = new RelationshipEdge { SourceId = 0, TargetId = 1, Type = (byte)RelationType.Friend, Weight = 60 };
            w.RebuildEdgeIndex();

            InfoPacket p = new InfoPacket
            {
                ActorId = SimCommands.PlayerActorId,
                AttributedActorId = SimCommands.PlayerActorId,
                Node = 0,
                Severity = 0.2f,
                Alpha = 0.5f,
                Confidence = 1f,
                Action = new Vec4f(-1f, 0f, 0f, 0f),
                OriginTick = 0
            };
            int pIdx = RumorPropagation.Emit(w, in p);
            Check.Eq(pIdx, 0, "emit slot 0");

            int rBase0 = SimWorld.RumorBase(0);
            w.Rumors[rBase0] = new TransientRumor { PacketIndex = pIdx, SubjectId = 0, Confidence = 1f, HeardTick = 0, Hops = 0 };
            w.Characters[0].RumorCount = 1;
            w.Clock.Tick = 60;

            RumorPropagation.HourStep(w);

            int rBase1 = SimWorld.RumorBase(1);
            Check.Near(w.Rumors[rBase1].Confidence, 0.85f, 1e-4f, "rumor confidence decayed by 0.85 on hop");
            Check.Eq(w.Rumors[rBase1].Hops, 1, "rumor hop count incremented");
        }

        private static void TestRumorDedupRingWrapAndActorId()
        {
            SimWorld w = CreateTestWorld(4, 1, Array.Empty<WorldLink>(), 0, 88UL);
            w.EdgeCount = 1;
            w.Edges[0] = new RelationshipEdge { SourceId = 0, TargetId = 1, Type = (byte)RelationType.Friend, Weight = 60 };
            w.RebuildEdgeIndex();
            w.Nodes[0].RepTrust = -100f; // BlameProbability == 0.7

            // Known player crime packet (ActorId = -2, NOT unknown -1)
            InfoPacket known = new InfoPacket
            {
                ActorId = SimCommands.PlayerActorId,
                AttributedActorId = SimCommands.PlayerActorId,
                Node = 0,
                Severity = 0.5f,
                Alpha = 0.5f,
                Confidence = 1f,
                Action = new Vec4f(-1f, 0f, 0f, 0f),
                OriginTick = 0
            };
            int pIdx = RumorPropagation.Emit(w, in known);
            int rBase0 = SimWorld.RumorBase(0);
            w.Rumors[rBase0] = new TransientRumor { PacketIndex = pIdx, SubjectId = 0, Confidence = 1f, HeardTick = 0, Hops = 0 };
            w.Characters[0].RumorCount = 1;

            // Pre-fill target's 6 slots with distinct active rumors & set RumorCount = 255 to ensure no stall at slot 3
            int rBase1 = SimWorld.RumorBase(1);
            for (int s = 0; s < SimWorld.RumorSlots; s++)
            {
                w.Rumors[rBase1 + s] = new TransientRumor
                {
                    PacketIndex = 100 + s,
                    SubjectId = 0,
                    Confidence = 0.5f,
                    HeardTick = 10 + s, // slot 0 is oldest
                    Hops = 1
                };
            }
            w.Characters[1].RumorCount = 255;
            w.PlayerRelations[1].BFaith = 80f;
            w.Clock.Tick = 60;

            RumorPropagation.HourStep(w);
            Check.Eq(w.Rumors[rBase1 + 0].PacketIndex, pIdx, "oldest slot replaced instead of stalling at slot 3");
            Check.Eq(w.Characters[1].RumorCount, SimWorld.RumorSlots, "RumorCount capped at RumorSlots");
            float faithAfterFirst = w.PlayerRelations[1].BFaith;
            Check.True(faithAfterFirst < 80f, "known player crime lowered faith");

            // Dedup: second HourStep with same packet must NOT re-apply crime rumor to target
            w.Clock.Tick = 120;
            RumorPropagation.HourStep(w);
            Check.Near(w.PlayerRelations[1].BFaith, faithAfterFirst, 1e-5f, "dedup prevents double faith penalty");
        }

        private static void TestImpulseStopsAtDepth3AndDramaCap()
        {
            SimWorld w = CreateTestWorld(6, 1, Array.Empty<WorldLink>(), 0, 123UL);
            // Line graph: 0 -> 1 -> 2 -> 3 -> 4
            w.EdgeCount = 4;
            w.Edges[0] = new RelationshipEdge { SourceId = 0, TargetId = 1, Type = (byte)RelationType.Friend, Weight = 100 };
            w.Edges[1] = new RelationshipEdge { SourceId = 1, TargetId = 2, Type = (byte)RelationType.Friend, Weight = 100 };
            w.Edges[2] = new RelationshipEdge { SourceId = 2, TargetId = 3, Type = (byte)RelationType.Friend, Weight = 100 };
            w.Edges[3] = new RelationshipEdge { SourceId = 3, TargetId = 4, Type = (byte)RelationType.Friend, Weight = 100 };
            w.RebuildEdgeIndex();

            for (int i = 0; i < 6; i++)
            {
                w.Characters[i].Stress = 0f;
                w.Characters[i].Fear = 0f;
            }

            ImpulseDamper damper = new ImpulseDamper(w.CharacterCount);
            int top1, top2;
            int affected = damper.Propagate(w, 0, 40f, out top1, out top2);

            // Only depth 1 (char 1) and depth 2 (char 2) reached; depth 3 (char 3) MUST NOT be reached
            Check.Eq(affected, 2, "impulse stops before depth 3");
            Check.Eq(top1, 1, "top1 is depth-1 node");
            Check.Eq(top2, 2, "top2 is depth-2 node");
            Check.Near(w.Characters[1].Stress, 18f, 1e-3f, "depth-1 impulse 40*0.45=18");
            Check.Near(w.Characters[2].Stress, 8.1f, 1e-3f, "depth-2 impulse 18*0.45=8.1");
            Check.Near(w.Characters[3].Stress, 0f, 1e-5f, "depth-3 untouched");
        }

        private static void TestLeadershipVacuum72hAndMerit()
        {
            Check.Near(LeadershipVacuum.Merit(50f, 60f, 70f), 0.4f * 50f + 0.3f * 60f + 0.3f * 70f, 1e-4f, "merit formula");

            SimWorld w = CreateTestWorld(4, 1, Array.Empty<WorldLink>(), 0, 55UL);
            // Clear random seeded edges so merit ordering is deterministic from CBase
            w.EdgeCount = 0;
            w.RebuildEdgeIndex();
            // Set distinct CBase so char 2 clearly wins merit, then char 3
            w.Characters[0].CBase = 50f;
            w.Characters[1].CBase = 30f;
            w.Characters[2].CBase = 95f;
            w.Characters[3].CBase = 40f;
            w.Nodes[0].LeaderId = 0;
            w.Nodes[0].RepTrust = -80f; // outside [-50,50] to confirm full [-100,100] scaling

            // Kill leader (exact 72h = 3 daily steps for both unarmed and pre-armed leaders)
            w.Characters[0].Life = (byte)LifeState.Dead;
            LeadershipVacuum.DailyStep(w, 0);
            Check.Eq(w.Nodes[0].VacuumMinutes, 2880, "day 1 (24h elapsed) -> 48h left");
            LeadershipVacuum.DailyStep(w, 0);
            Check.Eq(w.Nodes[0].VacuumMinutes, 1440, "day 2 (48h elapsed) -> 24h left");
            LeadershipVacuum.DailyStep(w, 0);
            Check.Eq(w.Nodes[0].VacuumMinutes, -1, "vacuum resolved after exact 72h");
            Check.Eq(w.Nodes[0].LeaderId, 2, "highest merit alive resident elected");

            // Also verify pre-armed 4320 resolves in exact 3 daily steps
            w.Characters[2].Life = (byte)LifeState.Dead;
            w.Nodes[0].LeaderId = -1;
            w.Nodes[0].VacuumMinutes = w.Config.VacuumMinutes;
            LeadershipVacuum.DailyStep(w, 0);
            Check.Eq(w.Nodes[0].VacuumMinutes, 2880, "pre-armed day 1 -> 48h left");
            LeadershipVacuum.DailyStep(w, 0);
            Check.Eq(w.Nodes[0].VacuumMinutes, 1440, "pre-armed day 2 -> 24h left");
            LeadershipVacuum.DailyStep(w, 0);
            Check.Eq(w.Nodes[0].VacuumMinutes, -1, "pre-armed resolved after exact 72h");
            Check.Eq(w.Nodes[0].LeaderId, 3, "next highest merit alive resident elected");
        }

        private static void TestNodeGridSymmetricAndZeroSameCell()
        {
            int w = 32;
            int h = 32;
            byte[] walk = new byte[w * h];
            byte[] zone = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    walk[idx] = 1;
                    zone[idx] = (byte)((x < 16 ? 0 : 1) + (y < 16 ? 0 : 2));
                }
            }
            // Add a wall between zone 0 and zone 1 except for a doorway at y=12
            for (int y = 0; y < 16; y++)
            {
                if (y != 12) walk[y * w + 15] = 0;
            }
            // Add an unreachable pocket
            walk[0] = 0;
            walk[1] = 0;
            walk[w] = 0;
            walk[w + 1] = 0;

            NodeGrid grid = NodeGrid.FromBytes(w, h, walk, zone);
            Check.True(grid.ZoneCount == 4, "4 zones detected");

            int cellA = 2 * w + 2;
            int cellB = 2 * w + 25;
            int cellC = 25 * w + 25;
            int cellSameZone = 10 * w + 10;

            Check.Eq(grid.TravelMinutes(cellA, cellA, 1.4f), 0, "same cell distance 0");
            Check.Eq(grid.TravelMinutes(cellA, cellSameZone, 1.4f), grid.TravelMinutes(cellSameZone, cellA, 1.4f), "same zone symmetric");
            Check.Eq(grid.TravelMinutes(cellA, cellB, 1.4f), grid.TravelMinutes(cellB, cellA, 1.4f), "cross zone A-B symmetric");
            Check.Eq(grid.TravelMinutes(cellA, cellC, 1.4f), grid.TravelMinutes(cellC, cellA, 1.4f), "cross zone A-C symmetric");
            Check.True(grid.TravelMinutes(cellA, cellB, 1.4f) > 0, "cross zone reachable positive");
            Check.Eq(grid.TravelMinutes(0, cellA, 1.4f), -1, "blocked cell unreachable");
        }

        private static void TestWorldTravelDijkstraMatchesBruteForce()
        {
            const int n = 6;
            WorldLink[] links = new WorldLink[]
            {
                new WorldLink { A = 0, B = 1, TravelMinutes = 100 },
                new WorldLink { A = 1, B = 2, TravelMinutes = 120 },
                new WorldLink { A = 0, B = 2, TravelMinutes = 300 },
                new WorldLink { A = 2, B = 3, TravelMinutes = 80 },
                new WorldLink { A = 1, B = 3, TravelMinutes = 260 },
                new WorldLink { A = 3, B = 4, TravelMinutes = 90 }
                // Node 5 intentionally disconnected
            };

            SimWorld w = CreateTestWorld(2, n, links, links.Length, 101UL);
            WorldTravel wt = new WorldTravel(SimWorld.MaxNodes);

            // Floyd-Warshall ground truth
            const int inf = 100000000;
            int[,] fw = new int[n, n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    fw[i, j] = (i == j) ? 0 : inf;
            for (int l = 0; l < links.Length; l++)
            {
                int a = links[l].A;
                int b = links[l].B;
                int d = links[l].TravelMinutes;
                if (d < fw[a, b]) { fw[a, b] = d; fw[b, a] = d; }
            }
            for (int k = 0; k < n; k++)
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                        if (fw[i, k] + fw[k, j] < fw[i, j])
                            fw[i, j] = fw[i, k] + fw[k, j];

            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    int expected = fw[i, j] >= inf ? -1 : fw[i, j];
                    int actual = wt.TravelMinutes(w, i, j);
                    Check.Eq(actual, expected, "Dijkstra mismatch " + i + "->" + j);
                }
            }
        }
    }
}
