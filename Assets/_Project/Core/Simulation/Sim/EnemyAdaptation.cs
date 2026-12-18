namespace Core.Simulation
{
    public static class EnemyAdaptation
    {
        private const int ActivationDelayMinutes = 1440; // 1 day to deploy countermeasure

        public static void OnPlayerDefeated(SimWorld w, int node, in BreachReport r)
        {
            if (node < 0 || node >= w.NodeCount)
            {
                return;
            }

            ref WorldNodeRecord n = ref w.Nodes[node];
            if (n.Type != (byte)NodeType.Playable)
            {
                return;
            }

            // Record breach in rolling 3-slot history
            n.B2 = n.B1;
            n.B1 = n.B0;
            n.B0 = r;

            int start = n.SecuritySlotStart;
            if (start < 0)
            {
                return;
            }

            int end = start + SimWorld.SecuritySlotsPerNode;
            if (end > w.SecuritySlots.Length)
            {
                end = w.SecuritySlots.Length;
            }

            for (int i = start; i < end; i++)
            {
                ref SecuritySlotState slot = ref w.SecuritySlots[i];
                if (slot.Counters == r.Kind && slot.State == (byte)SlotState.Dormant)
                {
                    slot.State = (byte)SlotState.Activating;
                    slot.ActivatedTick = w.Clock.Tick + ActivationDelayMinutes;
                    if (slot.ReinforcementChar < 0)
                    {
                        int reserve = w.AllocateReserveSlot(node);
                        if (reserve >= 0)
                        {
                            slot.ReinforcementChar = w.Characters[reserve].CharacterId;
                            ref CharacterRecord reinf = ref w.Characters[reserve];
                            reinf.Life = (byte)LifeState.Alive;
                            reinf.Ai = (byte)AiState.Simulated;
                            reinf.CurrentNode = (short)node;
                            reinf.HomeNode = (short)node;
                            reinf.Hunger = 10f;
                            reinf.Thirst = 10f;
                            reinf.Fear = 10f;
                            reinf.Stress = 10f;
                            reinf.Despair = 0f;
                            reinf.DeprivedTicks = 0;
                            reinf.LastSimTick = w.Clock.Tick;
                        }
                    }
                    break;
                }
            }
        }

        public static void DailyStep(SimWorld w)
        {
            long now = w.Clock.Tick;
            for (int n = 0; n < w.NodeCount; n++)
            {
                ref WorldNodeRecord node = ref w.Nodes[n];
                if (node.Type != (byte)NodeType.Playable)
                {
                    continue;
                }

                int start = node.SecuritySlotStart;
                if (start < 0)
                {
                    continue;
                }

                int end = start + SimWorld.SecuritySlotsPerNode;
                if (end > w.SecuritySlots.Length)
                {
                    end = w.SecuritySlots.Length;
                }

                for (int i = start; i < end; i++)
                {
                    ref SecuritySlotState slot = ref w.SecuritySlots[i];
                    if (slot.State == (byte)SlotState.Activating && now >= slot.ActivatedTick)
                    {
                        slot.State = (byte)SlotState.Active;
                        node.P1 = SimMath.Clamp(node.P1 + 3f, 0f, 100f); // Security pillar boost
                    }
                }
            }
        }
    }
}
