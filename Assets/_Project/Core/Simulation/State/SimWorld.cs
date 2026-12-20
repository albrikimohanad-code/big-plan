using System;

namespace Core.Simulation
{
    public sealed class SimWorld
    {
        public const int SlotsPerPlayableNode = 80;
        public const int MaxResidentsPerNode = 65;
        public const int RumorSlots = 6;
        public const int MemorySlots = 4;
        public const int EdgesPerCharacter = 8;
        public const int SecuritySlotsPerNode = 16;
        public const int InfoPacketCapacity = 1024;
        public const int ChronicleCapacity = 256;
        public const int MaxNodes = 16;

        public WorldNodeRecord[] Nodes;
        public WorldLink[] Links;
        public CharacterRecord[] Characters;
        public PlayerRelationRecord[] PlayerRelations;
        public BlockedGoal[] Goals;
        public TransientRumor[] Rumors;
        public PermanentMemory[] Memories;
        public RelationshipEdge[] Edges;
        public int[] EdgeStart;
        public SecuritySlotState[] SecuritySlots;
        public InfoPacket[] Packets;
        public CaravanRecord[] Caravans;
        public WorldChronicle Chronicle;

        public int NodeCount;
        public int LinkCount;
        public int CharacterCount;
        public int EdgeCount;
        public int PacketHead;
        public int CaravanCount;
        public int OutsideReserve;
        public int MoneySupply;

        public SimConfig Config;
        public RngState Rng;
        public SimClock Clock;

        private RelationshipEdge[] _edgeScratch;
        private int[] _edgeCountScratch;

        private SimWorld()
        {
        }

