using System.Runtime.CompilerServices;

namespace Core.Simulation
{
    /// <summary>
    /// Zero-GC, integer-only, deterministic living economy engine executing at Hour and Day barriers.
    /// Guarantees strict conservation of MoneySupply and bit-identical LOD parity between StepSpan and StepOne.
    /// </summary>
    public sealed class EconomySystem
    {
        private const int MaxCharsPerNode = SimWorld.SlotsPerPlayableNode;
        private readonly int[] _profChars = new int[EconomyRules.ProfessionCount * MaxCharsPerNode];
        private readonly int[] _profCounts = new int[EconomyRules.ProfessionCount];
        private readonly int[] _famWealth = new int[SimZones.FamilyCount];

        /// <summary>
        /// Shared per-minute helper called by BOTH CharacterStepper.StepSpan and Physiology.StepMinute
        /// so Eat consumption and WorkMin accumulation can never drift between LOD tiers.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ConsumeFoodOnEat(ref CharacterRecord ch, ref float hungerDelta)
        {
            if (ch.FoodPts >= 3)
            {
                ch.FoodPts = (ushort)(ch.FoodPts - 3);
                hungerDelta -= 3.0f;
            }
            else
            {
                hungerDelta -= 0.75f;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void TickWorkMinute(ref CharacterRecord ch)
        {
            if (ch.Life == (byte)LifeState.Alive &&
                ch.CurrentAction == (byte)ActionId.Work &&
                ch.Zone == ch.JobSite &&
                ch.WorkMin < ushort.MaxValue)
            {
                ch.WorkMin++;
            }
        }

        public void Hour(SimWorld w)
        {
            for (int n = 0; n < w.NodeCount; n++)
            {
                ref WorldNodeRecord node = ref w.Nodes[n];
                if (node.Type != (byte)NodeType.Playable || node.CharBlockStart < 0) continue;

                int alive = BuildProfessionLists(w, ref node);
                if (alive <= 0) continue;

                // Keep market Till liquid during busy morning harvests so workers get paid reliably.
                int minTill = 4 * alive;
                int keepTreasury = 10 * alive;
                if (node.Till < minTill && node.Treasury > keepTreasury)
                {
                    int gap = minTill - node.Till;
                    int avail = node.Treasury - keepTreasury;
                    TransferTreasuryToTill(ref node, gap < avail ? gap : avail);
                }

                // 1. Production order: Farmer, Miner, Laborer, Healer, Outlaw, Baker, Smith, Innkeeper.
                ProducePrimary(w, ref node, n, ProfessionId.Farmer, (int)GoodId.Grain, 1);
                ProducePrimary(w, ref node, n, ProfessionId.Miner, (int)GoodId.Ore, 1);
                ProduceLaborers(w, ref node, n);
                ProduceHealers(w, ref node, n);
                ProduceOutlaws(w, ref node);
                TransformGood(w, ref node, n, ProfessionId.Baker, (int)GoodId.Grain, 3, (int)GoodId.Bread, 6);
                TransformGood(w, ref node, n, ProfessionId.Smith, (int)GoodId.Ore, 2, (int)GoodId.Tools, 1);
                TransformGood(w, ref node, n, ProfessionId.Innkeeper, (int)GoodId.Bread, 2, (int)GoodId.Meal, 2);

                // Specialty village goods: V5 Timber Valley produces Timber, V6 Salt Oasis produces Salt.
                if (n == 4 && node.StockTimber < 40) node.StockTimber++;
                if (n == 5 && node.StockSalt < 40) node.StockSalt++;

                // 2. Purchases: hungry villagers buy Meal (at Tavern) or Bread; tool users replace worn Tools.
                ProcessHourlyPurchases(w, ref node);
            }
        }

        public void Day(SimWorld w)
        {
            for (int n = 0; n < w.NodeCount; n++)
            {
                ref WorldNodeRecord node = ref w.Nodes[n];
                if (node.Type != (byte)NodeType.Playable || node.CharBlockStart < 0) continue;

                int alive = BuildProfessionLists(w, ref node);
                if (alive <= 0) continue;

                int breadSell = EconomyRules.GetPrice(in node, (int)GoodId.Bread);
                int floor = EconomyRules.TaxExemptFloor(breadSell);
                int tillTarget = 20 * alive;

                int blockStart = node.CharBlockStart;
                int blockEnd = blockStart + MaxCharsPerNode;
                if (blockEnd > w.CharacterCount) blockEnd = w.CharacterCount;

                // 1. Family pooling (rich members top up poorer kin below floor; player exempt).
                RunFamilyPooling(w, blockStart, blockEnd, floor);

                // 2. Taxes from residents above floor + market surplus tax.
                int taxPct = node.TaxPct > 50 ? 50 : node.TaxPct;
                for (int c = blockStart; c < blockEnd; c++)
                {
                    ref CharacterRecord ch = ref w.Characters[c];
                    if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive || ch.Ai == (byte)AiState.PlayerControlled) continue;
                    if (ch.Coins > floor)
                    {
                        int tax = ((ch.Coins - floor) * taxPct) / 100;
                        TransferCharToTreasury(ref ch, ref node, tax);
                    }
                }
                if (node.Till > tillTarget)
                {
                    int mTax = ((node.Till - tillTarget) * 10) / 100;
                    TransferTillToTreasury(ref node, mTax);
                }

                // 3. Wages from Treasury: Guard = 6*B, Ruler (LeaderId) = 18*B, Healer = 3*B.
                PayDailyWages(w, ref node, blockStart, blockEnd, breadSell);

                // 4. Famine relief: Treasury buys 1 Bread from Till for broke hungry residents (keeps reserve 10*alive).
                int treasuryReserve = 10 * alive;
                for (int c = blockStart; c < blockEnd; c++)
                {
                    ref CharacterRecord ch = ref w.Characters[c];
                    if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive || ch.Ai == (byte)AiState.PlayerControlled) continue;
                    if (ch.Coins < breadSell && ch.FoodPts < EconomyRules.FoodPtsPerBread && node.StockBread > 0 && node.Treasury > treasuryReserve + breadSell)
                    {
                        TransferTreasuryToTill(ref node, breadSell);
                        node.StockBread--;
                        int fp = ch.FoodPts + EconomyRules.FoodPtsPerBread;
                        ch.FoodPts = (ushort)(fp > EconomyRules.FoodPtsCap ? EconomyRules.FoodPtsCap : fp);
                    }
                }

                // 5. Till dividend (50% of surplus to Traders) + emergency loan if Till < 5*alive.
                if (node.Till > tillTarget)
                {
                    int tCount = _profCounts[(int)ProfessionId.Trader];
                    if (tCount > 0)
                    {
                        int pool = (node.Till - tillTarget) / 2;
                        if (n == 1) pool = (node.Till - tillTarget) * 3 / 4; // V2 River Port trader hub bonus
                        int share = pool / tCount;
                        if (share > 0)
                        {
                            for (int i = 0; i < tCount; i++)
                            {
                                int c = GetProfChar(ProfessionId.Trader, i);
                                ref CharacterRecord ch = ref w.Characters[c];
                                if (ch.Ai == (byte)AiState.PlayerControlled) continue;
                                TransferTillToChar(ref node, ref ch, share);
                            }
                        }
                    }
                }
                int tillMin = 5 * alive;
                if (node.Till < tillMin && node.Treasury > treasuryReserve)
                {
                    int gap = tillMin - node.Till;
                    int avail = node.Treasury - treasuryReserve;
                    int loan = gap < avail ? gap : avail;
                    TransferTreasuryToTill(ref node, loan);
                }

                // 6. External trade vs OutsideReserve (capped at 20% of stock).
                ProcessExternalTrade(w, ref node, alive);

                // 7. Remedy purchases for stressed/despairing villagers.
                ProcessRemedyPurchases(w, ref node, blockStart, blockEnd);

                // 8. Prices move ±1/day and spoil surplus above 4*T.
                for (int g = 0; g < EconomyRules.GoodCount; g++)
                {
                    int stock = EconomyRules.GetStock(in node, g);
                    int target = EconomyRules.TargetStock(alive, g);
                    int price = EconomyRules.GetPrice(in node, g);
                    if (stock < target / 2) price++;
                    else if (stock > target * 2) price--;
                    EconomyRules.SetPrice(ref node, g, price);

                    int cap = target * 4;
                    // Perishable spoilage doubles (cap halves) without Salt!
                    if ((g == (int)GoodId.Grain || g == (int)GoodId.Bread || g == (int)GoodId.Meal) && node.StockSalt == 0)
                    {
                        cap = target * 2;
                    }
                    if (stock > cap) EconomyRules.SetStock(ref node, g, cap);
                }

                // 9. Reassign Laborers toward scarcer of Grain / Ore.
                int grainRatio = node.StockGrain * 10 / EconomyRules.TargetStock(alive, (int)GoodId.Grain);
                int oreRatio = node.StockOre * 10 / EconomyRules.TargetStock(alive, (int)GoodId.Ore);
                byte laborSite = (grainRatio <= oreRatio) ? (byte)SimZones.ZoneWork : (byte)SimZones.ZoneMine;
                int lCount = _profCounts[(int)ProfessionId.Laborer];
                for (int i = 0; i < lCount; i++)
                {
                    int c = GetProfChar(ProfessionId.Laborer, i);
                    w.Characters[c].JobSite = laborSite;
                }

                // 10. Dead character inheritance -> lowest-index living kin or Treasury.
                for (int c = blockStart; c < blockEnd; c++)
                {
                    ref CharacterRecord dead = ref w.Characters[c];
                    if (dead.CharacterId < 0 || (LifeState)dead.Life != LifeState.Dead || dead.Coins <= 0 || dead.Ai == (byte)AiState.PlayerControlled) continue;
                    int heir = FindLivingKin(w, blockStart, blockEnd, dead.FamilyId, c);
                    int amt = dead.Coins;
                    dead.Coins = 0;
                    if (heir >= 0) w.Characters[heir].Coins += amt;
                    else node.Treasury += amt;
                }
            }
        }

