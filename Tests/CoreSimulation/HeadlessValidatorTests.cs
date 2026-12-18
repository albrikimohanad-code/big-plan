using System;
using System.Collections.Generic;

namespace Core.Simulation.Tests
{
    public static class HeadlessValidatorTests
    {
        public static void Register(TestRegistry r)
        {
            r.Add("Headless.Sim30Days_6x65_Chaos_PerfAndInvariants", Sim30DaysChaos);
            r.Add("Headless.NeutralStrangers_30Days_ZeroCompromised", NeutralStrangersZeroCompromised);
            r.Add("Validator.ValidManifest_ZeroIssues", ValidatorValidManifest);
            r.Add("Validator.FlagsTwoRouteClue", ValidatorFlagsTwoRouteClue);
            r.Add("Validator.FlagsDisconnectedNode", ValidatorFlagsDisconnectedNode);
            r.Add("Validator.Flags66Residents", ValidatorFlags66Residents);
            r.Add("ReserveSlots.UniqueAllocations", ReserveSlotsUnique);
        }

        private static void Sim30DaysChaos()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(20261218UL, 65);
            var sim = new HeadlessWorldSimulator();
            HeadlessReport rep = sim.Run(w, 30, true);

            // Capture snapshot size metrics
            var snap = new SnapshotBuffer(w);
            snap.CaptureFrom(w);
            byte[] gz = SnapshotStore.ToBytes(snap);

            Console.WriteLine(
                "  [30-day headless] ticks=" + rep.Ticks +
                " elapsed=" + rep.ElapsedMs.ToString("F1") + "ms" +
                " deaths=" + rep.Deaths +
                " compromised=" + rep.Compromised +
                " friends=" + rep.Friends +
                " vacuums=" + rep.VacuumsResolved +
                " rawBytes=" + snap.RawBytes +
                " gzipBytes=" + gz.Length +
                " hash=0x" + rep.StateHash.ToString("X16"));

            Check.Eq(rep.Ticks, 30L * 1440L, "Must run full 30 days (43200 ticks)");
            Check.Eq(rep.NaNs, 0L, "Must produce 0 NaNs");
            Check.Eq(rep.InvariantViolations, 0L, "Must produce 0 invariant violations");
            Check.True(rep.ElapsedMs <= 2000.0, "30-day 6x65 headless sim must finish <= 2000 ms, took " + rep.ElapsedMs.ToString("F1") + " ms");
            Check.True(gz.Length <= 300 * 1024, "Snapshot gzip must be <= 300 KB, got " + gz.Length + " bytes");
        }