        public static SimWorld Create(
            in SimConfig cfg,
            ulong seed,
            NodeSeed[] playable,
            NodeSeed[] external,
            WorldLink[] links,
            int linkCount)
        {
            int pCount = playable != null ? playable.Length : 0;
            int eCount = external != null ? external.Length : 0;
            int totalNodes = pCount + eCount;
            if (totalNodes > MaxNodes)
            {
                throw new ArgumentException("Total nodes exceed MaxNodes.");
            }

            if (linkCount < 0)
            {
                linkCount = 0;
            }

            if (links != null && linkCount > links.Length)
            {
                linkCount = links.Length;
            }

            SimWorld w = new SimWorld();
            w.Config = cfg;
            w.Rng = RngState.FromSeed(seed);
            w.Clock = new SimClock { Scale = 1f };

            w.Nodes = new WorldNodeRecord[MaxNodes];
            int linkCap = linkCount + 32;
            if (linkCap < 64)
            {
                linkCap = 64;
            }
            w.Links = new WorldLink[linkCap];
            if (links != null && linkCount > 0)
            {
                Array.Copy(links, 0, w.Links, 0, linkCount);
            }
            w.LinkCount = linkCount;

            int charCap = pCount * SlotsPerPlayableNode;
            w.Characters = new CharacterRecord[charCap];
            w.PlayerRelations = new PlayerRelationRecord[charCap];
            w.Goals = new BlockedGoal[charCap];
            w.Rumors = new TransientRumor[charCap * RumorSlots];
            w.Memories = new PermanentMemory[charCap * MemorySlots];
            w.Edges = new RelationshipEdge[charCap * EdgesPerCharacter];
            w.EdgeStart = new int[charCap + 1];
            w.SecuritySlots = new SecuritySlotState[MaxNodes * SecuritySlotsPerNode];
            w.Packets = new InfoPacket[InfoPacketCapacity];
            w.Chronicle = new WorldChronicle(ChronicleCapacity);
            w._edgeScratch = new RelationshipEdge[w.Edges.Length];
            w._edgeCountScratch = new int[charCap];

            w.NodeCount = totalNodes;
            w.CharacterCount = charCap;
            w.EdgeCount = 0;
            w.PacketHead = 0;

            for (int i = 0; i < pCount; i++)
            {
                int blockStart = i * SlotsPerPlayableNode;
                int slotStart = i * SecuritySlotsPerNode;
                w.InitPlayableNode(i, i, playable[i], blockStart, slotStart, WorldNodeRecord.FlagRevealed);
            }

            for (int i = 0; i < eCount; i++)
            {
                int nodeIdx = pCount + i;
                NodeSeed ns = external[i];
                WorldNodeRecord nr = new WorldNodeRecord();
                nr.PersistentNodeId = ns.PersistentNodeId;
                nr.Type = (byte)NodeType.AbstractExternal;
                nr.EraId = ns.EraId;
                nr.Flags = WorldNodeRecord.FlagFogged;
                nr.PlayableSlot = 0;
                nr.Stability = 50f;
                nr.LeaderId = -1;
                nr.VacuumMinutes = -1;
                nr.P0 = Clamp0100(ns.P0);
                nr.P1 = Clamp0100(ns.P1);
                nr.P2 = Clamp0100(ns.P2);
                nr.P3 = Clamp0100(ns.P3);
                nr.P4 = Clamp0100(ns.P4);
                nr.P5 = Clamp0100(ns.P5);
                nr.RepTrust = 0f;
                nr.RepFear = 0f;
                nr.ExtMilitary = 50f;
                nr.ExtInfluence = 50f;
                nr.ExtEconomy = 50f;
                nr.ExtHostility = 25f;
                nr.MapX = ns.MapX;
                nr.MapY = ns.MapY;
                nr.CharBlockStart = -1;
                nr.BorderGateNode = -1;
                nr.SecuritySlotStart = (short)(nodeIdx * SecuritySlotsPerNode);

                for (int l = 0; l < linkCount; l++)
                {
                    if (w.Links[l].A == nodeIdx && w.Links[l].B < pCount)
                    {
                        nr.BorderGateNode = w.Links[l].B;
                        break;
                    }
                    if (w.Links[l].B == nodeIdx && w.Links[l].A < pCount)
                    {
                        nr.BorderGateNode = w.Links[l].A;
                        break;
                    }
                }

                w.Nodes[nodeIdx] = nr;
                w.InitSecuritySlots(nodeIdx, nr.SecuritySlotStart);
            }

            // Seed initial intra-node edges deterministically.
            for (int i = 0; i < pCount; i++)
            {
                w.SeedIntraNodeEdges(i);
            }

            w.RebuildEdgeIndex();
            w.OutsideReserve = EconomyRules.InitialOutsideReserve;
            for (int i = 0; i < pCount; i++)
            {
                w.AssignFamiliesAndHomeCells(i);
                EconomyInit.InitializeNode(w, i);
            }
            CaravanSystem.Init(w);
            EconomyInit.LockMoneySupply(w);
            CommandChain.EvaluateAll(w, w.Clock.Tick);
            return w;
        }

