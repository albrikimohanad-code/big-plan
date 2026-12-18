namespace Core.Simulation
{
    public static class CharacterStepper
    {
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
                action = UtilityBrain.Decide(in ch, in node, in w.Config, w.Rng.WorldSeed, nextTick, out bestU);
            }

            byte prevLife = ch.Life;
            Physiology.StepMinute(ref ch, action, in node, in w.Config);

            // Clamp critical floats defensively against NaN propagation
            ch.Hunger = SimMath.Clamp(ch.Hunger, 0f, 100f);
            ch.Thirst = SimMath.Clamp(ch.Thirst, 0f, 100f);
            ch.Fear = SimMath.Clamp(ch.Fear, 0f, 100f);
            ch.Stress = SimMath.Clamp(ch.Stress, 0f, 100f);
            ch.Despair = SimMath.Clamp(ch.Despair, 0f, 100f);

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
