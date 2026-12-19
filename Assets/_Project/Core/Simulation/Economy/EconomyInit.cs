namespace Core.Simulation
{
    /// <summary>
    /// Deterministic profession assignment (Fisher-Yates) and conserved money initialization.
    /// Runs only at world creation / dynamic node append (zero hot-path cost).
    /// </summary>
    public static class EconomyInit
    {
        public static void InitializeNode(SimWorld w, int nodeIdx)
        {
            ref WorldNodeRecord node = ref w.Nodes[nodeIdx];
            if (node.Type != (byte)NodeType.Playable || node.CharBlockStart < 0)
            {
                return;
            }

            // Initialize starting prices, tax rate, and working stocks drawn deterministically.
            node.PriceGrain = EconomyRules.BaseSellPrice[0];
            node.PriceBread = EconomyRules.BaseSellPrice[1];
            node.PriceOre = EconomyRules.BaseSellPrice[2];
            node.PriceTools = EconomyRules.BaseSellPrice[3];
            node.PriceRemedy = EconomyRules.BaseSellPrice[4];
            node.PriceMeal = EconomyRules.BaseSellPrice[5];
            node.PriceTimber = EconomyRules.BaseSellPrice[6];
            node.PriceSalt = EconomyRules.BaseSellPrice[7];
            node.TaxPct = EconomyRules.DefaultTaxPct;
            node.UnpaidDays = 0;

            int blockStart = node.CharBlockStart;
            int blockEnd = blockStart + SimWorld.SlotsPerPlayableNode;
            if (blockEnd > w.CharacterCount) blockEnd = w.CharacterCount;

            int[] activeChars = new int[SimWorld.SlotsPerPlayableNode];
            int aliveCount = 0;
            int leaderChar = -1;
            for (int c = blockStart; c < blockEnd; c++)
            {
                if (w.Characters[c].CharacterId < 0) continue;
                if (c == node.LeaderId)
                {
                    leaderChar = c;
                    continue;
                }
                activeChars[aliveCount++] = c;
            }

            int totalResidents = aliveCount + (leaderChar >= 0 ? 1 : 0);
            if (totalResidents < 1) totalResidents = 1;

            // Fund node Treasury & Till from OutsideReserve (strict conservation).
            int tDraw = w.OutsideReserve >= EconomyRules.StartTreasuryPerNode ? EconomyRules.StartTreasuryPerNode : w.OutsideReserve;
            node.Treasury = tDraw;
            w.OutsideReserve -= tDraw;

            int tillDraw = w.OutsideReserve >= EconomyRules.StartTillPerNode ? EconomyRules.StartTillPerNode : w.OutsideReserve;
            node.Till = tillDraw;
            w.OutsideReserve -= tillDraw;

            // Seed opening stocks around 1 day of target stock so day-1 chains run smoothly.
            for (int g = 0; g < EconomyRules.GoodCount; g++)
            {
                EconomyRules.SetStock(ref node, g, EconomyRules.TargetStock(totalResidents, g));
            }

            // Deterministic Fisher-Yates shuffle of non-leader residents.
            ulong seed = w.Rng.WorldSeed;
            long tick = w.Clock.Tick;
            for (int i = aliveCount - 1; i > 0; i--)
            {
                int j = (int)(DetRng.Hash(seed, nodeIdx * 1000 + i, tick, 401) % (ulong)(i + 1));
                int tmp = activeChars[i];
                activeChars[i] = activeChars[j];
                activeChars[j] = tmp;
            }

            // Leader is always the Ruler at the Manor.
            if (leaderChar >= 0)
            {
                ApplyResidentEconomy(w, leaderChar, ProfessionId.Ruler, true);
            }

            // Build scaled quota for non-leader professions (1..10 skipping Ruler=4).
            int cursor = 0;
            int[] order = new int[] { 0, 1, 2, 3, 5, 6, 7, 8, 10 };
            for (int oi = 0; oi < order.Length; oi++)
            {
                int p = order[oi];
                int q = (EconomyRules.BaseQuota65[p] * totalResidents + 32) / 65;
                if (q < 1 && aliveCount > cursor) q = 1;
                for (int k = 0; k < q && cursor < aliveCount; k++)
                {
                    ApplyResidentEconomy(w, activeChars[cursor++], (ProfessionId)p, false);
                }
            }

            // Remaining residents become Laborers.
            while (cursor < aliveCount)
            {
                ApplyResidentEconomy(w, activeChars[cursor++], ProfessionId.Laborer, false);
            }
        }

        private static void ApplyResidentEconomy(SimWorld w, int c, ProfessionId prof, bool isLeader)
        {
            ref CharacterRecord ch = ref w.Characters[c];
            ch.Profession = (byte)prof;
            ch.JobSite = EconomyRules.DefaultJobSite(prof, ch.CharacterId);
            ch.WorkMin = 0;
            ch.FoodPts = (ushort)(EconomyRules.FoodPtsPerBread * 2); // Start with 2 loaves worth
            ch.ToolDur = (prof == ProfessionId.Farmer || prof == ProfessionId.Miner)
                ? (byte)(EconomyRules.ToolDurabilityMax / 2)
                : (byte)0;

            int draw = w.OutsideReserve >= EconomyRules.StartCoinsPerResident
                ? EconomyRules.StartCoinsPerResident
                : w.OutsideReserve;
            ch.Coins = draw;
            w.OutsideReserve -= draw;
            if (isLeader && w.OutsideReserve >= 30)
            {
                ch.Coins += 30;
                w.OutsideReserve -= 30;
            }
        }

        public static void LockMoneySupply(SimWorld w)
        {
            long sum = EconomyRules.SumTotalMoney(w);
            w.MoneySupply = sum > int.MaxValue ? int.MaxValue : (int)sum;
        }
    }
}