        public int AppendPlayableNode(in NodeSeed seed, WorldLink[] links, int linkCount)
        {
            if (NodeCount >= MaxNodes)
            {
                if (Nodes.Length <= NodeCount)
                {
                    Array.Resize(ref Nodes, NodeCount + 4);
                    Array.Resize(ref SecuritySlots, Nodes.Length * SecuritySlotsPerNode);
                }
            }

            int nodeIdx = NodeCount;
            byte playableSlot = 0;
            for (int i = 0; i < NodeCount; i++)
            {
                if (Nodes[i].Type == (byte)NodeType.Playable)
                {
                    playableSlot++;
                }
            }

            int oldCharCount = CharacterCount;
            int newCharCount = oldCharCount + SlotsPerPlayableNode;

            Array.Resize(ref Characters, newCharCount);
            Array.Resize(ref PlayerRelations, newCharCount);
            Array.Resize(ref Goals, newCharCount);
            Array.Resize(ref Rumors, newCharCount * RumorSlots);
            Array.Resize(ref Memories, newCharCount * MemorySlots);
            Array.Resize(ref Edges, newCharCount * EdgesPerCharacter);
            Array.Resize(ref EdgeStart, newCharCount + 1);
            _edgeScratch = new RelationshipEdge[Edges.Length];
            _edgeCountScratch = new int[newCharCount];

            int slotStart = nodeIdx * SecuritySlotsPerNode;
            if (slotStart + SecuritySlotsPerNode > SecuritySlots.Length)
            {
                Array.Resize(ref SecuritySlots, slotStart + SecuritySlotsPerNode);
            }

            CharacterCount = newCharCount;
            NodeCount = nodeIdx + 1;

            InitPlayableNode(
                nodeIdx,
                playableSlot,
                seed,
                oldCharCount,
                slotStart,
                (byte)(WorldNodeRecord.FlagRevealed | WorldNodeRecord.FlagAppended));

            // Append provided world links.
            if (links != null && linkCount > 0)
            {
                int addCount = linkCount <= links.Length ? linkCount : links.Length;
                if (LinkCount + addCount > Links.Length)
                {
                    Array.Resize(ref Links, LinkCount + addCount + 16);
                }
                Array.Copy(links, 0, Links, LinkCount, addCount);
                LinkCount += addCount;
            }

            // Seed intra-node edges for the new node.
            SeedIntraNodeEdges(nodeIdx);

            // Seed 6..10 cross-node edges via ChAppend.
            SeedCrossNodeEdges(nodeIdx, oldCharCount);

            RebuildEdgeIndex();
            AssignFamiliesAndHomeCells(nodeIdx);
            EconomyInit.InitializeNode(this, nodeIdx);
            CaravanSystem.Init(this);
            EconomyInit.LockMoneySupply(this);
            CommandChain.EvaluateNode(this, nodeIdx, Clock.Tick);
            return nodeIdx;
        }

        public int AllocateReserveSlot(int node)
        {
            if (node < 0 || node >= NodeCount)
            {
                return -1;
            }

            int blockStart = Nodes[node].CharBlockStart;
            if (blockStart < 0)
            {
                return -1;
            }

            int start = blockStart + MaxResidentsPerNode;
            int end = blockStart + SlotsPerPlayableNode;
            for (int c = start; c < end; c++)
            {
                if (Characters[c].CharacterId == -1)
                {
                    InitCharacter(c, node, true);
                    int draw = OutsideReserve >= EconomyRules.StartCoinsReserve ? EconomyRules.StartCoinsReserve : OutsideReserve;
                    Characters[c].Profession = (byte)ProfessionId.Laborer;
                    Characters[c].JobSite = EconomyRules.DefaultJobSite(ProfessionId.Laborer, Characters[c].CharacterId);
                    Characters[c].FoodPts = EconomyRules.FoodPtsPerBread;
                    Characters[c].Coins = draw;
                    OutsideReserve -= draw;
                    return c;
                }
            }

            return -1;
        }

        public void RebuildEdgeIndex()
        {
            int charCount = CharacterCount;
            if (EdgeStart == null || EdgeStart.Length < charCount + 1)
            {
                EdgeStart = new int[charCount + 1];
            }
            if (_edgeCountScratch == null || _edgeCountScratch.Length < charCount)
            {
                _edgeCountScratch = new int[charCount];
            }
            if (_edgeScratch == null || _edgeScratch.Length < Edges.Length)
            {
                _edgeScratch = new RelationshipEdge[Edges.Length];
            }

            for (int c = 0; c < charCount; c++)
            {
                _edgeCountScratch[c] = 0;
            }

            int validEdges = 0;
            for (int i = 0; i < EdgeCount; i++)
            {
                RelationshipEdge e = Edges[i];
                if (e.SourceId < 0 || e.SourceId >= charCount || e.TargetId < 0 || e.TargetId >= charCount || e.SourceId == e.TargetId)
                {
                    continue;
                }
                _edgeCountScratch[e.SourceId]++;
                validEdges++;
            }

            int sum = 0;
            for (int c = 0; c < charCount; c++)
            {
                EdgeStart[c] = sum;
                sum += _edgeCountScratch[c];
                _edgeCountScratch[c] = EdgeStart[c];
            }
            EdgeStart[charCount] = sum;

            for (int i = 0; i < EdgeCount; i++)
            {
                RelationshipEdge e = Edges[i];
                if (e.SourceId < 0 || e.SourceId >= charCount || e.TargetId < 0 || e.TargetId >= charCount || e.SourceId == e.TargetId)
                {
                    continue;
                }
                if (e.Weight < -100)
                {
                    e.Weight = -100;
                }
                else if (e.Weight > 100)
                {
                    e.Weight = 100;
                }
                int dst = _edgeCountScratch[e.SourceId]++;
                _edgeScratch[dst] = e;
            }

            if (validEdges > 0)
            {
                Array.Copy(_edgeScratch, 0, Edges, 0, validEdges);
            }
            EdgeCount = validEdges;
        }