        private static void NeutralStrangersZeroCompromised()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(20261218UL, 65);
            var sim = new HeadlessWorldSimulator();
            HeadlessReport rep = sim.Run(w, 30, false);
            Check.Eq(rep.NaNs, 0L, "Neutral 30-day run must have 0 NaNs");
            Check.Eq(rep.InvariantViolations, 0L, "Neutral 30-day run must have 0 invariant violations");
            Check.Eq(rep.Compromised, 0L, "Neutral strangers with no player interaction must never drift into Compromised");
        }

        private static ContentManifest BuildValidManifest()
        {
            var nodes = new NodeSeed[6];
            var roles = new List<RoleDef>();
            var slots = new List<SecuritySlotDef>();
            int roleId = 1;

            for (int n = 0; n < 6; n++)
            {
                nodes[n] = new NodeSeed
                {
                    PersistentNodeId = 100 + n,
                    EraId = 1,
                    MapX = n * 100f,
                    MapY = 0f,
                    ResidentCount = 50,
                    P0 = 50f, P1 = 50f, P2 = 50f, P3 = 50f, P4 = 50f, P5 = 50f
                };

                int baseRole = roleId;
                for (int p = 0; p < 6; p++)
                {
                    roles.Add(new RoleDef
                    {
                        RoleId = roleId,
                        Node = (short)n,
                        Pillar = (byte)p,
                        IsLeader = (p == 0),
                        HeirRole0 = (p == 0) ? baseRole + 1 : baseRole,
                        HeirRole1 = (p == 0) ? baseRole + 2 : -1
                    });
                    roleId++;
                }

                for (int b = 0; b < 8; b++)
                {
                    slots.Add(new SecuritySlotDef { Node = (short)n, SlotIndex = (byte)b, Counters = (byte)b });
                }
            }

            var links = new WorldLink[]
            {
                new WorldLink { A = 0, B = 1, TravelMinutes = 120, Danger = 1 },
                new WorldLink { A = 1, B = 2, TravelMinutes = 120, Danger = 1 },
                new WorldLink { A = 2, B = 3, TravelMinutes = 120, Danger = 1 },
                new WorldLink { A = 3, B = 4, TravelMinutes = 120, Danger = 1 },
                new WorldLink { A = 4, B = 5, TravelMinutes = 120, Danger = 1 },
                new WorldLink { A = 5, B = 0, TravelMinutes = 120, Danger = 1 }
            };

            var clues = new ClueDef[]
            {
                new ClueDef
                {
                    ClueId = 1,
                    Critical = true,
                    RouteKind0 = 0, RouteKind1 = 1, RouteKind2 = 2,
                    HolderRole0 = 1, HolderRole1 = 2, HolderRole2 = 3
                }
            };

            return new ContentManifest
            {
                Nodes = nodes,
                Links = links,
                Clues = clues,
                Roles = roles.ToArray(),
                Slots = slots.ToArray()
            };
        }

        private static void ValidatorValidManifest()
        {
            ContentManifest m = BuildValidManifest();
            var issues = new List<ValidationIssue>();
            int count = ContentValidator.Validate(m, issues);
            if (count > 0)
            {
                for (int i = 0; i < issues.Count; i++)
                {
                    Console.WriteLine("  ISSUE [" + issues[i].Rule + "]: " + issues[i].Detail);
                }
            }
            Check.Eq(count, 0L, "Valid manifest must produce 0 issues");
        }

        private static void ValidatorFlagsTwoRouteClue()
        {
            ContentManifest m = BuildValidManifest();
            m.Clues[0].RouteKind2 = m.Clues[0].RouteKind0; // duplicate kind -> only 2 distinct routes
            var issues = new List<ValidationIssue>();
            ContentValidator.Validate(m, issues);
            bool found = false;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Rule == "RuleOfThree") found = true;
            }
            Check.True(found, "2-route critical clue must be flagged with RuleOfThree");
        }

        private static void ValidatorFlagsDisconnectedNode()
        {
            ContentManifest m = BuildValidManifest();
            // Remove links touching node 3
            var newLinks = new List<WorldLink>();
            for (int i = 0; i < m.Links.Length; i++)
            {
                if (m.Links[i].A != 3 && m.Links[i].B != 3)
                {
                    newLinks.Add(m.Links[i]);
                }
            }
            m.Links = newLinks.ToArray();
            var issues = new List<ValidationIssue>();
            ContentValidator.Validate(m, issues);
            bool found = false;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Rule == "Graph" && issues[i].Detail.IndexOf("disconnected", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    found = true;
                }
            }
            Check.True(found, "Disconnected node must be flagged");
        }

        private static void ValidatorFlags66Residents()
        {
            ContentManifest m = BuildValidManifest();
            m.Nodes[2].ResidentCount = 66;
            var issues = new List<ValidationIssue>();
            ContentValidator.Validate(m, issues);
            bool found = false;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Rule == "Capacity" && issues[i].Detail.IndexOf("66", StringComparison.Ordinal) >= 0)
                {
                    found = true;
                }
            }
            Check.True(found, "66 residents must be flagged");
        }

        private static void ReserveSlotsUnique()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(4242UL, 65);
            var seen = new HashSet<int>();
            int allocated = 0;
            while (true)
            {
                int slot = w.AllocateReserveSlot(0);
                if (slot < 0)
                {
                    break;
                }
                Check.True(seen.Add(slot), "Reserve slot " + slot + " must be unique");
                allocated++;
            }
            Check.Eq(allocated, 15L, "Node with 65 residents out of 80 must have exactly 15 reserve slots");
        }
    }
}
