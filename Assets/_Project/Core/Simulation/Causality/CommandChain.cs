using System;

namespace Core.Simulation
{
    /// <summary>
    /// Autonomous Ruler -> Officer -> Guard chain of command.
    /// Evaluates live node threats (breaches, external hostility, unpaid unrest, food shortage, dark risk)
    /// and writes a deterministic PatrolDirective on each playable WorldNodeRecord.
    /// Zero GC, zero Unity dependencies.
    /// </summary>
    public static class CommandChain
    {
        public const long DirectiveDurationTicks = 60L;
        public const long BreachFreshTicks = 1440L;
        public const long JobUnsafeTicks = 720L;

        public static void EvaluateAll(SimWorld w, long tick)
        {
            if (w == null) return;
            for (int n = 0; n < w.NodeCount; n++)
            {
                EvaluateNode(w, n, tick);
            }
        }

        public static void EvaluateNode(SimWorld w, int nodeIdx, long tick)
        {
            if (w == null || nodeIdx < 0 || nodeIdx >= w.NodeCount) return;
            ref WorldNodeRecord node = ref w.Nodes[nodeIdx];
            if (node.Type != (byte)NodeType.Playable || node.CharBlockStart < 0) return;

            int issuerId = ResolveIssuer(w, in node);
            bool hasFreshBreach = TryGetFreshestBreach(in node, tick, BreachFreshTicks, out BreachReport breach);
            bool orderActive = node.PatrolIssuerId == issuerId
                && node.PatrolIssuerId >= 0
                && tick < node.PatrolExpiryTick
                && node.PatrolReason != (byte)DirectiveReason.None;
            // Respect active directive until expiry unless interrupted by a fresh breach or leadership change.
            if (orderActive && !hasFreshBreach)
            {
                return;
            }

            node.PatrolIssuerId = issuerId;
            node.PatrolExpiryTick = tick + DirectiveDurationTicks;

            if (issuerId < 0)
            {
                node.PatrolZone = (byte)SimZones.ZonePlaza;
                node.PatrolReason = (byte)DirectiveReason.VacuumSelfDefense;
                node.PatrolUrgency = 20;
                return;
            }

            // 1. Fresh breach takes highest priority — send guards straight to the breached zone.
            if (hasFreshBreach)
            {
                int z = (breach.Zone >= 0 && breach.Zone < SimZones.ZoneCount) ? breach.Zone : SimZones.ZonePlaza;
                node.PatrolZone = (byte)z;
                node.PatrolReason = (byte)DirectiveReason.RecentBreach;
                node.PatrolUrgency = 92;
                return;
            }

            // 2. External hostility pressures the Trade Gate.
            if (node.ExtHostility >= 50f)
            {
                node.PatrolZone = (byte)SimZones.ZoneTradeGate;
                node.PatrolReason = (byte)DirectiveReason.ExternalThreat;
                node.PatrolUrgency = 78;
                return;
            }

            // 3. Unpaid wages cause resentment -> protect the Manor.
            if (node.UnpaidDays >= 1)
            {
                node.PatrolZone = (byte)SimZones.ZoneManor;
                node.PatrolReason = (byte)DirectiveReason.UnpaidUnrest;
                node.PatrolUrgency = 75;
                return;
            }

            // 4. Severe bread shortage raises unrest -> watch Bakery / Market.
            if (node.StockBread < 30)
            {
                node.PatrolZone = (byte)(((tick / 60L) & 1L) == 0L ? SimZones.ZoneBakery : SimZones.ZoneMarketSell);
                node.PatrolReason = (byte)DirectiveReason.LowFoodUnrest;
                node.PatrolUrgency = 70;
                return;
            }

            // 5. High darkness risk -> patrol Black Market or Trade Gate.
            float dark = CausalUtility.ComputeDarkness(tick);
            if (dark >= 0.55f)
            {
                node.PatrolZone = (byte)(((tick / 60L) & 1L) == 0L ? SimZones.ZoneBlackMarket : SimZones.ZoneTradeGate);
                node.PatrolReason = (byte)DirectiveReason.DarkCrimeRisk;
                node.PatrolUrgency = 65;
                return;
            }

            // 6. Calm routine rotation across key civic districts.
            long slot = (tick / 120L) + node.PersistentNodeId;
            int idx = (int)(slot % 4L);
            if (idx < 0) idx += 4;
            switch (idx)
            {
                case 0: node.PatrolZone = (byte)SimZones.ZonePlaza; break;
                case 1: node.PatrolZone = (byte)SimZones.ZoneMarketSell; break;
                case 2: node.PatrolZone = (byte)SimZones.ZoneManor; break;
                default: node.PatrolZone = (byte)SimZones.ZoneWork; break;
            }
            node.PatrolReason = (byte)DirectiveReason.RoutinePresence;
            node.PatrolUrgency = 42;
        }

