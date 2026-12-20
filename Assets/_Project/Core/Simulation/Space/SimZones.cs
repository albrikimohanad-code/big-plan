using System;

namespace Core.Simulation
{
    /// <summary>
    /// Pure, deterministic village zone layout and minute-by-minute character locomotion on the 64x64 cell grid.
    /// Zero allocations, zero floating-point drift, bit-identical between StepSpan and StepOne.
    /// Zone IDs: 0..5 = Family Homes, 6 = Work, 7 = MarketBuy, 8 = MarketSell, 9 = BlackMarket, 10 = RestInn, 11 = Plaza.
    /// </summary>
    public static class SimZones
    {
        public const int FamilyCount = 6;
        public const int ZoneWork = 6;
        public const int ZoneMarketBuy = 7;
        public const int ZoneMarketSell = 8;
        public const int ZoneBlackMarket = 9;
        public const int ZoneRestInn = 10;
        public const int ZonePlaza = 11;
        public const int ZoneBakery = 12;
        public const int ZoneMine = 13;
        public const int ZoneSmithy = 14;
        public const int ZoneClinic = 15;
        public const int ZoneBarracks = 16;
        public const int ZoneManor = 17;
        public const int ZoneTradeGate = 18;
        public const int ZoneCount = 19;

        public const int GridSize = 64;
        public const int MaxCellCoord = 63;
        public const int MaxCellsPerMinute = 2;

        private static readonly byte[] ZoneCenterX = new byte[ZoneCount]
        {
            52, // Home 0 (E)
            42, // Home 1 (NE)
            22, // Home 2 (NW)
            12, // Home 3 (W)
            22, // Home 4 (SW)
            42, // Home 5 (SE)
            20, // 6: Work
            40, // 7: MarketBuy
            44, // 8: MarketSell
            18, // 9: BlackMarket
            32, // 10: RestInn
            32  // 11: Plaza
            , 29, 8, 11, 41, 23, 32, 60
        };

        private static readonly byte[] ZoneCenterZ = new byte[ZoneCount]
        {
            32, // Home 0 (E)
            49, // Home 1 (NE)
            49, // Home 2 (NW)
            32, // Home 3 (W)
            15, // Home 4 (SW)
            15, // Home 5 (SE)
            22, // 6: Work (Farm)
            22, // 7: MarketBuy
            30, // 8: MarketSell
            44, // 9: BlackMarket
            16, // 10: RestInn (Tavern)
            32  // 11: Plaza
            , 23, 8, 24, 38, 35, 54, 22
        };

        public static void GetZoneCenterCell(int zoneId, out ushort cx, out ushort cz)
        {
            if (zoneId < 0 || zoneId >= ZoneCount)
            {
                zoneId = ZonePlaza;
            }
            cx = ZoneCenterX[zoneId];
            cz = ZoneCenterZ[zoneId];
        }

        public static int ResolveTargetZone(in CharacterRecord ch, in WorldNodeRecord node, ActionId action, long tick, out DecisionReason overrideReason)
        {
            overrideReason = DecisionReason.None;
            int homeZone = ch.FamilyId % FamilyCount;
            bool isDark = CausalUtility.ComputeDarkness(tick) >= 0.55f;

            switch (action)
            {
                case ActionId.Sleep:
                case ActionId.Hide:
                    return homeZone;

                case ActionId.Work:
                    return (ch.JobSite < ZoneCount) ? ch.JobSite : ZoneWork;

                case ActionId.Eat:
                case ActionId.Drink:
                    return ((ch.CharacterId & 1) == 0) ? ZoneMarketBuy : ZoneRestInn;

                case ActionId.Forage:
                case ActionId.StealFood:
                    return ((ch.CharacterId & 1) == 0) ? ZoneBlackMarket : ZoneMarketSell;

                case ActionId.Socialize:
                case ActionId.Gossip:
                    return ((ch.CharacterId % 3) == 0) ? ZoneRestInn : ZonePlaza;

                case ActionId.Patrol:
                    return CommandChain.ResolvePatrolZone(in ch, in node, tick, out overrideReason);

                case ActionId.PursueGoal:
                {
                    int mod = ch.CharacterId % 3;
                    if (mod == 0) return ZoneBlackMarket;
                    if (mod == 1) return ZoneMarketSell;
                    return ZoneWork;
                }

                case ActionId.Flee:
                    return (homeZone + 3) % FamilyCount;

                default: // Idle
                    return isDark ? homeZone : ZonePlaza;
            }
        }

        public static void ResolveTargetCell(int zoneId, int charId, out ushort tx, out ushort tz)
        {
            if (zoneId < 0 || zoneId >= ZoneCount)
            {
                zoneId = ZonePlaza;
            }

            int absId = charId < 0 ? -charId : charId;
            int dx = (absId % 5) - 2;
            int dz = ((absId / 5) % 5) - 2;

            int x = ZoneCenterX[zoneId] + dx;
            int z = ZoneCenterZ[zoneId] + dz;

            if (x < 0) x = 0;
            else if (x > MaxCellCoord) x = MaxCellCoord;
            if (z < 0) z = 0;
            else if (z > MaxCellCoord) z = MaxCellCoord;

            tx = (ushort)x;
            tz = (ushort)z;
        }

        /// <summary>
        /// Advances character grid coordinates toward the deterministic target cell of <paramref name="action"/>
        /// by up to <see cref="MaxCellsPerMinute"/> cells along each axis and updates <see cref="CharacterRecord.Zone"/>
        /// once the character arrives inside the destination zone.
        /// </summary>
        public static void StepMovement(ref CharacterRecord ch, in WorldNodeRecord node, ActionId action, long tick)
        {
            if (ch.Life != (byte)LifeState.Alive)
            {
                return;
            }

            int targetZone = ResolveTargetZone(in ch, in node, action, tick, out DecisionReason overrideReason);
            if (action == ActionId.Patrol && overrideReason != DecisionReason.None)
            {
                ch.LastReason = (byte)overrideReason;
            }

            ushort tx;
            ushort tz;
            ResolveTargetCell(targetZone, ch.CharacterId, out tx, out tz);

            int cx = ch.CellX;
            int cz = ch.CellZ;

            int dx = tx - cx;
            if (dx > MaxCellsPerMinute) dx = MaxCellsPerMinute;
            else if (dx < -MaxCellsPerMinute) dx = -MaxCellsPerMinute;

            int dz = tz - cz;
            if (dz > MaxCellsPerMinute) dz = MaxCellsPerMinute;
            else if (dz < -MaxCellsPerMinute) dz = -MaxCellsPerMinute;

            cx += dx;
            cz += dz;

            if (cx < 0) cx = 0;
            else if (cx > MaxCellCoord) cx = MaxCellCoord;
            if (cz < 0) cz = 0;
            else if (cz > MaxCellCoord) cz = MaxCellCoord;

            ch.CellX = (ushort)cx;
            ch.CellZ = (ushort)cz;

            int remX = tx - cx;
            if (remX < 0) remX = -remX;
            int remZ = tz - cz;
            if (remZ < 0) remZ = -remZ;

            if (remX <= 3 && remZ <= 3)
            {
                ch.Zone = (short)targetZone;
            }
        }
    }
}
