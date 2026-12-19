namespace Core.Simulation
{
    /// <summary>
    /// Zero-GC deterministic inter-village caravan trade system running at Hour barriers.
    /// Exact money conservation: EscrowCoins is prepaid from Dest.Till at departure,
    /// paid to Origin.Till on arrival, or refunded to Dest.Till on ambush/cut-road.
    /// </summary>
    public static class CaravanSystem
    {
        public const int MaxCaravans = 14;
        public const long DispatchCadenceTicks = 360L; // Every 6 hours

        private static readonly byte[] LinkOutGood = new byte[]
        {
            (byte)GoodId.Grain,  // L0: V1 -> V2
            (byte)GoodId.Grain,  // L1: V1 -> V3
            (byte)GoodId.Bread,  // L2: V2 -> V4
            (byte)GoodId.Tools,  // L3: V3 -> V4
            (byte)GoodId.Ore,    // L4: V3 -> V5
            (byte)GoodId.Meal,   // L5: V4 -> V6
            (byte)GoodId.Timber  // L6: V5 -> V6
        };

        private static readonly byte[] LinkBackGood = new byte[]
        {
            (byte)GoodId.Bread,  // L0: V2 -> V1
            (byte)GoodId.Tools,  // L1: V3 -> V1
            (byte)GoodId.Remedy, // L2: V4 -> V2
            (byte)GoodId.Grain,  // L3: V4 -> V3
            (byte)GoodId.Timber, // L4: V5 -> V3
            (byte)GoodId.Salt,   // L5: V6 -> V4
            (byte)GoodId.Salt    // L6: V6 -> V5
        };

        public static void Init(SimWorld w)
        {
            if (w.Caravans == null || w.Caravans.Length < MaxCaravans)
            {
                w.Caravans = new CaravanRecord[MaxCaravans];
            }
            w.CaravanCount = 0;

            int lc = w.LinkCount;
            for (int i = 0; i < lc && w.CaravanCount + 1 < MaxCaravans; i++)
            {
                ref readonly WorldLink l = ref w.Links[i];
                if (l.A < 0 || l.B < 0 || l.A >= w.NodeCount || l.B >= w.NodeCount) continue;
                byte outG = i < LinkOutGood.Length ? LinkOutGood[i] : (byte)GoodId.Grain;
                byte backG = i < LinkBackGood.Length ? LinkBackGood[i] : (byte)GoodId.Bread;

                int idxA = w.CaravanCount++;
                w.Caravans[idxA] = new CaravanRecord
                {
                    CaravanId = idxA,
                    LinkIdx = (byte)i,
                    OriginNode = (byte)l.A,
                    DestNode = (byte)l.B,
                    GoodId = outG,
                    State = (byte)CaravanState.Idle
                };

                int idxB = w.CaravanCount++;
                w.Caravans[idxB] = new CaravanRecord
                {
                    CaravanId = idxB,
                    LinkIdx = (byte)i,
                    OriginNode = (byte)l.B,
                    DestNode = (byte)l.A,
                    GoodId = backG,
                    State = (byte)CaravanState.Idle
                };
            }
        }

        public static void Hour(SimWorld w)
        {
            if (w.Caravans == null || w.CaravanCount <= 0) return;
            long now = w.Clock.Tick;
            int v4Guards = CountAliveGuards(w, 3);
            bool v4Vacuum = w.NodeCount > 3 && w.Nodes[3].VacuumMinutes > 0;

            for (int i = 0; i < w.CaravanCount; i++)
            {
                ref CaravanRecord c = ref w.Caravans[i];
                if (c.OriginNode >= w.NodeCount || c.DestNode >= w.NodeCount || c.LinkIdx >= w.LinkCount) continue;
                ref WorldNodeRecord orig = ref w.Nodes[c.OriginNode];
                ref WorldNodeRecord dest = ref w.Nodes[c.DestNode];
                ref readonly WorldLink link = ref w.Links[c.LinkIdx];
                if (orig.Type != (byte)NodeType.Playable || dest.Type != (byte)NodeType.Playable) continue;

                if (c.State == (byte)CaravanState.InTransit)
                {
                    if (now < c.ArriveTick) continue;

                    // Deterministic ambush check scaled by Link.Danger, reduced by V4 Guards, raised by V4 Vacuum.
                    int riskPct = link.Danger * 12 + (v4Vacuum ? 20 : 0) - v4Guards * 4;
                    if (riskPct < 2) riskPct = 2;
                    else if (riskPct > 75) riskPct = 75;
                    ulong roll = DetRng.Hash(w.Rng.WorldSeed, c.CaravanId, now, 808) % 100UL;

                    if (roll < (ulong)riskPct)
                    {
                        // Ambushed: refund escrow strictly to Dest.Till; cargo is lost.
                        dest.Till += c.EscrowCoins;
                        c.EscrowCoins = 0;
                        c.Qty = 0;
                        c.State = (byte)CaravanState.Ambushed;
                    }
                    else
                    {
                        // Delivered: pay escrow strictly to Origin.Till; deliver cargo to Dest.
                        orig.Till += c.EscrowCoins;
                        c.EscrowCoins = 0;
                        int newStock = EconomyRules.GetStock(in dest, c.GoodId) + c.Qty;
                        EconomyRules.SetStock(ref dest, c.GoodId, newStock);
                        c.Qty = 0;
                        c.State = (byte)CaravanState.Idle;
                    }
                }
                else
                {
                    // Dispatch check on cadence (Idle or recovering from prior Ambush).
                    if ((now % DispatchCadenceTicks) != 0 && (now % 60L) != 0) continue;
                    if (((now / 60L) + i) % 6L != 0L) continue;

                    int origStock = EconomyRules.GetStock(in orig, c.GoodId);
                    int destStock = EconomyRules.GetStock(in dest, c.GoodId);
                    int destTarget = EconomyRules.TargetStock(32, c.GoodId);
                    if (origStock < 6 || destStock >= destTarget * 3) continue;

                    int qty = origStock / 4;
                    if (qty < 2) qty = 2;
                    else if (qty > 12) qty = 12;

                    int unitPrice = EconomyRules.GetPrice(in dest, c.GoodId);
                    int cost = qty * unitPrice;
                    if (dest.Till < unitPrice) continue;
                    if (cost > dest.Till)
                    {
                        qty = dest.Till / unitPrice;
                        if (qty < 1) continue;
                        cost = qty * unitPrice;
                    }

                    // Move coins into EscrowCoins and remove goods from origin.
                    dest.Till -= cost;
                    c.EscrowCoins = cost;
                    c.Qty = (ushort)qty;
                    EconomyRules.SetStock(ref orig, c.GoodId, origStock - qty);
                    c.DepartTick = now;
                    c.ArriveTick = now + (link.TravelMinutes > 0 ? link.TravelMinutes : 180);
                    c.State = (byte)CaravanState.InTransit;
                }
            }
        }

        private static int CountAliveGuards(SimWorld w, int nodeIdx)
        {
            if (nodeIdx < 0 || nodeIdx >= w.NodeCount) return 0;
            ref readonly WorldNodeRecord n = ref w.Nodes[nodeIdx];
            if (n.CharBlockStart < 0) return 0;
            int end = n.CharBlockStart + SimWorld.SlotsPerPlayableNode;
            if (end > w.CharacterCount) end = w.CharacterCount;
            int count = 0;
            for (int c = n.CharBlockStart; c < end; c++)
            {
                if (w.Characters[c].CharacterId >= 0 &&
                    (LifeState)w.Characters[c].Life == LifeState.Alive &&
                    w.Characters[c].Profession == (byte)ProfessionId.Guard)
                {
                    count++;
                }
            }
            return count;
        }
    }
}
