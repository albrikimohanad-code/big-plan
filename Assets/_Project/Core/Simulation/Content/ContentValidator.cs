using System.Collections.Generic;

namespace Core.Simulation
{
    public static class ContentValidator
    {
        private const int MinResidents = 40;
        private const int MaxResidents = 65;
        private const int MinTravelMinutes = 30;
        private const int MaxTravelMinutes = 2880;
        private const int PillarCount = 6;
        private const int BreachKindCount = 8;

        public static int Validate(ContentManifest m, List<ValidationIssue> issues)
        {
            if (issues == null)
            {
                return 0;
            }

            int startCount = issues.Count;
            if (m == null)
            {
                Add(issues, "Manifest", "Manifest is null.");
                return issues.Count - startCount;
            }

            int nodeCount = m.Nodes != null ? m.Nodes.Length : 0;
            if (nodeCount == 0)
            {
                Add(issues, "Graph", "No playable nodes defined.");
                return issues.Count - startCount;
            }

            var roleIndex = new Dictionary<int, int>();
            if (m.Roles != null)
            {
                for (int i = 0; i < m.Roles.Length; i++)
                {
                    int id = m.Roles[i].RoleId;
                    if (roleIndex.ContainsKey(id))
                    {
                        Add(issues, "Roles", "Duplicate RoleId " + id + ".");
                    }
                    else
                    {
                        roleIndex[id] = i;
                    }
                }
            }

            ValidateCapacityAndNodes(m, nodeCount, issues);
            ValidatePillarsAndLeaders(m, nodeCount, roleIndex, issues);
            ValidateClues(m, roleIndex, issues);
            ValidateSecuritySlots(m, nodeCount, issues);
            ValidateGraph(m, nodeCount, issues);

            return issues.Count - startCount;
        }

        private static void ValidateCapacityAndNodes(ContentManifest m, int nodeCount, List<ValidationIssue> issues)
        {
            if (nodeCount > SimWorld.MaxNodes)
            {
                Add(issues, "Capacity", "Playable node count " + nodeCount + " exceeds MaxNodes " + SimWorld.MaxNodes + ".");
            }

            for (int n = 0; n < nodeCount; n++)
            {
                NodeSeed ns = m.Nodes[n];
                if (ns.ResidentCount < MinResidents || ns.ResidentCount > MaxResidents)
                {
                    Add(issues, "Capacity", "Node " + n + " ResidentCount " + ns.ResidentCount + " out of range [" + MinResidents + "," + MaxResidents + "].");
                }

                CheckPillarValue(issues, n, 0, ns.P0);
                CheckPillarValue(issues, n, 1, ns.P1);
                CheckPillarValue(issues, n, 2, ns.P2);
                CheckPillarValue(issues, n, 3, ns.P3);
                CheckPillarValue(issues, n, 4, ns.P4);
                CheckPillarValue(issues, n, 5, ns.P5);
            }
        }

        private static void CheckPillarValue(List<ValidationIssue> issues, int node, int pillar, float value)
        {
            if (float.IsNaN(value) || value < 20f || value > 100f)
            {
                Add(issues, "Pillars", "Node " + node + " pillar " + pillar + " initial value " + value + " out of range [20,100].");
            }
        }

        private static void ValidatePillarsAndLeaders(ContentManifest m, int nodeCount, Dictionary<int, int> roleIndex, List<ValidationIssue> issues)
        {
            for (int n = 0; n < nodeCount; n++)
            {
                var pillarCounts = new int[PillarCount];
                int leaderCount = 0;
                int leaderHeirs = 0;

                if (m.Roles != null)
                {
                    for (int i = 0; i < m.Roles.Length; i++)
                    {
                        RoleDef r = m.Roles[i];
                        if (r.Node != n)
                        {
                            continue;
                        }
                        if (r.Pillar < PillarCount)
                        {
                            pillarCounts[r.Pillar]++;
                        }
                        else
                        {
                            Add(issues, "Pillars", "Role " + r.RoleId + " on node " + n + " has invalid pillar " + r.Pillar + ".");
                        }

                        if (r.IsLeader)
                        {
                            leaderCount++;
                            if (r.HeirRole0 >= 0 && roleIndex.ContainsKey(r.HeirRole0))
                            {
                                leaderHeirs++;
                            }
                            if (r.HeirRole1 >= 0 && r.HeirRole1 != r.HeirRole0 && roleIndex.ContainsKey(r.HeirRole1))
                            {
                                leaderHeirs++;
                            }
                        }
                    }
                }

                for (int p = 0; p < PillarCount; p++)
                {
                    if (pillarCounts[p] < 1)
                    {
                        Add(issues, "Pillars", "Node " + n + " missing role for pillar " + p + ".");
                    }
                }

                if (leaderCount != 1)
                {
                    Add(issues, "Pillars", "Node " + n + " must have exactly 1 leader role (found " + leaderCount + ").");
                }
                else if (leaderHeirs < 2)
                {
                    Add(issues, "Pillars", "Node " + n + " leader role must have >= 2 distinct valid heirs (found " + leaderHeirs + ").");
                }
            }
        }