        private static int ResolveIssuer(SimWorld w, in WorldNodeRecord node)
        {
            int start = node.CharBlockStart;
            int end = start + SimWorld.SlotsPerPlayableNode;
            if (end > w.CharacterCount) end = w.CharacterCount;

            if (node.LeaderId >= 0)
            {
                for (int c = start; c < end; c++)
                {
                    ref readonly CharacterRecord ch = ref w.Characters[c];
                    if (ch.CharacterId == node.LeaderId && ch.Life == (byte)LifeState.Alive)
                    {
                        return ch.CharacterId;
                    }
                }
            }

            // Acting officer fallback: highest-scoring alive Guard (if no vacuum takeover yet).
            int bestId = -1;
            float bestScore = float.NegativeInfinity;
            for (int c = start; c < end; c++)
            {
                ref readonly CharacterRecord ch = ref w.Characters[c];
                if (ch.Life != (byte)LifeState.Alive || ch.Profession != (byte)ProfessionId.Guard)
                {
                    continue;
                }
                float s = LeaderScoring.ScoreCandidate(in ch);
                if (s > bestScore || (s == bestScore && (bestId < 0 || ch.CharacterId < bestId)))
                {
                    bestScore = s;
                    bestId = ch.CharacterId;
                }
            }
            return bestId;
        }

        public static bool TryGetFreshestBreach(in WorldNodeRecord node, long tick, long maxAge, out BreachReport best)
        {
            best = default;
            long bestTick = long.MinValue;
            ConsiderBreach(in node.B0, tick, maxAge, ref best, ref bestTick);
            ConsiderBreach(in node.B1, tick, maxAge, ref best, ref bestTick);
            ConsiderBreach(in node.B2, tick, maxAge, ref best, ref bestTick);
            return bestTick != long.MinValue;
        }

        private static void ConsiderBreach(in BreachReport br, long tick, long maxAge, ref BreachReport best, ref long bestTick)
        {
            if (br.Kind == 0 || br.Tick <= 0) return;
            long age = tick - br.Tick;
            if (age < 0 || age > maxAge) return;
            if (br.Tick > bestTick)
            {
                best = br;
                bestTick = br.Tick;
            }
        }

        public static bool IsZoneRecentlyBreached(in WorldNodeRecord node, int zoneId, long tick, long maxAge)
        {
            return IsBreachAt(in node.B0, zoneId, tick, maxAge)
                || IsBreachAt(in node.B1, zoneId, tick, maxAge)
                || IsBreachAt(in node.B2, zoneId, tick, maxAge);
        }

        private static bool IsBreachAt(in BreachReport br, int zoneId, long tick, long maxAge)
        {
            if (br.Kind == 0 || br.Tick <= 0 || br.Zone != zoneId) return false;
            long age = tick - br.Tick;
            return age >= 0 && age <= maxAge;
        }

        /// <summary>
        /// Resolves where a patrolling character actually goes and whether they obeyed the directive.
        /// </summary>
        public static int ResolvePatrolZone(in CharacterRecord ch, in WorldNodeRecord node, long tick, out DecisionReason reason)
        {
            if (node.PatrolIssuerId < 0)
            {
                reason = DecisionReason.VacuumDrift;
                return ch.FamilyId % SimZones.FamilyCount;
            }

            float obey = 0.55f
                + 0.45f * ch.Ethics.Y
                - 0.25f * node.UnpaidDays
                - (ch.Energy < 20f ? 0.30f : 0f)
                - (ch.Fear > 65f ? 0.25f : 0f);

            if (node.UnpaidDays >= 2 && obey < 0.35f)
            {
                reason = DecisionReason.RefusedOrder;
                return SimZones.ZoneRestInn;
            }

            reason = DecisionReason.OrderedPatrol;
            int target = node.PatrolZone;
            if (target < 0 || target >= SimZones.ZoneCount)
            {
                target = SimZones.ZonePlaza;
            }
            return target;
        }
    }
}