        public int EdgeBegin(int c)
        {
            if (c < 0 || c >= CharacterCount)
            {
                return 0;
            }
            return EdgeStart[c];
        }

        public int EdgeEnd(int c)
        {
            if (c < 0 || c >= CharacterCount)
            {
                return 0;
            }
            return EdgeStart[c + 1];
        }

        public static int RumorBase(int c)
        {
            return c * RumorSlots;
        }

        public static int MemoryBase(int c)
        {
            return c * MemorySlots;
        }

        internal void EnsureCapacity(int nodeCount, int linkCount, int charCount, int edgeCount)
        {
            if (Nodes == null || Nodes.Length < nodeCount)
            {
                Nodes = new WorldNodeRecord[nodeCount < MaxNodes ? MaxNodes : nodeCount];
            }
            if (Links == null || Links.Length < linkCount)
            {
                Links = new WorldLink[linkCount < 64 ? 64 : linkCount];
            }
            if (Characters == null || Characters.Length < charCount)
            {
                Characters = new CharacterRecord[charCount];
                PlayerRelations = new PlayerRelationRecord[charCount];
                Goals = new BlockedGoal[charCount];
                Rumors = new TransientRumor[charCount * RumorSlots];
                Memories = new PermanentMemory[charCount * MemorySlots];
                EdgeStart = new int[charCount + 1];
                _edgeCountScratch = new int[charCount];
            }
            int minEdges = charCount * EdgesPerCharacter;
            if (minEdges < edgeCount)
            {
                minEdges = edgeCount;
            }
            if (Edges == null || Edges.Length < minEdges)
            {
                Edges = new RelationshipEdge[minEdges];
                _edgeScratch = new RelationshipEdge[minEdges];
            }
            int secCap = (nodeCount < MaxNodes ? MaxNodes : nodeCount) * SecuritySlotsPerNode;
            if (SecuritySlots == null || SecuritySlots.Length < secCap)
            {
                SecuritySlots = new SecuritySlotState[secCap];
            }
            if (Packets == null || Packets.Length < InfoPacketCapacity)
            {
                Packets = new InfoPacket[InfoPacketCapacity];
            }
            if (Chronicle == null)
            {
                Chronicle = new WorldChronicle(ChronicleCapacity);
            }
            else if (Chronicle.Entries == null || Chronicle.Entries.Length < ChronicleCapacity)
            {
                Chronicle.Entries = new ChronicleEntry[ChronicleCapacity];
            }
        }