        private static void ValidateClues(ContentManifest m, Dictionary<int, int> roleIndex, List<ValidationIssue> issues)
        {
            if (m.Clues == null)
            {
                return;
            }

            for (int i = 0; i < m.Clues.Length; i++)
            {
                ClueDef c = m.Clues[i];
                if (!c.Critical)
                {
                    continue;
                }

                bool validKinds = c.RouteKind0 <= 2 && c.RouteKind1 <= 2 && c.RouteKind2 <= 2
                    && c.RouteKind0 != c.RouteKind1
                    && c.RouteKind0 != c.RouteKind2
                    && c.RouteKind1 != c.RouteKind2;
                if (!validKinds)
                {
                    Add(issues, "RuleOfThree", "Critical clue " + c.ClueId + " must have 3 distinct route kinds in {0,1,2}.");
                }

                CheckClueRoute(m, roleIndex, issues, c.ClueId, 0, c.RouteKind0, c.HolderRole0);
                CheckClueRoute(m, roleIndex, issues, c.ClueId, 1, c.RouteKind1, c.HolderRole1);
                CheckClueRoute(m, roleIndex, issues, c.ClueId, 2, c.RouteKind2, c.HolderRole2);
            }
        }

        private static void CheckClueRoute(ContentManifest m, Dictionary<int, int> roleIndex, List<ValidationIssue> issues, int clueId, int routeIdx, byte routeKind, int holderRoleId)
        {
            int idx;
            if (!roleIndex.TryGetValue(holderRoleId, out idx))
            {
                Add(issues, "RuleOfThree", "Clue " + clueId + " route " + routeIdx + " references unknown holder role " + holderRoleId + ".");
                return;
            }

            if (routeKind == 0) // LivingHolder must have >= 1 valid heir
            {
                RoleDef r = m.Roles[idx];
                bool hasHeir = (r.HeirRole0 >= 0 && roleIndex.ContainsKey(r.HeirRole0))
                    || (r.HeirRole1 >= 0 && roleIndex.ContainsKey(r.HeirRole1));
                if (!hasHeir)
                {
                    Add(issues, "RuleOfThree", "Clue " + clueId + " LivingHolder role " + holderRoleId + " has no valid heir.");
                }
            }
        }

        private static void ValidateSecuritySlots(ContentManifest m, int nodeCount, List<ValidationIssue> issues)
        {
            var covered = new bool[nodeCount, BreachKindCount];
            if (m.Slots != null)
            {
                for (int i = 0; i < m.Slots.Length; i++)
                {
                    SecuritySlotDef s = m.Slots[i];
                    if (s.SlotIndex >= SimWorld.SecuritySlotsPerNode)
                    {
                        Add(issues, "SecuritySlots", "Security slot index " + s.SlotIndex + " on node " + s.Node + " must be < " + SimWorld.SecuritySlotsPerNode + ".");
                    }
                    if (s.Node >= 0 && s.Node < nodeCount && s.Counters < BreachKindCount)
                    {
                        covered[s.Node, s.Counters] = true;
                    }
                }
            }

            for (int n = 0; n < nodeCount; n++)
            {
                for (int k = 0; k < BreachKindCount; k++)
                {
                    if (!covered[n, k])
                    {
                        Add(issues, "SecuritySlots", "Node " + n + " missing SecuritySlotDef for BreachKind " + k + ".");
                    }
                }
            }
        }

