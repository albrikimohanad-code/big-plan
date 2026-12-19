using System;

namespace Core.Simulation.Tests
{
    public static class EconomyTests
    {
        public static void Register(TestRegistry r)
        {
            r.Add("Economy.MoneyConservation_30Days", MoneyConservation30Days);
            r.Add("Economy.GrainToBreadProductionAndTrade", GrainToBreadChain);
            r.Add("Economy.PlayerExemptionFromAutoTaxAndWage", PlayerExemption);
            r.Add("Economy.SimZonesSpacingNoOverlap", SimZonesSpacing);
            r.Add("Economy.CaravanEscrowAndDelivery", CaravanEscrowTest);
            r.Add("Economy.SaltSpoilageCap", SaltSpoilageTest);
        }

        private static void MoneyConservation30Days()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(424242UL, 65);
            long expected = w.MoneySupply;
            Check.Eq(EconomyRules.SumTotalMoney(w), expected, "Initial MoneySupply must match sum");

            var s = new SimScheduler(w);
            for (int day = 0; day < 30; day++)
            {
                w.Clock.RequestJump(1440, JumpReason.Rest);
                while (!s.CatchUp(int.MaxValue)) { }
                long actual = EconomyRules.SumTotalMoney(w);
                Check.Eq(actual, expected, "MoneySupply drifted on day " + (day + 1) + ": expected=" + expected + " actual=" + actual);
            }

            for (int n = 0; n < w.NodeCount; n++)
            {
                if (w.Nodes[n].Type != (byte)NodeType.Playable) continue;
                Check.True(w.Nodes[n].Treasury >= 0, "Treasury negative at node " + n);
                Check.True(w.Nodes[n].Till >= 0, "Till negative at node " + n);
            }
            for (int c = 0; c < w.CharacterCount; c++)
            {
                if (w.Characters[c].CharacterId >= 0)
                {
                    Check.True(w.Characters[c].Coins >= 0, "Coins negative at char " + c);
                }
            }
        }

        private static void GrainToBreadChain()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(777UL, 65);
            ref WorldNodeRecord n = ref w.Nodes[0];
            n.StockGrain = 30;
            n.StockBread = 0;
            n.Till = 5000;

            int farmerIdx = -1, bakerIdx = -1;
            for (int c = n.CharBlockStart; c < n.CharBlockStart + SimWorld.MaxResidentsPerNode; c++)
            {
                if (w.Characters[c].CharacterId < 0) continue;
                if (farmerIdx < 0 && w.Characters[c].Profession == (byte)ProfessionId.Farmer) farmerIdx = c;
                if (bakerIdx < 0 && w.Characters[c].Profession == (byte)ProfessionId.Baker) bakerIdx = c;
            }
            Check.True(farmerIdx >= 0 && bakerIdx >= 0, "Must have Farmer and Baker in node 0");

            int fCoinsBefore = w.Characters[farmerIdx].Coins;
            int bCoinsBefore = w.Characters[bakerIdx].Coins;
            w.Characters[farmerIdx].WorkMin = 60;
            w.Characters[bakerIdx].WorkMin = 30;
            w.Characters[bakerIdx].Coins = 100;
            long expectedAfterSetup = EconomyRules.SumTotalMoney(w);

            var econ = new EconomySystem();
            econ.Hour(w);

            Check.True(w.Characters[farmerIdx].Coins > fCoinsBefore, "Farmer must earn coins selling Grain");
            Check.True(n.StockBread > 0, "Baker must transform Grain into Bread");
            Check.True(w.Characters[bakerIdx].Coins != bCoinsBefore, "Baker wallet must change during Grain->Bread trade");
            Check.Eq(EconomyRules.SumTotalMoney(w), expectedAfterSetup, "MoneySupply preserved after Hour");
        }

        private static void PlayerExemption()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(999UL, 65);
            int c0 = w.Nodes[0].LeaderId;
            w.Characters[c0].Ai = (byte)AiState.PlayerControlled;
            w.Characters[c0].Coins = 500;
            long expectedAfterSetup = EconomyRules.SumTotalMoney(w);
            var econ = new EconomySystem();
            econ.Day(w);
            Check.Eq(w.Characters[c0].Coins, 500, "PlayerControlled leader must be exempt from auto tax/wage/pooling");
            Check.Eq(EconomyRules.SumTotalMoney(w), expectedAfterSetup, "MoneySupply preserved with player exempt");
        }

        private static void SimZonesSpacing()
        {
            for (int a = 0; a < SimZones.ZoneCount; a++)
            {
                SimZones.GetZoneCenterCell(a, out ushort ax, out ushort az);
                for (int b = a + 1; b < SimZones.ZoneCount; b++)
                {
                    SimZones.GetZoneCenterCell(b, out ushort bx, out ushort bz);
                    int dx = ax - bx;
                    int dz = az - bz;
                    int distSq = dx * dx + dz * dz;
                    int minDistSq = (a >= 12 || b >= 12) ? 49 : 36;
                    Check.True(distSq >= minDistSq, "SimZones " + a + " and " + b + " too close: distSq=" + distSq);
                }
            }
        }

        private static void CaravanEscrowTest()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(5150UL, 65);
            Check.True(w.CaravanCount > 0, "World must initialize caravans");
            long expected = w.MoneySupply;
            var s = new SimScheduler(w);
            int sawInTransit = 0;
            for (int h = 0; h < 24; h++)
            {
                w.Clock.RequestJump(60, JumpReason.Rest);
                while (!s.CatchUp(int.MaxValue)) { }
                Check.Eq(EconomyRules.SumTotalMoney(w), expected, "Escrow money drifted at hour " + (h + 1));
                for (int i = 0; i < w.CaravanCount; i++)
                {
                    if (w.Caravans[i].State == (byte)CaravanState.InTransit) sawInTransit++;
                }
            }
            Check.True(sawInTransit > 0, "At least one caravan must dispatch within 24 hours");
        }

        private static void SaltSpoilageTest()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(6161UL, 65);
            int target = EconomyRules.TargetStock(65, (int)GoodId.Grain);
            w.Nodes[0].StockGrain = (ushort)(target * 5);
            w.Nodes[0].StockSalt = 0;
            w.OutsideReserve = 0; // Isolate local spoilage from external import
            w.Nodes[0].Till = 0;
            w.Nodes[0].Treasury = 0;
            var econ = new EconomySystem();
            econ.Day(w);
            Check.True(w.Nodes[0].StockGrain <= target * 2, "Without Salt, Grain must spoil down to 2*T cap");
        }
    }
}