        private void InitPlayableNode(
            int nodeIdx,
            int playableSlot,
            in NodeSeed seed,
            int blockStart,
            int slotStart,
            byte flags)
        {
            int residents = seed.ResidentCount;
            if (residents < 0) residents = 0;
            if (residents > MaxResidentsPerNode) residents = MaxResidentsPerNode;

            WorldNodeRecord nr = new WorldNodeRecord();
            nr.PersistentNodeId = seed.PersistentNodeId;
            nr.Type = (byte)NodeType.Playable;
            nr.EraId = seed.EraId;
            nr.Flags = flags;
            nr.PlayableSlot = (byte)playableSlot;
            nr.P0 = Clamp0100(seed.P0);
            nr.P1 = Clamp0100(seed.P1);
            nr.P2 = Clamp0100(seed.P2);
            nr.P3 = Clamp0100(seed.P3);
            nr.P4 = Clamp0100(seed.P4);
            nr.P5 = Clamp0100(seed.P5);
            nr.Stability = (nr.P0 + nr.P1 + nr.P2 + nr.P3 + nr.P4 + nr.P5) / 6f;
            nr.LeaderId = residents > 0 ? blockStart : -1;
            nr.VacuumMinutes = -1;
            nr.RepTrust = 0f;
            nr.RepFear = 0f;
            nr.MapX = seed.MapX;
            nr.MapY = seed.MapY;
            nr.CharBlockStart = blockStart;
            nr.BorderGateNode = -1;
            nr.SecuritySlotStart = (short)slotStart;
            Nodes[nodeIdx] = nr;

            InitSecuritySlots(nodeIdx, slotStart);

            for (int local = 0; local < SlotsPerPlayableNode; local++)
            {
                int c = blockStart + local;
                if (local < residents)
                {
                    InitCharacter(c, nodeIdx, false);
                }
                else
                {
                    CharacterRecord empty = new CharacterRecord();
                    empty.CharacterId = -1;
                    empty.HomeNode = (short)nodeIdx;
                    empty.CurrentNode = (short)nodeIdx;
                    empty.Life = (byte)LifeState.Dead;
                    empty.LastSimTick = Clock.Tick;
                    Characters[c] = empty;

                    PlayerRelationRecord pr = new PlayerRelationRecord();
                    pr.Clue0 = -1;
                    pr.Clue1 = -1;
                    pr.Clue2 = -1;
                    pr.Clue3 = -1;
                    PlayerRelations[c] = pr;

                    BlockedGoal g = new BlockedGoal();
                    g.GoalDefId = -1;
                    g.TargetId = -1;
                    Goals[c] = g;
                }
            }
        }

        private void InitSecuritySlots(int nodeIdx, int slotStart)
        {
            for (int s = 0; s < SecuritySlotsPerNode; s++)
            {
                SecuritySlotState slot = new SecuritySlotState();
                slot.Node = (short)nodeIdx;
                slot.SlotIndex = (byte)s;
                slot.Counters = (byte)(s % 8);
                slot.State = (byte)SlotState.Dormant;
                slot.ReinforcementChar = -1;
                slot.ActivatedTick = 0L;
                SecuritySlots[slotStart + s] = slot;
            }
        }

