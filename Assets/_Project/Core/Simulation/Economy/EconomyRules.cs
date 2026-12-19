namespace Core.Simulation
{
    /// <summary>
    /// Canonical constants and pure integer formulas for the closed-loop Living Economy.
    /// Zero allocations, zero floats, deterministic across all runtimes.
    /// </summary>
    public static class EconomyRules
    {
        public const int ProfessionCount = 11;
        public const int GoodCount = 8;

        public const int StartCoinsPerResident = 30;
        public const int StartCoinsReserve = 10;
        public const int StartTreasuryPerNode = 1500;
        public const int StartTillPerNode = 600;
        public const int InitialOutsideReserve = 100000;
        public const int DefaultTaxPct = 10;
        public const int ToolDurabilityMax = 32;
        public const int FoodPtsCap = 160;
        public const int FoodPtsPerBread = 32;
        public const int FoodPtsPerMeal = 48;

        // Starting headcount quota per 65 residents (scaled proportionally for smaller nodes).
        public static readonly byte[] BaseQuota65 = new byte[ProfessionCount]
        {
            6,  // 0 Guard
            10, // 1 Farmer
            2,  // 2 Smith
            3,  // 3 Trader
            1,  // 4 Ruler (always LeaderId)
            2,  // 5 Healer
            3,  // 6 Baker
            4,  // 7 Miner
            2,  // 8 Innkeeper
            29, // 9 Laborer
            3   // 10 Outlaw
        };

        // Sell prices S_g (Market -> Buyer). Buy price B_g = S_g - max(1, S_g/8).
        public static readonly byte[] BaseSellPrice = new byte[GoodCount] { 12, 10, 10, 40, 20, 16, 14, 16 };
        public static readonly byte[] MinSellPrice = new byte[GoodCount] { 6, 5, 5, 20, 10, 8, 7, 8 };
        public static readonly byte[] MaxSellPrice = new byte[GoodCount] { 30, 30, 30, 120, 60, 40, 36, 40 };

        // Daily target stock T_g in tenths per alive resident (so T_g = (alive * TargetTenths[g] + 9) / 10).
        public static readonly byte[] TargetTenthsPerAlive = new byte[GoodCount]
        {
            15, // Grain:  1.5 * alive
            30, // Bread:  3.0 * alive
            3,  // Ore:    0.3 * alive
            1,  // Tools:  0.1 * alive
            1,  // Remedy: 0.1 * alive
            5,  // Meal:   0.5 * alive
            2,  // Timber: 0.2 * alive
            2   // Salt:   0.2 * alive
        };

        public static int GetProductionMultiplier(int nodeIdx, int goodIdx)
        {
            if (nodeIdx == 0 && goodIdx == (int)GoodId.Grain) return 2; // V1 Frontier breadbasket
            if (nodeIdx == 2 && (goodIdx == (int)GoodId.Ore || goodIdx == (int)GoodId.Tools)) return 2; // V3 Iron Mine
            if (nodeIdx == 4 && goodIdx == (int)GoodId.Remedy) return 2; // V5 Timber Valley clinic
            return 1;
        }

        public static int BuyPrice(int sellPrice)
        {
            int margin = sellPrice / 8;
            if (margin < 1) margin = 1;
            int buy = sellPrice - margin;
            return buy < 1 ? 1 : buy;
        }

        public static int TargetStock(int alive, int goodIdx)
        {
            if (alive < 1) alive = 1;
            int t = (alive * TargetTenthsPerAlive[goodIdx] + 9) / 10;
            return t < 2 ? 2 : t;
        }

        public static int TaxExemptFloor(int breadSellPrice)
        {
            return 9 * (breadSellPrice < 1 ? 1 : breadSellPrice);
        }

        public static byte DefaultJobSite(ProfessionId prof, int charId)
        {
            switch (prof)
            {
                case ProfessionId.Guard: return (byte)SimZones.ZoneBarracks;
                case ProfessionId.Farmer: return (byte)SimZones.ZoneWork;
                case ProfessionId.Smith: return (byte)SimZones.ZoneSmithy;
                case ProfessionId.Trader: return (byte)SimZones.ZoneMarketSell;
                case ProfessionId.Ruler: return (byte)SimZones.ZoneManor;
                case ProfessionId.Healer: return (byte)SimZones.ZoneClinic;
                case ProfessionId.Baker: return (byte)SimZones.ZoneBakery;
                case ProfessionId.Miner: return (byte)SimZones.ZoneMine;
                case ProfessionId.Innkeeper: return (byte)SimZones.ZoneRestInn;
                case ProfessionId.Outlaw: return (byte)SimZones.ZoneBlackMarket;
                default: // Laborer split between Farm and Mine
                    return ((charId & 1) == 0) ? (byte)SimZones.ZoneWork : (byte)SimZones.ZoneMine;
            }
        }

        public static long SumTotalMoney(SimWorld w)
        {
            long sum = w.OutsideReserve;
            for (int n = 0; n < w.NodeCount; n++)
            {
                if (w.Nodes[n].Type != (byte)NodeType.Playable) continue;
                sum += w.Nodes[n].Treasury;
                sum += w.Nodes[n].Till;
            }
            for (int c = 0; c < w.CharacterCount; c++)
            {
                if (w.Characters[c].CharacterId >= 0)
                {
                    sum += w.Characters[c].Coins;
                }
            }
            if (w.Caravans != null)
            {
                for (int i = 0; i < w.CaravanCount; i++)
                {
                    sum += w.Caravans[i].EscrowCoins;
                }
            }
            return sum;
        }

        public static int GetStock(in WorldNodeRecord n, int g)
        {
            switch (g)
            {
                case 0: return n.StockGrain;
                case 1: return n.StockBread;
                case 2: return n.StockOre;
                case 3: return n.StockTools;
                case 4: return n.StockRemedy;
                case 5: return n.StockMeal;
                case 6: return n.StockTimber;
                case 7: return n.StockSalt;
                default: return 0;
            }
        }

        public static void SetStock(ref WorldNodeRecord n, int g, int val)
        {
            if (val < 0) val = 0;
            else if (val > ushort.MaxValue) val = ushort.MaxValue;
            ushort u = (ushort)val;
            switch (g)
            {
                case 0: n.StockGrain = u; break;
                case 1: n.StockBread = u; break;
                case 2: n.StockOre = u; break;
                case 3: n.StockTools = u; break;
                case 4: n.StockRemedy = u; break;
                case 5: n.StockMeal = u; break;
                case 6: n.StockTimber = u; break;
                case 7: n.StockSalt = u; break;
            }
        }

        public static int GetPrice(in WorldNodeRecord n, int g)
        {
            int p;
            switch (g)
            {
                case 0: p = n.PriceGrain; break;
                case 1: p = n.PriceBread; break;
                case 2: p = n.PriceOre; break;
                case 3: p = n.PriceTools; break;
                case 4: p = n.PriceRemedy; break;
                case 5: p = n.PriceMeal; break;
                case 6: p = n.PriceTimber; break;
                case 7: p = n.PriceSalt; break;
                default: p = 10; break;
            }
            return p < 1 ? BaseSellPrice[g] : p;
        }

        public static void SetPrice(ref WorldNodeRecord n, int g, int val)
        {
            if (val < MinSellPrice[g]) val = MinSellPrice[g];
            else if (val > MaxSellPrice[g]) val = MaxSellPrice[g];
            byte b = (byte)val;
            switch (g)
            {
                case 0: n.PriceGrain = b; break;
                case 1: n.PriceBread = b; break;
                case 2: n.PriceOre = b; break;
                case 3: n.PriceTools = b; break;
                case 4: n.PriceRemedy = b; break;
                case 5: n.PriceMeal = b; break;
                case 6: n.PriceTimber = b; break;
                case 7: n.PriceSalt = b; break;
            }
        }
    }
}
