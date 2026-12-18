namespace Core.Simulation
{
    public static class LeadershipVacuum
    {
        private const int MinutesPerDay = 1440;

        public static float Merit(float localTrust, float cBase, float factionSupport)
        {
            return 0.4f * localTrust + 0.3f * cBase + 0.3f * factionSupport;
        }

        public static void DailyStep(SimWorld w, int node)
        {
            if (w == null || node < 0 || node >= w.NodeCount)
            {
                return;
            }

            ref WorldNodeRecord n = ref w.Nodes[node];
            if (n.Type != (byte)NodeType.Playable || n.CharBlockStart < 0)
            {
                return;
            }

            int start = n.CharBlockStart;
            int end = start + SimWorld.SlotsPerPlayableNode;
            if (end > w.CharacterCount)
            {
                end = w.CharacterCount;
            }

            bool leaderAlive = false;
            if (n.LeaderId >= 0)
            {
                for (int c = start; c < end; c++)
                {
                    if (w.Characters[c].CharacterId == n.LeaderId)
                    {
                        leaderAlive = w.Characters[c].Life == (byte)LifeState.Alive;
                        break;
                    }
                }
            }

            if (leaderAlive)
            {
                n.VacuumMinutes = -1;
                return;
            }

            if (n.VacuumMinutes < 0)
            {
                n.VacuumMinutes = w.Config.VacuumMinutes;
            }

            n.VacuumMinutes -= MinutesPerDay;
            if (n.VacuumMinutes > 0)
            {
                return;
            }

            // Elect highest-merit Alive resident (ties -> lower CharacterId)
            int bestCharId = -1;
            float bestMerit = float.NegativeInfinity;
            float localTrust = SimMath.Clamp((n.RepTrust + 100f) * 0.5f, 0f, 100f);

            for (int c = start; c < end; c++)
            {
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.Life != (byte)LifeState.Alive)
                {
                    continue;
                }

                float factionSupport = ComputeFactionSupport(w, c);
                float m = Merit(localTrust, ch.CBase, factionSupport);

                if (m > bestMerit || (m == bestMerit && (bestCharId < 0 || ch.CharacterId < bestCharId)))
                {
                    bestMerit = m;
                    bestCharId = ch.CharacterId;
                }
            }

            if (bestCharId >= 0)
            {
                n.LeaderId = bestCharId;
            }
            n.VacuumMinutes = -1;
        }

        private static float ComputeFactionSupport(SimWorld w, int c)
        {
            int begin = w.EdgeBegin(c);
            int end = w.EdgeEnd(c);
            if (end <= begin)
            {
                return 0f;
            }

            float sum = 0f;
            int count = 0;
            for (int e = begin; e < end; e++)
            {
                ref RelationshipEdge edge = ref w.Edges[e];
                if (edge.Weight > 0 &&
                    (edge.Type == (byte)RelationType.Faction ||
                     edge.Type == (byte)RelationType.Friend ||
                     edge.Type == (byte)RelationType.Kin))
                {
                    sum += edge.Weight;
                    count++;
                }
            }

            if (count == 0)
            {
                return 0f;
            }

            return SimMath.Clamp(sum / count, 0f, 100f);
        }
    }
}