        private void InitCharacter(int c, int nodeIdx, bool isReserve)
        {
            ulong seed = Rng.WorldSeed;
            long tick = Clock.Tick;
            int ch = isReserve ? DetRng.ChMigrate : DetRng.ChDecide;

            CharacterRecord cr = new CharacterRecord();
            cr.PersistentGuid = DetRng.Hash(seed, c, tick, 100) | 1UL;
            cr.CharacterId = c;
            cr.HomeNode = (short)nodeIdx;
            cr.CurrentNode = (short)nodeIdx;
            cr.Life = (byte)LifeState.Alive;
            cr.Ai = (byte)AiState.Simulated;
            cr.Profession = (byte)(DetRng.Hash(seed, c, tick, 101) % 6UL);
            cr.Flags = 0;
            cr.AuthoredPackId = -1;
            cr.Ethics = new Vec4f(
                DetRng.Unit(seed, c, tick, 102) * 2f - 1f,
                DetRng.Unit(seed, c, tick, 103) * 2f - 1f,
                DetRng.Unit(seed, c, tick, 104) * 2f - 1f,
                DetRng.Unit(seed, c, tick, 105) * 2f - 1f);
            cr.CBase = 20f + DetRng.Unit(seed, c, tick, 106) * 70f;
            cr.Trait0 = (short)(DetRng.Hash(seed, c, tick, 107) % 16UL);
            cr.Trait1 = (short)(DetRng.Hash(seed, c, tick, 108) % 16UL);
            cr.UniversalProf = (uint)(DetRng.Hash(seed, c, tick, 109) & 0xFFFFFFFFUL);
            cr.Skill0 = -1;
            cr.Skill1 = -1;
            cr.Skill2 = -1;
            cr.Passive = -1;
            cr.ConsItem0 = -1;
            cr.ConsItem1 = -1;
            cr.ConsItem2 = -1;
            cr.ConsItem3 = -1;
            cr.Hunger = DetRng.Unit(seed, c, tick, 110) * 25f;
            cr.Thirst = DetRng.Unit(seed, c, tick, 111) * 25f;
            cr.Fear = DetRng.Unit(seed, c, tick, 112) * 15f;
            cr.Stress = DetRng.Unit(seed, c, tick, 113) * 15f;
            cr.Despair = DetRng.Unit(seed, c, tick, ch) * 10f;
            cr.Zone = (short)(c % SimZones.FamilyCount);
            cr.FamilyId = (byte)(c % SimZones.FamilyCount);
            cr.CurrentAction = (byte)ActionId.Idle;
            SimZones.ResolveTargetCell(cr.FamilyId, c, out cr.CellX, out cr.CellZ);
            cr.RumorCount = 0;
            cr.MemoryCount = 0;
            cr.Energy = 72f + DetRng.Unit(seed, c, tick, 114) * 24f;
            cr.LastReason = (byte)DecisionReason.None;
            cr.DeprivedTicks = 0;
            cr.LastSimTick = tick;
            Characters[c] = cr;

            PlayerRelationRecord pr = new PlayerRelationRecord();
            pr.IInit = 0f;
            pr.TDeep = 0f;
            pr.BFaith = 50f;
            pr.PPenalty = 0f;
            pr.PerceivedEthics = new Vec4f(0f, 0f, 0f, 0f);
            pr.LastSFriend = 0f;
            pr.LastKBetray = 0f;
            pr.SpamCounter = 0;
            pr.Bond = (byte)BondState.Stranger;
            pr.PlotProgress = 0;
            pr.Clue0 = -1;
            pr.Clue1 = -1;
            pr.Clue2 = -1;
            pr.Clue3 = -1;
            pr.LastInteractionTick = tick;
            PlayerRelations[c] = pr;

            BlockedGoal g = new BlockedGoal();
            g.GoalDefId = -1;
            g.Blocker = (byte)BlockerType.None;
            g.Status = (byte)GoalStatus.Pending;
            g.TargetId = -1;
            g.FundsNeeded = 0;
            g.DeadlineTick = 0L;
            g.Progress = 0f;
            Goals[c] = g;
        }

        private void SeedIntraNodeEdges(int nodeIdx)
        {
            int blockStart = Nodes[nodeIdx].CharBlockStart;
            if (blockStart < 0)
            {
                return;
            }

            int aliveCount = 0;
            for (int local = 0; local < MaxResidentsPerNode; local++)
            {
                if (Characters[blockStart + local].CharacterId >= 0)
                {
                    aliveCount++;
                }
            }
            if (aliveCount < 2)
            {
                return;
            }

            ulong seed = Rng.WorldSeed;
            long tick = Clock.Tick;

            for (int local = 0; local < MaxResidentsPerNode; local++)
            {
                int src = blockStart + local;
                if (Characters[src].CharacterId < 0)
                {
                    continue;
                }

                int desired = 2 + (int)(DetRng.Hash(seed, src, tick, 200) % 3UL);
                for (int k = 0; k < desired; k++)
                {
                    if (EdgeCount >= Edges.Length)
                    {
                        return;
                    }

                    int offset = 1 + (int)(DetRng.Hash(seed, src, tick, 201 + k) % (ulong)(aliveCount - 1));
                    int dstLocal = (local + offset) % aliveCount;
                    int dst = blockStart + dstLocal;
                    if (dst == src || Characters[dst].CharacterId < 0)
                    {
                        continue;
                    }

                    RelationshipEdge e = new RelationshipEdge();
                    e.SourceId = src;
                    e.TargetId = dst;
                    e.Type = (byte)(DetRng.Hash(seed, src, tick, 210 + k) % 6UL);
                    e.Weight = (short)((int)(DetRng.Hash(seed, src, tick, 220 + k) % 161UL) - 80);
                    Edges[EdgeCount++] = e;
                }
            }
        }

