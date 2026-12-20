namespace Core.Simulation
{
    public static class CharacterStepper
    {
        private const float Inv60 = 1f / 60f;

        /// <summary>
        /// Advances character <paramref name="c"/> up to <paramref name="targetTick"/> (at most <paramref name="maxSteps"/> ticks),
        /// hoisting invariant character/node/config state and replacing per-tick modulo with a cadence countdown.
        /// Produces bit-identical results to repeated <see cref="StepOne"/> calls.
        /// </summary>
        public static int StepSpan(SimWorld w, EventQueue q, int c, long targetTick, int maxSteps)
        {
            if (maxSteps <= 0)
            {
                return 0;
            }

            ref CharacterRecord ch = ref w.Characters[c];
            if (ch.Life == (byte)LifeState.Dead || ch.LastSimTick >= targetTick)
            {
                return 0;
            }

            long remaining = targetTick - ch.LastSimTick;
            if (remaining > maxSteps)
            {
                remaining = maxSteps;
            }
            int limit = (int)remaining;

            if (ch.Life != (byte)LifeState.Alive)
            {
                int fallbackSteps = 0;
                while (fallbackSteps < limit && ch.Life != (byte)LifeState.Dead && ch.LastSimTick < targetTick)
                {
                    StepOne(w, q, c);
                    fallbackSteps++;
                }
                return fallbackSteps;
            }

            int nodeIdx = ch.CurrentNode;
            if (nodeIdx < 0 || nodeIdx >= w.NodeCount)
            {
                ch.LastSimTick += limit;
                return limit;
            }

            ref readonly WorldNodeRecord node = ref w.Nodes[nodeIdx];
            ref readonly SimConfig cfg = ref w.Config;
            int cadence = cfg.DecisionCadenceTicks;
            if (cadence < 1)
            {
                cadence = 1;
            }

            ulong seed = w.Rng.WorldSeed;
            int charId = ch.CharacterId;
            long nextTick = ch.LastSimTick + 1;

            long mod = (nextTick + charId) % cadence;
            if (mod < 0)
            {
                mod += cadence;
            }
            int toDecide = mod == 0 ? 0 : (int)(cadence - mod);

            float hPerMin = cfg.HungerPerHour * Inv60;
            float tPerMin = cfg.ThirstPerHour * Inv60;
            float fPerMin = cfg.FearDecayPerHour * Inv60;
            float sPerMin = cfg.StressDecayPerHour * Inv60;
            float supplyFactor = 0.5f + 0.5f * SimMath.Clamp01(node.P2 * 0.01f);
            int starveTicks = cfg.StarveTicks;
            float deathValue = (node.LeaderId == charId) ? 60f : 30f;

            int steps = 0;
            while (steps < limit)
            {
                float hungerDelta = hPerMin;
                float thirstDelta = tPerMin;
                float fearDelta = -fPerMin;
                float stressDelta = -sPerMin;
                float despairDelta = -0.02f;
                int localSeq = 0;

                if (toDecide == 0)
                {
                    toDecide = cadence - 1;
                    float bestU;
                    ActionId action = UtilityBrain.Decide(in ch, in node, in cfg, seed, nextTick, out bestU, out DecisionReason reason);
                    ch.CurrentAction = (byte)action;
                    ch.LastReason = (byte)reason;

                    switch (action)
                    {
                        case ActionId.Eat:
                            EconomySystem.ConsumeFoodOnEat(ref ch, ref hungerDelta);
                            break;
                        case ActionId.Drink:
                            thirstDelta -= 4.0f;
                            break;
                        case ActionId.Forage:
                            hungerDelta -= 1.2f * supplyFactor;
                            thirstDelta -= 1.2f * supplyFactor;
                            break;
                        case ActionId.StealFood:
                            hungerDelta -= 2.5f;
                            stressDelta += 0.3f;
                            SimEvent crimeEv = new SimEvent
                            {
                                Tick = nextTick,
                                SourceId = charId,
                                LocalSeq = localSeq++,
                                A = nodeIdx,
                                B = c,
                                Kind = SimEventKind.CrimeWitnessed,
                                Value = 0.35f
                            };
                            q.Push(in crimeEv);
                            break;
                        case ActionId.Sleep:
                            stressDelta -= sPerMin * 2.0f;
                            fearDelta -= fPerMin * 0.5f;
                            break;
                        case ActionId.Hide:
                            fearDelta -= fPerMin * 0.5f;
                            break;
                        case ActionId.Flee:
                            fearDelta -= fPerMin * 0.25f;
                            stressDelta += 0.1f;
                            break;
                        case ActionId.Socialize:
                            stressDelta -= sPerMin * 1.5f;
                            despairDelta -= 0.05f;
                            break;
                        case ActionId.Gossip:
                            if (ch.RumorCount > 0)
                            {
                                SimEvent gossipEv = new SimEvent
                                {
                                    Tick = nextTick,
                                    SourceId = charId,
                                    LocalSeq = localSeq++,
                                    A = nodeIdx,
                                    B = c,
                                    Kind = SimEventKind.Gossip,
                                    Value = 0.1f
                                };
                                q.Push(in gossipEv);
                            }
                            break;
                        case ActionId.Work:
                            hungerDelta += hPerMin * 0.25f;
                            thirstDelta += tPerMin * 0.25f;
                            break;
                    }
                }
                else
                {
                    toDecide--;
                }

                float hunger = SimMath.Clamp(ch.Hunger + hungerDelta, 0f, 100f);
                float thirst = SimMath.Clamp(ch.Thirst + thirstDelta, 0f, 100f);
                float fear = SimMath.Clamp(ch.Fear + fearDelta, 0f, 100f);
                float stress = SimMath.Clamp(ch.Stress + stressDelta, 0f, 100f);

                if (stress > 80f || fear > 80f || hunger >= 95f || thirst >= 95f)
                {
                    despairDelta = 0.05f;
                }
                float despair = SimMath.Clamp(ch.Despair + despairDelta, 0f, 100f);

                ch.Hunger = hunger;
                ch.Thirst = thirst;
                ch.Fear = fear;
                ch.Stress = stress;
                ch.Despair = despair;

                SimZones.StepMovement(ref ch, in node, (ActionId)ch.CurrentAction, nextTick);
                CausalUtility.StepEnergyMinute(ref ch, (ActionId)ch.CurrentAction);
                EconomySystem.TickWorkMinute(ref ch);

                steps++;
                ch.LastSimTick = nextTick;

                if (hunger >= 100f || thirst >= 100f)
                {
                    ch.DeprivedTicks++;
                    if (ch.DeprivedTicks >= starveTicks)
                    {
                        ch.Life = (byte)LifeState.Dead;
                        SimEvent deathEv = new SimEvent
                        {
                            Tick = nextTick,
                            SourceId = charId,
                            LocalSeq = localSeq,
                            A = nodeIdx,
                            B = c,
                            Kind = SimEventKind.CharacterDied,
                            Value = deathValue
                        };
                        q.Push(in deathEv);
                        return steps;
                    }
                }
                else if (ch.DeprivedTicks > 0)
                {
                    ch.DeprivedTicks -= 2;
                    if (ch.DeprivedTicks < 0)
                    {
                        ch.DeprivedTicks = 0;
                    }
                }

                nextTick++;
            }

            return steps;
        }

        public static void StepOne(SimWorld w, EventQueue q, int c)
        {
            ref CharacterRecord ch = ref w.Characters[c];
            if (ch.Life == (byte)LifeState.Dead)
            {
                return;
            }

            long nextTick = ch.LastSimTick + 1;
            if (ch.Life != (byte)LifeState.Alive && ch.Life != (byte)LifeState.Dying)
            {
                ch.LastSimTick = nextTick;
                return;
            }

            int nodeIdx = ch.CurrentNode;
            if (nodeIdx < 0 || nodeIdx >= w.NodeCount)
            {
                ch.LastSimTick = nextTick;
                return;
            }

            ref readonly WorldNodeRecord node = ref w.Nodes[nodeIdx];
            int cadence = w.Config.DecisionCadenceTicks;
            if (cadence < 1)
            {
                cadence = 1;
            }

            ActionId action = ActionId.Idle;
            if (((nextTick + ch.CharacterId) % cadence) == 0)
            {
                float bestU;
                action = UtilityBrain.Decide(in ch, in node, in w.Config, w.Rng.WorldSeed, nextTick, out bestU, out DecisionReason reason);
                ch.CurrentAction = (byte)action;
                ch.LastReason = (byte)reason;
            }

            byte prevLife = ch.Life;
            Physiology.StepMinute(ref ch, action, in node, in w.Config);

            // Clamp critical floats defensively against NaN propagation
            ch.Hunger = SimMath.Clamp(ch.Hunger, 0f, 100f);
            ch.Thirst = SimMath.Clamp(ch.Thirst, 0f, 100f);
            ch.Fear = SimMath.Clamp(ch.Fear, 0f, 100f);
            ch.Stress = SimMath.Clamp(ch.Stress, 0f, 100f);
            ch.Despair = SimMath.Clamp(ch.Despair, 0f, 100f);

            SimZones.StepMovement(ref ch, in node, (ActionId)ch.CurrentAction, nextTick);
            CausalUtility.StepEnergyMinute(ref ch, (ActionId)ch.CurrentAction);
            EconomySystem.TickWorkMinute(ref ch);

            int localSeq = 0;
            if (action == ActionId.StealFood)
            {
                SimEvent ev = new SimEvent
                {
                    Tick = nextTick,
                    SourceId = ch.CharacterId,
                    LocalSeq = localSeq++,
                    A = nodeIdx,
                    B = c,
                    Kind = SimEventKind.CrimeWitnessed,
                    Value = 0.35f
                };
                q.Push(in ev);
            }
            else if (action == ActionId.Gossip && ch.RumorCount > 0)
            {
                SimEvent ev = new SimEvent
                {
                    Tick = nextTick,
                    SourceId = ch.CharacterId,
                    LocalSeq = localSeq++,
                    A = nodeIdx,
                    B = c,
                    Kind = SimEventKind.Gossip,
                    Value = 0.1f
                };
                q.Push(in ev);
            }

            if (prevLife != (byte)LifeState.Dead && ch.Life == (byte)LifeState.Dead)
            {
                SimEvent deathEv = new SimEvent
                {
                    Tick = nextTick,
                    SourceId = ch.CharacterId,
                    LocalSeq = localSeq++,
                    A = nodeIdx,
                    B = c,
                    Kind = SimEventKind.CharacterDied,
                    Value = (node.LeaderId == ch.CharacterId) ? 60f : 30f
                };
                q.Push(in deathEv);
            }

            ch.LastSimTick = nextTick;
        }
    }
}
