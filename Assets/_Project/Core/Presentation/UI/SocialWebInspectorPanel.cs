using System.Text;
using Core.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation
{
    /// <summary>
    /// Clickable inspector + Compromised Clues, Rumor Provenance, and Blocked-Goal
    /// tracker panel for the Investigator Board (strictly read-only against SimBridge).
    /// Zero allocations on Update; rebuilds only on dirty open/selection/tab events.
    /// </summary>
    public sealed class SocialWebInspectorPanel : MonoBehaviour
    {
        private readonly int[] _clueChars = new int[SocialWebPools.MaxClueRows];
        private readonly short[] _clueIds = new short[SocialWebPools.MaxClueRows];
        private readonly TransientRumor[] _rumors = new TransientRumor[SimWorld.RumorSlots];
        private readonly PermanentMemory[] _memories = new PermanentMemory[SimWorld.MemorySlots];
        private readonly int[] _blockedChars = new int[SocialWebPools.MaxNodeCards];
        private readonly StringBuilder _sb = new StringBuilder(512);

        public void RenderInspector(Text inspectorText, SimBridge bridge, int selectedCharIdx, int totalIntel, int totalWitnesses)
        {
            if (inspectorText == null) return;

            _sb.Length = 0;
            if (bridge == null || !bridge.IsInitialized)
            {
                _sb.Append("INSPECTOR\nSimBridge not initialized.");
                inspectorText.text = _sb.ToString();
                return;
            }

            if (selectedCharIdx < 0 || selectedCharIdx >= bridge.CharacterCount)
            {
                _sb.Append("INSPECTOR — VILLAGE 1\n");
                _sb.Append("Residents: ").Append(bridge.CharacterCount);
                _sb.Append(" | Edges: ").Append(bridge.EdgeCount).Append('\n');
                _sb.Append("Tick: ").Append(bridge.Clock.Tick);
                _sb.Append(" | Scale: ").Append(bridge.TimeScale.ToString("0.00")).Append('\n');
                _sb.Append("Intel: ").Append(totalIntel);
                _sb.Append(" | Witness: ").Append(totalWitnesses).Append('\n');
                _sb.Append("\nClick any resident node or\nBlocked-Goal row to inspect.");
                inspectorText.text = _sb.ToString();
                return;
            }

            ref readonly CharacterRecord ch = ref bridge.GetCharacter(selectedCharIdx);
            ref readonly PlayerRelationRecord rel = ref bridge.GetPlayerRelation(selectedCharIdx);
            ref readonly BlockedGoal goal = ref bridge.GetGoal(selectedCharIdx);

            _sb.Append("RESIDENT #").Append(selectedCharIdx);
            _sb.Append(" (").Append(SocialWebGraphView.GetShortRole(ch.Profession)).Append(")\n");
            _sb.Append("Life: ").Append(LifeName((LifeState)ch.Life));
            _sb.Append("  |  Bond: ").Append(BondName((BondState)rel.Bond)).Append('\n');
            _sb.Append("Traits: ").Append(ch.Trait0).Append(", ").Append(ch.Trait1);
            _sb.Append("  |  Zone: ").Append(ch.Zone).Append('\n');
            _sb.Append("I_init: ").Append(rel.IInit.ToString("0.0"));
            _sb.Append("  T_deep: ").Append(rel.TDeep.ToString("0.0")).Append('\n');
            _sb.Append("B_faith: ").Append(rel.BFaith.ToString("0.0"));
            _sb.Append("  P_pen: ").Append(rel.PPenalty.ToString("0.0")).Append('\n');
            _sb.Append("SFriend: ").Append(rel.LastSFriend.ToString("0.0"));
            _sb.Append("  KBetray: ").Append(rel.LastKBetray.ToString("0.0")).Append('\n');
            _sb.Append("Perceived Ethics: (")
               .Append(rel.PerceivedEthics.X.ToString("0.0")).Append(", ")
               .Append(rel.PerceivedEthics.Y.ToString("0.0")).Append(", ")
               .Append(rel.PerceivedEthics.Z.ToString("0.0")).Append(", ")
               .Append(rel.PerceivedEthics.W.ToString("0.0")).Append(")\n");

            _sb.Append("Goal: ");
            if (goal.GoalDefId >= 0)
            {
                _sb.Append('#').Append(goal.GoalDefId);
                _sb.Append(" [").Append(BlockerName((BlockerType)goal.Blocker)).Append("] ");
                _sb.Append(Mathf.RoundToInt(goal.Progress * 100f)).Append('%');
            }
            else
            {
                _sb.Append("None");
            }
            _sb.Append('\n');

            _sb.Append("Rumors: ").Append(ch.RumorCount);
            _sb.Append("  |  Memories: ").Append(ch.MemoryCount);
            inspectorText.text = _sb.ToString();
        }

        public void RenderClues(SocialWebPools pools, Text statusHeader, SimBridge bridge)
        {
            SocialWebPools.HideRows(pools.ClueRows);
            if (bridge == null || !bridge.IsInitialized)
            {
                if (statusHeader != null) statusHeader.text = "COMPROMISED CLUES — No simulation";
                return;
            }

            // Reads only discovered ClueIDs (never leaks hidden PlotProgress scores).
            int count = bridge.CopyCompromisedClues(_clueChars, _clueIds, SocialWebPools.MaxClueRows);
            if (statusHeader != null)
            {
                _sb.Length = 0;
                _sb.Append("COMPROMISED CLUES (").Append(count).Append(" discovered)");
                statusHeader.text = _sb.ToString();
            }

            for (int i = 0; i < count; i++)
            {
                SocialWebPools.RowEntry row = pools.ClueRows[i];
                if (row == null) break;
                int c = _clueChars[i];
                short clueId = _clueIds[i];
                ref readonly PlayerRelationRecord rel = ref bridge.GetPlayerRelation(c);

                row.CharIdx = c;
                row.Binder.TargetCharIdx = c;

                _sb.Length = 0;
                _sb.Append("Clue #").Append(clueId);
                _sb.Append(" — Resident #").Append(c);
                _sb.Append(" [").Append(BondName((BondState)rel.Bond)).Append("]");
                row.Label.text = _sb.ToString();
                row.Root.SetActive(true);
            }
        }

        public void RenderRumors(SocialWebPools pools, Text statusHeader, SimBridge bridge, int selectedCharIdx)
        {
            SocialWebPools.HideRows(pools.RumorRows);
            if (bridge == null || !bridge.IsInitialized || selectedCharIdx < 0 || selectedCharIdx >= bridge.CharacterCount)
            {
                if (statusHeader != null) statusHeader.text = "RUMOR PROVENANCE — Select a resident";
                return;
            }

            int rCount = bridge.CopyRumors(selectedCharIdx, _rumors, SimWorld.RumorSlots);
            int mCount = bridge.CopyMemories(selectedCharIdx, _memories, SimWorld.MemorySlots);
            long nowTick = bridge.Clock.Tick;

            if (statusHeader != null)
            {
                _sb.Length = 0;
                _sb.Append("RESIDENT #").Append(selectedCharIdx)
                   .Append(" — Rumors: ").Append(rCount)
                   .Append(" | Memories: ").Append(mCount);
                statusHeader.text = _sb.ToString();
            }

            int rowIdx = 0;
            for (int i = 0; i < rCount && rowIdx < SocialWebPools.MaxRumorRows; i++)
            {
                TransientRumor tr = _rumors[i];
                InfoPacket pkt;
                bool hasPkt = bridge.TryGetPacket(tr.PacketIndex, out pkt);

                SocialWebPools.RowEntry row = pools.RumorRows[rowIdx++];
                row.CharIdx = hasPkt ? pkt.AttributedActorId : tr.SubjectId;
                row.Binder.TargetCharIdx = row.CharIdx >= 0 ? row.CharIdx : selectedCharIdx;

                _sb.Length = 0;
                _sb.Append("[R] evt=").Append(tr.EventType)
                   .Append(" subj=#").Append(tr.SubjectId)
                   .Append(" hops=").Append(tr.Hops)
                   .Append(" conf=").Append(tr.Confidence.ToString("0.00"))
                   .Append(" age=").Append(nowTick >= tr.HeardTick ? (nowTick - tr.HeardTick) : 0L);
                if (hasPkt)
                {
                    _sb.Append(" | orig=#").Append(pkt.ActorId)
                       .Append(" attr=#").Append(pkt.AttributedActorId)
                       .Append(" dE=(").Append(pkt.Action.X.ToString("0.0")).Append(',').Append(pkt.Action.Y.ToString("0.0")).Append(')');
                }
                row.Label.text = _sb.ToString();
                row.Root.SetActive(true);
            }

            for (int i = 0; i < mCount && rowIdx < SocialWebPools.MaxRumorRows; i++)
            {
                PermanentMemory pm = _memories[i];
                SocialWebPools.RowEntry row = pools.RumorRows[rowIdx++];
                row.CharIdx = pm.SubjectId;
                row.Binder.TargetCharIdx = pm.SubjectId >= 0 ? pm.SubjectId : selectedCharIdx;

                _sb.Length = 0;
                _sb.Append("[M] evt=").Append(pm.EventId)
                   .Append(" kind=").Append(pm.Kind)
                   .Append(" subj=#").Append(pm.SubjectId)
                   .Append(" val=").Append(pm.Valence)
                   .Append(" tick=").Append(pm.Tick);
                row.Label.text = _sb.ToString();
                row.Root.SetActive(true);
            }
        }

        public void RenderBlockedGoals(SocialWebPools pools, Text statusHeader, SimBridge bridge, BlockerType filter, int selectedCharIdx)
        {
            SocialWebPools.HideRows(pools.BlockedGoalRows);
            if (bridge == null || !bridge.IsInitialized)
            {
                if (statusHeader != null) statusHeader.text = "BLOCKED GOALS — No simulation";
                return;
            }

            int total = bridge.CopyBlockedGoals(_blockedChars, _blockedChars.Length);
            int shown = 0;
            for (int i = 0; i < total && shown < SocialWebPools.MaxBlockedGoalRows; i++)
            {
                int c = _blockedChars[i];
                ref readonly BlockedGoal g = ref bridge.GetGoal(c);
                if (filter != BlockerType.None && g.Blocker != (byte)filter)
                {
                    continue;
                }

                SocialWebPools.RowEntry row = pools.BlockedGoalRows[shown++];
                row.CharIdx = c;
                row.Binder.TargetCharIdx = c;
                row.Bg.color = (c == selectedCharIdx)
                    ? new Color(0.42f, 0.32f, 0.12f, 0.95f)
                    : new Color(0.11f, 0.14f, 0.19f, 0.90f);

                _sb.Length = 0;
                _sb.Append('#').Append(c)
                   .Append(" Goal ").Append(g.GoalDefId)
                   .Append(" — ").Append(BlockerName((BlockerType)g.Blocker))
                   .Append(" (").Append(Mathf.RoundToInt(g.Progress * 100f)).Append("%)");
                if (g.FundsNeeded > 0)
                {
                    _sb.Append(" funds=").Append(g.FundsNeeded);
                }
                row.Label.text = _sb.ToString();
                row.Root.SetActive(true);
            }

            if (statusHeader != null)
            {
                _sb.Length = 0;
                _sb.Append("BLOCKED GOALS (").Append(shown).Append('/').Append(total)
                   .Append(") Filter: ").Append(filter == BlockerType.None ? "ALL" : BlockerName(filter));
                statusHeader.text = _sb.ToString();
            }
        }

        public void RenderTravelOverview(Text travelText, SimBridge bridge, Text statusHeader)
        {
            if (statusHeader != null)
            {
                statusHeader.text = "TRAVEL & DOUBLE-FACE REPUTATION (PHASE 4)";
            }

            if (travelText == null) return;
            _sb.Length = 0;

            if (bridge == null || !bridge.IsInitialized)
            {
                _sb.Append("SimBridge not initialized.");
                travelText.text = _sb.ToString();
                return;
            }

            int active = bridge.ActiveNodeIndex;
            int nodes = bridge.NodeCount;
            _sb.Append("Active Village: ").Append(GetVillageName(active)).Append(" (Node #").Append(active).Append(")\n");
            _sb.Append("World Nodes: ").Append(nodes).Append("  |  Cross-Village Rumors: ").Append(bridge.CrossVillageRumorCount).Append("\n\n");

            if (nodes >= 2)
            {
                bridge.ComputeDoubleFaceSummary(
                    0, 1,
                    out float trustA, out float fearA,
                    out float trustB, out float fearB,
                    out Vec4f eA, out Vec4f eB,
                    out float deltaNorm, out int crossRumors);

                _sb.Append("[Node 0] ").Append(GetVillageName(0))
                   .Append(active == 0 ? "  <ACTIVE>\n" : "\n");
                _sb.Append("   Trust: ").Append(trustA.ToString("0.0"))
                   .Append("  |  Fear: ").Append(fearA.ToString("0.0")).Append('\n');
                _sb.Append("   Perceived Ethics: (")
                   .Append(eA.X.ToString("0.00")).Append(", ")
                   .Append(eA.Y.ToString("0.00")).Append(", ")
                   .Append(eA.Z.ToString("0.00")).Append(", ")
                   .Append(eA.W.ToString("0.00")).Append(")\n\n");

                _sb.Append("[Node 1] ").Append(GetVillageName(1))
                   .Append(active == 1 ? "  <ACTIVE>\n" : "\n");
                _sb.Append("   Trust: ").Append(trustB.ToString("0.0"))
                   .Append("  |  Fear: ").Append(fearB.ToString("0.0")).Append('\n');
                _sb.Append("   Perceived Ethics: (")
                   .Append(eB.X.ToString("0.00")).Append(", ")
                   .Append(eB.Y.ToString("0.00")).Append(", ")
                   .Append(eB.Z.ToString("0.00")).Append(", ")
                   .Append(eB.W.ToString("0.00")).Append(")\n\n");

                int mins = bridge.GetTravelMinutes(active, active == 0 ? 1 : 0);
                _sb.Append("Travel Time (0 <-> 1): ").Append(mins).Append(" min (")
                   .Append((mins / 60f).ToString("0.0")).Append(" h)\n");
                _sb.Append("Double-Face Delta ||E0 - E1||: ").Append(deltaNorm.ToString("0.00"));
                if (deltaNorm >= 0.40f)
                {
                    _sb.Append("  [DECEPTION RISK]");
                }
                _sb.Append('\n');
                _sb.Append("Courier Rumors Sent: ").Append(crossRumors);
            }

            travelText.text = _sb.ToString();
        }

        private static string GetVillageName(int nodeIdx)
        {
            switch (nodeIdx)
            {
                case 0: return "Village 1 — Frontier";
                case 1: return "Village 2 — River Port";
                default: return "Node #" + nodeIdx;
            }
        }

        private static string LifeName(LifeState s)
        {
            switch (s)
            {
                case LifeState.Alive: return "Alive";
                case LifeState.Dying: return "Dying";
                case LifeState.Dead: return "Dead";
                case LifeState.Captured: return "Captured";
                case LifeState.Missing: return "Missing";
                default: return "Unknown";
            }
        }

        private static string BondName(BondState b)
        {
            switch (b)
            {
                case BondState.Stranger: return "Stranger";
                case BondState.Acquainted: return "Acquainted";
                case BondState.Friend: return "Friend";
                case BondState.Compromised: return "Compromised";
                case BondState.Hostile: return "Hostile";
                default: return "Unknown";
            }
        }

        public static string BlockerName(BlockerType t)
        {
            switch (t)
            {
                case BlockerType.None: return "None";
                case BlockerType.Fear: return "Fear";
                case BlockerType.Funds: return "Funds";
                case BlockerType.Timing: return "Timing";
                case BlockerType.Waiting: return "Waiting";
                case BlockerType.Intel: return "Intel";
                default: return "Other";
            }
        }
    }
}