        private void SeedCrossNodeEdges(int newNodeIdx, int oldCharCount)
        {
            if (oldCharCount <= 0)
            {
                return;
            }

            int newStart = Nodes[newNodeIdx].CharBlockStart;
            int newAlive = 0;
            for (int local = 0; local < MaxResidentsPerNode; local++)
            {
                if (Characters[newStart + local].CharacterId >= 0)
                {
                    newAlive++;
                }
            }
            if (newAlive == 0)
            {
                return;
            }

            int targetEdges = 6 + (int)(DetRng.Hash(Rng.WorldSeed, newNodeIdx, Clock.Tick, DetRng.ChAppend) % 5UL);
            int added = 0;
            int attempts = 0;
            int maxAttempts = targetEdges * 16;

            while (added < targetEdges && attempts < maxAttempts)
            {
                attempts++;
                if (EdgeCount >= Edges.Length)
                {
                    break;
                }

                int srcLocal = (int)(DetRng.Hash(Rng.WorldSeed, newNodeIdx * 1000 + attempts, Clock.Tick, DetRng.ChAppend) % (ulong)newAlive);
                int src = newStart + srcLocal;
                int dst = (int)(DetRng.Hash(Rng.WorldSeed, newNodeIdx * 2000 + attempts, Clock.Tick, DetRng.ChAppend) % (ulong)oldCharCount);
                if (dst == src || Characters[src].CharacterId < 0 || Characters[dst].CharacterId < 0)
                {
                    continue;
                }

                RelationshipEdge e = new RelationshipEdge();
                e.SourceId = src;
                e.TargetId = dst;
                e.Type = (byte)(DetRng.Hash(Rng.WorldSeed, src, Clock.Tick + attempts, DetRng.ChAppend) % 6UL);
                e.Weight = (short)((int)(DetRng.Hash(Rng.WorldSeed, dst, Clock.Tick + attempts, DetRng.ChAppend) % 161UL) - 80);
                Edges[EdgeCount++] = e;
                added++;
            }
        }

        private void AssignFamiliesAndHomeCells(int nodeIdx)
        {
            int blockStart = Nodes[nodeIdx].CharBlockStart;
            if (blockStart < 0)
            {
                return;
            }

            int[] parent = new int[SlotsPerPlayableNode];
            for (int i = 0; i < SlotsPerPlayableNode; i++)
            {
                parent[i] = i;
            }

            for (int eIdx = 0; eIdx < EdgeCount; eIdx++)
            {
                ref readonly RelationshipEdge e = ref Edges[eIdx];
                if (e.Type != (byte)RelationType.Kin)
                {
                    continue;
                }
                int a = e.SourceId - blockStart;
                int b = e.TargetId - blockStart;
                if (a < 0 || a >= SlotsPerPlayableNode || b < 0 || b >= SlotsPerPlayableNode || a == b)
                {
                    continue;
                }
                int ra = FindLocalRoot(parent, a);
                int rb = FindLocalRoot(parent, b);
                if (ra != rb)
                {
                    if (ra < rb) parent[rb] = ra;
                    else parent[ra] = rb;
                }
            }

            for (int local = 0; local < SlotsPerPlayableNode; local++)
            {
                int c = blockStart + local;
                if (c >= CharacterCount || Characters[c].CharacterId < 0)
                {
                    continue;
                }
                int root = FindLocalRoot(parent, local);
                byte fid = (byte)(root % SimZones.FamilyCount);
                ref CharacterRecord cr = ref Characters[c];
                cr.FamilyId = fid;
                cr.Zone = fid;
                cr.CurrentAction = (byte)ActionId.Sleep;
                SimZones.ResolveTargetCell(fid, cr.CharacterId, out cr.CellX, out cr.CellZ);
            }
        }

        private static int FindLocalRoot(int[] parent, int x)
        {
            int r = x;
            while (parent[r] != r)
            {
                r = parent[r];
            }
            while (parent[x] != r)
            {
                int p = parent[x];
                parent[x] = r;
                x = p;
            }
            return r;
        }

        private static float Clamp0100(float v)
        {
            if (float.IsNaN(v) || v < 0f) return 0f;
            if (v > 100f) return 100f;
            return v;
        }
    }
}