        private static void ValidateGraph(ContentManifest m, int nodeCount, List<ValidationIssue> issues)
        {
            int maxReferenced = nodeCount - 1;
            var seen = new HashSet<long>();
            var adj = new List<int>[SimWorld.MaxNodes];
            for (int i = 0; i < SimWorld.MaxNodes; i++)
            {
                adj[i] = new List<int>();
            }

            if (m.Links != null)
            {
                for (int i = 0; i < m.Links.Length; i++)
                {
                    WorldLink l = m.Links[i];
                    if (l.A < 0 || l.B < 0 || l.A >= SimWorld.MaxNodes || l.B >= SimWorld.MaxNodes)
                    {
                        Add(issues, "Graph", "Link " + i + " has out-of-range node index (" + l.A + "," + l.B + ").");
                        continue;
                    }
                    if (l.A == l.B)
                    {
                        Add(issues, "Graph", "Self-link on node " + l.A + ".");
                        continue;
                    }
                    int lo = l.A < l.B ? l.A : l.B;
                    int hi = l.A < l.B ? l.B : l.A;
                    long key = ((long)lo << 32) | (uint)hi;
                    if (!seen.Add(key))
                    {
                        Add(issues, "Graph", "Duplicate link (" + lo + "," + hi + ").");
                    }
                    if (l.TravelMinutes < MinTravelMinutes || l.TravelMinutes > MaxTravelMinutes)
                    {
                        Add(issues, "Graph", "Link (" + l.A + "," + l.B + ") TravelMinutes " + l.TravelMinutes + " out of range [" + MinTravelMinutes + "," + MaxTravelMinutes + "].");
                    }

                    if (l.A > maxReferenced) maxReferenced = l.A;
                    if (l.B > maxReferenced) maxReferenced = l.B;
                    adj[l.A].Add(l.B);
                    adj[l.B].Add(l.A);
                }
            }

            // BFS reachability over playable nodes
            var visited = new bool[SimWorld.MaxNodes];
            var queue = new Queue<int>();
            visited[0] = true;
            queue.Enqueue(0);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                List<int> neighbors = adj[cur];
                for (int i = 0; i < neighbors.Count; i++)
                {
                    int nb = neighbors[i];
                    if (nb < nodeCount && !visited[nb])
                    {
                        visited[nb] = true;
                        queue.Enqueue(nb);
                    }
                }
            }

            for (int n = 0; n < nodeCount; n++)
            {
                if (!visited[n])
                {
                    Add(issues, "Graph", "Playable node " + n + " is disconnected from node 0.");
                }
            }

            // External nodes must link >= 1 playable node
            for (int ext = nodeCount; ext <= maxReferenced; ext++)
            {
                bool linkedPlayable = false;
                for (int i = 0; i < adj[ext].Count; i++)
                {
                    if (adj[ext][i] < nodeCount)
                    {
                        linkedPlayable = true;
                        break;
                    }
                }
                if (!linkedPlayable)
                {
                    Add(issues, "Graph", "AbstractExternal node " + ext + " does not link to any Playable node.");
                }
            }

            // Simulated dynamic append of 7th node
            if (nodeCount >= 6 && nodeCount < SimWorld.MaxNodes)
            {
                var extList = new NodeSeed[0];
                var linksCopy = m.Links != null ? m.Links : new WorldLink[0];
                SimWorld sim = SimWorld.Create(SimConfig.Default(), 42UL, m.Nodes, extList, linksCopy, linksCopy.Length);
                var seed7 = new NodeSeed
                {
                    PersistentNodeId = 9999,
                    EraId = 1,
                    MapX = 100f,
                    MapY = 100f,
                    ResidentCount = 50,
                    P0 = 50f,
                    P1 = 50f,
                    P2 = 50f,
                    P3 = 50f,
                    P4 = 50f,
                    P5 = 50f
                };
                var appendLinks = new WorldLink[1];
                appendLinks[0] = new WorldLink { A = (short)nodeCount, B = 0, TravelMinutes = 120, Danger = 1, Flags = 0 };
                int newIdx = sim.AppendPlayableNode(in seed7, appendLinks, 1);
                if (newIdx < 0)
                {
                    Add(issues, "Graph", "Simulated append of node failed.");
                }
                else
                {
                    int newBlock = sim.Nodes[newIdx].CharBlockStart;
                    int crossEdges = 0;
                    for (int e = 0; e < sim.EdgeCount; e++)
                    {
                        RelationshipEdge edge = sim.Edges[e];
                        bool srcNew = edge.SourceId >= newBlock;
                        bool dstNew = edge.TargetId >= newBlock;
                        if (srcNew != dstNew)
                        {
                            crossEdges++;
                        }
                    }
                    if (crossEdges < 6 || crossEdges > 10)
                    {
                        Add(issues, "Graph", "Simulated append produced " + crossEdges + " cross-node edges (expected 6..10).");
                    }
                }
            }
        }

        private static void Add(List<ValidationIssue> issues, string rule, string detail)
        {
            issues.Add(new ValidationIssue { Rule = rule, Detail = detail });
        }
    }
}