        private int BuildProfessionLists(SimWorld w, ref WorldNodeRecord node)
        {
            for (int p = 0; p < EconomyRules.ProfessionCount; p++) _profCounts[p] = 0;

            int blockStart = node.CharBlockStart;
            int blockEnd = blockStart + MaxCharsPerNode;
            if (blockEnd > w.CharacterCount) blockEnd = w.CharacterCount;
            int alive = 0;

            for (int c = blockStart; c < blockEnd; c++)
            {
                ref readonly CharacterRecord ch = ref w.Characters[c];
                if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive) continue;
                alive++;
                int p = ch.Profession;
                if (p < 0 || p >= EconomyRules.ProfessionCount) p = (int)ProfessionId.Laborer;
                int idx = _profCounts[p];
                if (idx < MaxCharsPerNode)
                {
                    _profChars[p * MaxCharsPerNode + idx] = c;
                    _profCounts[p] = idx + 1;
                }
            }
            return alive;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int GetProfChar(ProfessionId prof, int i)
        {
            return _profChars[(int)prof * MaxCharsPerNode + i];
        }

        private void ProducePrimary(SimWorld w, ref WorldNodeRecord node, int nodeIdx, ProfessionId prof, int goodIdx, int baseRate)
        {
            int count = _profCounts[(int)prof];
            int buyPrice = EconomyRules.BuyPrice(EconomyRules.GetPrice(in node, goodIdx));
            int mult = EconomyRules.GetProductionMultiplier(nodeIdx, goodIdx);
            for (int i = 0; i < count; i++)
            {
                int c = GetProfChar(prof, i);
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.Ai == (byte)AiState.PlayerControlled) continue;
                int blocks = ch.WorkMin / 30;
                if (blocks <= 0) continue;
                ch.WorkMin = (ushort)(ch.WorkMin % 30);

                int rate = baseRate * mult;
                if (ch.ToolDur > 0)
                {
                    rate *= 2;
                    int td = ch.ToolDur - blocks;
                    ch.ToolDur = (byte)(td > 0 ? td : 0);
                }

                int produced = blocks * rate;
                SellToTill(ref node, ref ch, goodIdx, produced, buyPrice);
            }
        }

        private void ProduceLaborers(SimWorld w, ref WorldNodeRecord node, int nodeIdx)
        {
            int count = _profCounts[(int)ProfessionId.Laborer];
            for (int i = 0; i < count; i++)
            {
                int c = GetProfChar(ProfessionId.Laborer, i);
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.Ai == (byte)AiState.PlayerControlled) continue;
                int blocks = ch.WorkMin / 60; // Half rate
                if (blocks <= 0) continue;
                ch.WorkMin = (ushort)(ch.WorkMin % 60);
                int goodIdx = (ch.JobSite == (byte)SimZones.ZoneMine) ? (int)GoodId.Ore : (int)GoodId.Grain;
                int buyPrice = EconomyRules.BuyPrice(EconomyRules.GetPrice(in node, goodIdx));
                int qty = blocks * EconomyRules.GetProductionMultiplier(nodeIdx, goodIdx);
                SellToTill(ref node, ref ch, goodIdx, qty, buyPrice);
            }
        }

        private void ProduceHealers(SimWorld w, ref WorldNodeRecord node, int nodeIdx)
        {
            int count = _profCounts[(int)ProfessionId.Healer];
            int buyPrice = EconomyRules.BuyPrice(EconomyRules.GetPrice(in node, (int)GoodId.Remedy));
            int mult = EconomyRules.GetProductionMultiplier(nodeIdx, (int)GoodId.Remedy);
            for (int i = 0; i < count; i++)
            {
                int c = GetProfChar(ProfessionId.Healer, i);
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.Ai == (byte)AiState.PlayerControlled) continue;
                int blocks = ch.WorkMin / 60;
                if (blocks <= 0) continue;
                ch.WorkMin = (ushort)(ch.WorkMin % 60);
                SellToTill(ref node, ref ch, (int)GoodId.Remedy, blocks * mult, buyPrice);
            }
        }

        private void ProduceOutlaws(SimWorld w, ref WorldNodeRecord node)
        {
            int count = _profCounts[(int)ProfessionId.Outlaw];
            int guards = _profCounts[(int)ProfessionId.Guard];
            int stealBase = 6 - guards;
            if (stealBase < 1) stealBase = 1;
            for (int i = 0; i < count; i++)
            {
                int c = GetProfChar(ProfessionId.Outlaw, i);
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.Ai == (byte)AiState.PlayerControlled) continue;
                if (ch.WorkMin < 60) continue;
                ch.WorkMin = (ushort)(ch.WorkMin % 60);
                if (node.Till >= stealBase)
                {
                    TransferTillToChar(ref node, ref ch, stealBase);
                }
            }
        }

        private void TransformGood(SimWorld w, ref WorldNodeRecord node, int nodeIdx, ProfessionId prof, int inGood, int inPerBatch, int outGood, int outPerBatch)
        {
            int count = _profCounts[(int)prof];
            int inPrice = EconomyRules.GetPrice(in node, inGood);
            int outBuy = EconomyRules.BuyPrice(EconomyRules.GetPrice(in node, outGood));
            int mult = EconomyRules.GetProductionMultiplier(nodeIdx, outGood);
            for (int i = 0; i < count; i++)
            {
                int c = GetProfChar(prof, i);
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.Ai == (byte)AiState.PlayerControlled) continue;
                int blocks = ch.WorkMin / 30;
                if (blocks <= 0) continue;
                ch.WorkMin = (ushort)(ch.WorkMin % 30);

                for (int b = 0; b < blocks; b++)
                {
                    int inStock = EconomyRules.GetStock(in node, inGood);
                    int inputCost = inPrice * inPerBatch;
                    if (inStock < inPerBatch || ch.Coins < inputCost) break;
                    TransferCharToTill(ref ch, ref node, inputCost);
                    EconomyRules.SetStock(ref node, inGood, inStock - inPerBatch);
                    SellToTill(ref node, ref ch, outGood, outPerBatch * mult, outBuy);
                }
            }
        }

        private void ProcessHourlyPurchases(SimWorld w, ref WorldNodeRecord node)
        {
            int blockStart = node.CharBlockStart;
            int blockEnd = blockStart + MaxCharsPerNode;
            if (blockEnd > w.CharacterCount) blockEnd = w.CharacterCount;
            int breadPrice = EconomyRules.GetPrice(in node, (int)GoodId.Bread);
            int mealPrice = EconomyRules.GetPrice(in node, (int)GoodId.Meal);
            int toolPrice = EconomyRules.GetPrice(in node, (int)GoodId.Tools);

            for (int c = blockStart; c < blockEnd; c++)
            {
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive || ch.Ai == (byte)AiState.PlayerControlled) continue;

                // Buy food when running low.
                if (ch.FoodPts < EconomyRules.FoodPtsPerBread)
                {
                    if (ch.Zone == (short)SimZones.ZoneRestInn && node.StockMeal > 0 && ch.Coins >= mealPrice)
                    {
                        TransferCharToTill(ref ch, ref node, mealPrice);
                        node.StockMeal--;
                        int fp = ch.FoodPts + EconomyRules.FoodPtsPerMeal;
                        ch.FoodPts = (ushort)(fp > EconomyRules.FoodPtsCap ? EconomyRules.FoodPtsCap : fp);
                        ch.Stress = SimMath.Clamp(ch.Stress - 4f, 0f, 100f);
                    }
                    else if (node.StockBread > 0 && ch.Coins >= breadPrice)
                    {
                        int want = (ch.FoodPts < 16 && node.StockBread >= 2 && ch.Coins >= breadPrice * 2) ? 2 : 1;
                        TransferCharToTill(ref ch, ref node, breadPrice * want);
                        node.StockBread = (ushort)(node.StockBread - want);
                        int fp = ch.FoodPts + want * EconomyRules.FoodPtsPerBread;
                        ch.FoodPts = (ushort)(fp > EconomyRules.FoodPtsCap ? EconomyRules.FoodPtsCap : fp);
                    }
                }

                // Farmers & Miners buy Tools when durability hits 0.
                if ((ch.Profession == (byte)ProfessionId.Farmer || ch.Profession == (byte)ProfessionId.Miner) &&
                    ch.ToolDur == 0 && node.StockTools > 0 && ch.Coins >= toolPrice)
                {
                    TransferCharToTill(ref ch, ref node, toolPrice);
                    node.StockTools--;
                    ch.ToolDur = EconomyRules.ToolDurabilityMax;
                }
            }
        }

        private void RunFamilyPooling(SimWorld w, int blockStart, int blockEnd, int floor)
        {
            for (int f = 0; f < SimZones.FamilyCount; f++) _famWealth[f] = 0;
            int donorThreshold = floor * 2;
            for (int c = blockStart; c < blockEnd; c++)
            {
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive || ch.Ai == (byte)AiState.PlayerControlled) continue;
                int fid = ch.FamilyId % SimZones.FamilyCount;
                if (ch.Coins > donorThreshold)
                {
                    _famWealth[fid] += (ch.Coins - donorThreshold) / 2;
                }
            }
            for (int c = blockStart; c < blockEnd; c++)
            {
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive || ch.Ai == (byte)AiState.PlayerControlled) continue;
                int fid = ch.FamilyId % SimZones.FamilyCount;
                if (ch.Coins < floor && _famWealth[fid] > 0)
                {
                    int need = floor - ch.Coins;
                    int give = need < _famWealth[fid] ? need : _famWealth[fid];
                    int transferred = 0;
                    for (int d = blockStart; d < blockEnd && transferred < give; d++)
                    {
                        ref CharacterRecord donor = ref w.Characters[d];
                        if (donor.CharacterId < 0 || (LifeState)donor.Life != LifeState.Alive || donor.Ai == (byte)AiState.PlayerControlled) continue;
                        if (donor.FamilyId % SimZones.FamilyCount != fid || donor.Coins <= donorThreshold) continue;
                        int avail = donor.Coins - donorThreshold;
                        int step = (give - transferred) < avail ? (give - transferred) : avail;
                        donor.Coins -= step;
                        ch.Coins += step;
                        transferred += step;
                    }
                    _famWealth[fid] -= transferred;
                    if (_famWealth[fid] < 0) _famWealth[fid] = 0;
                }
            }
        }

        private void PayDailyWages(SimWorld w, ref WorldNodeRecord node, int blockStart, int blockEnd, int breadSell)
        {
            int gWage = 6 * breadSell;
            int rWage = 18 * breadSell;
            int hWage = 3 * breadSell;

            int totalDue = 0;
            int gCount = _profCounts[(int)ProfessionId.Guard];
            int hCount = _profCounts[(int)ProfessionId.Healer];
            totalDue += gCount * gWage + hCount * hWage;
            bool payLeader = node.LeaderId >= blockStart && node.LeaderId < blockEnd &&
                             (LifeState)w.Characters[node.LeaderId].Life == LifeState.Alive &&
                             w.Characters[node.LeaderId].Ai != (byte)AiState.PlayerControlled;
            if (payLeader) totalDue += rWage;
            if (totalDue <= 0) return;

            int num = node.Treasury < totalDue ? node.Treasury : totalDue;
            bool shortPay = node.Treasury < totalDue;

            for (int i = 0; i < gCount; i++)
            {
                ref CharacterRecord ch = ref w.Characters[GetProfChar(ProfessionId.Guard, i)];
                if (ch.Ai == (byte)AiState.PlayerControlled) continue;
                int pay = shortPay ? (gWage * num / totalDue) : gWage;
                TransferTreasuryToChar(ref node, ref ch, pay);
            }
            for (int i = 0; i < hCount; i++)
            {
                ref CharacterRecord ch = ref w.Characters[GetProfChar(ProfessionId.Healer, i)];
                if (ch.Ai == (byte)AiState.PlayerControlled) continue;
                int pay = shortPay ? (hWage * num / totalDue) : hWage;
                TransferTreasuryToChar(ref node, ref ch, pay);
            }
            if (payLeader)
            {
                ref CharacterRecord ldr = ref w.Characters[node.LeaderId];
                int pay = shortPay ? (rWage * num / totalDue) : rWage;
                TransferTreasuryToChar(ref node, ref ldr, pay);
            }

            if (shortPay)
            {
                if (node.UnpaidDays < 255) node.UnpaidDays++;
                if (node.UnpaidDays >= 3)
                {
                    node.Stability = SimMath.Clamp(node.Stability - 2f, 0f, 100f);
                    for (int i = 0; i < gCount; i++)
                    {
                        ref CharacterRecord g = ref w.Characters[GetProfChar(ProfessionId.Guard, i)];
                        g.Stress = SimMath.Clamp(g.Stress + 10f, 0f, 100f);
                    }
                }
                if (node.UnpaidDays >= 7 && gCount > 0)
                {
                    ref CharacterRecord defector = ref w.Characters[GetProfChar(ProfessionId.Guard, 0)];
                    defector.Profession = (byte)ProfessionId.Outlaw;
                    defector.JobSite = (byte)SimZones.ZoneBlackMarket;
                    node.UnpaidDays = 0;
                }
            }
            else
            {
                node.UnpaidDays = 0;
            }
        }

        private void ProcessExternalTrade(SimWorld w, ref WorldNodeRecord node, int alive)
        {
            for (int g = 0; g < EconomyRules.GoodCount; g++)
            {
                int stock = EconomyRules.GetStock(in node, g);
                int target = EconomyRules.TargetStock(alive, g);
                int sell = EconomyRules.GetPrice(in node, g);
                int buy = EconomyRules.BuyPrice(sell);

                if (stock > target * 3)
                {
                    int qty = (stock - target * 3) / 5;
                    if (qty < 1) qty = 1;
                    int maxByReserve = w.OutsideReserve / buy;
                    if (qty > maxByReserve) qty = maxByReserve;
                    if (qty > 0)
                    {
                        int pay = qty * buy;
                        w.OutsideReserve -= pay;
                        node.Till += pay;
                        EconomyRules.SetStock(ref node, g, stock - qty);
                    }
                }
                else if (stock < target / 4)
                {
                    int importPrice = (sell * 3) / 2;
                    int want = target / 2 - stock;
                    int maxQty = want / 2;
                    if (maxQty < 1) maxQty = 1;
                    int maxByTill = node.Till / importPrice;
                    if (maxQty > maxByTill) maxQty = maxByTill;
                    if (maxQty > 0)
                    {
                        int cost = maxQty * importPrice;
                        node.Till -= cost;
                        w.OutsideReserve += cost;
                        EconomyRules.SetStock(ref node, g, stock + maxQty);
                    }
                }
            }
        }

        private void ProcessRemedyPurchases(SimWorld w, ref WorldNodeRecord node, int blockStart, int blockEnd)
        {
            int price = EconomyRules.GetPrice(in node, (int)GoodId.Remedy);
            for (int c = blockStart; c < blockEnd && node.StockRemedy > 0; c++)
            {
                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive || ch.Ai == (byte)AiState.PlayerControlled) continue;
                if ((ch.Stress > 60f || ch.Despair > 50f) && ch.Coins >= price)
                {
                    TransferCharToTill(ref ch, ref node, price);
                    node.StockRemedy--;
                    ch.Stress = SimMath.Clamp(ch.Stress - 20f, 0f, 100f);
                    ch.Despair = SimMath.Clamp(ch.Despair - 10f, 0f, 100f);
                }
            }
        }

        private static int FindLivingKin(SimWorld w, int blockStart, int blockEnd, byte familyId, int excludeChar)
        {
            for (int c = blockStart; c < blockEnd; c++)
            {
                if (c == excludeChar) continue;
                ref readonly CharacterRecord ch = ref w.Characters[c];
                if (ch.CharacterId >= 0 && (LifeState)ch.Life == LifeState.Alive && ch.FamilyId == familyId && ch.Ai != (byte)AiState.PlayerControlled)
                {
                    return c;
                }
            }
            return -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void SellToTill(ref WorldNodeRecord node, ref CharacterRecord ch, int goodIdx, int qty, int buyPrice)
        {
            if (qty <= 0 || buyPrice <= 0) return;
            int maxAfford = node.Till / buyPrice;
            int sold = qty < maxAfford ? qty : maxAfford;
            if (sold <= 0) return;
            int pay = sold * buyPrice;
            node.Till -= pay;
            ch.Coins += pay;
            EconomyRules.SetStock(ref node, goodIdx, EconomyRules.GetStock(in node, goodIdx) + sold);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void TransferCharToTill(ref CharacterRecord ch, ref WorldNodeRecord node, int amt)
        {
            if (amt <= 0) return;
            if (amt > ch.Coins) amt = ch.Coins;
            ch.Coins -= amt;
            node.Till += amt;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void TransferTillToChar(ref WorldNodeRecord node, ref CharacterRecord ch, int amt)
        {
            if (amt <= 0) return;
            if (amt > node.Till) amt = node.Till;
            node.Till -= amt;
            ch.Coins += amt;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void TransferCharToTreasury(ref CharacterRecord ch, ref WorldNodeRecord node, int amt)
        {
            if (amt <= 0) return;
            if (amt > ch.Coins) amt = ch.Coins;
            ch.Coins -= amt;
            node.Treasury += amt;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void TransferTreasuryToChar(ref WorldNodeRecord node, ref CharacterRecord ch, int amt)
        {
            if (amt <= 0) return;
            if (amt > node.Treasury) amt = node.Treasury;
            node.Treasury -= amt;
            ch.Coins += amt;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void TransferTillToTreasury(ref WorldNodeRecord node, int amt)
        {
            if (amt <= 0) return;
            if (amt > node.Till) amt = node.Till;
            node.Till -= amt;
            node.Treasury += amt;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void TransferTreasuryToTill(ref WorldNodeRecord node, int amt)
        {
            if (amt <= 0) return;
            if (amt > node.Treasury) amt = node.Treasury;
            node.Treasury -= amt;
            node.Till += amt;
        }
    }
}
