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
            _sb.Append("  |  Zone: ").Append(CausalLabels.GetZoneName(ch.Zone)).Append('\n');
            _sb.Append("Action: ").Append((ActionId)ch.CurrentAction);
            _sb.Append("  |  Energy: ").Append(Mathf.RoundToInt(ch.Energy)).Append("%\n");
            _sb.Append("Why: ").Append(CausalLabels.GetReason(ch.LastReason)).Append('\n');
            if (bridge.ActiveNodeIndex >= 0 && bridge.ActiveNodeIndex < bridge.NodeCount)
            {
                ref readonly WorldNodeRecord curNode = ref bridge.GetActiveNode();
                _sb.Append("Order: ").Append(CausalLabels.GetZoneName(curNode.PatrolZone));
                if (curNode.PatrolIssuerId >= 0)
                {
                    _sb.Append(" by #").Append(curNode.PatrolIssuerId);
                }
                _sb.Append(" (").Append(CausalLabels.GetDirective(curNode.PatrolReason)).Append(")\n");
            }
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
                ref readonly CharacterRecord sel = ref bridge.GetCharacter(selectedCharIdx);
                _sb.Length = 0;
                _sb.Append('#').Append(selectedCharIdx)
                   .Append(' ').Append(SocialWebGraphView.GetShortRole(sel.Profession))
                   .Append(" | ").Append(sel.Coins).Append("g")
                   .Append(" Food:").Append(sel.FoodPts)
                   .Append(" Tool:").Append(sel.ToolDur)
                   .Append(" WMin:").Append(sel.WorkMin)
                   .Append(" | R:").Append(rCount).Append(" M:").Append(mCount);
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
                AppendGoalActionHint(_sb, (BlockerType)g.Blocker, g.FundsNeeded);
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
            RenderTravelOverview(travelText, bridge, statusHeader, 1, null);
        }

        public void RenderTravelOverview(Text travelText, SimBridge bridge, Text statusHeader, int selectedDestNode)
        {
            RenderTravelOverview(travelText, bridge, statusHeader, selectedDestNode, null);
        }

        public void RenderTravelOverview(Text travelText, SimBridge bridge, Text statusHeader, int selectedDestNode, ChapterTracker chapters)
        {
            if (statusHeader != null)
            {
                statusHeader.text = "WORLD MAP, TRAVEL & DOUBLE-FACE (6 VILLAGES)";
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
            if (selectedDestNode < 0 || selectedDestNode >= nodes || selectedDestNode == active)
            {
                selectedDestNode = (active + 1) % Mathf.Max(1, nodes);
            }

            if (chapters != null)
            {
                Core.Data.StoryChapterDef chDef = chapters.GetActiveChapterDef();
                bool clueDone = chapters.IsChapterClueUnlocked(chapters.CurrentChapter);
                _sb.Append("Story: ").Append(chDef.Title)
                   .Append("  |  Clue: ").Append(clueDone ? "YES" : "NO").Append('\n');
            }

            _sb.Append("Active: ").Append(Core.Data.StoryChapterCatalog.GetVillageName(active));
            _sb.Append("  |  Cross-Village Rumors: ").Append(bridge.CrossVillageRumorCount).Append('\n');
            _sb.Append("Target: ").Append(Core.Data.StoryChapterCatalog.GetVillageName(selectedDestNode)).Append("\n\n");

            for (int i = 0; i < nodes; i++)
            {
                ref readonly WorldNodeRecord nr = ref bridge.GetNode(i);
                int mins = (i == active) ? 0 : bridge.GetTravelMinutes(active, i);
                bridge.GetVillageStatusSummary(
                    i,
                    out float stability,
                    out bool inVacuum,
                    out int vacuumHours,
                    out int compromisedCount,
                    out int blockedGoalCount,
                    out int chronicleCount);
                float econMul = bridge.GetVillageEconomyMultiplier(i);

                _sb.Append(i == active ? "> " : (i == selectedDestNode ? "* " : "  "));
                _sb.Append(Core.Data.StoryChapterCatalog.GetVillageName(i));
                _sb.Append(" | T:").Append(nr.RepTrust.ToString("0")).Append(" F:").Append(nr.RepFear.ToString("0"));
                _sb.Append(" | Stab:").Append(Mathf.RoundToInt(stability)).Append('%');
                _sb.Append(" | Econ:x").Append(econMul.ToString("0.00"));
                if (i == active) _sb.Append(" [HERE]\n");
                else _sb.Append(" | ").Append(mins).Append("m (").Append((mins / 60f).ToString("0.0")).Append("h)\n");

                _sb.Append("   P:").Append(Mathf.RoundToInt(nr.P0))
                   .Append('/').Append(Mathf.RoundToInt(nr.P1))
                   .Append('/').Append(Mathf.RoundToInt(nr.P2))
                   .Append('/').Append(Mathf.RoundToInt(nr.P3))
                   .Append('/').Append(Mathf.RoundToInt(nr.P4))
                   .Append("  Tr:").Append(nr.Treasury).Append("g Till:").Append(nr.Till).Append("g")
                   .Append(" Gr:").Append(nr.StockGrain).Append(" Br:").Append(nr.StockBread)
                   .Append(" Or:").Append(nr.StockOre).Append(" Tl:").Append(nr.StockTools)
                   .Append(" Rm:").Append(nr.StockRemedy).Append(" Ml:").Append(nr.StockMeal)
                   .Append(" Tm:").Append(nr.StockTimber).Append(" Sl:").Append(nr.StockSalt)
                   .Append(" P5:").Append(Mathf.RoundToInt(nr.P5));
                _sb.Append(" | Comp:").Append(compromisedCount);
                _sb.Append(" | Goals:").Append(blockedGoalCount);
                _sb.Append(" | Chr:").Append(chronicleCount);
                if (inVacuum)
                {
                    _sb.Append(" | VACUUM! ").Append(vacuumHours).Append('h');
                }
                _sb.Append('\n');
            }

            if (nodes >= 2)
            {
                bridge.ComputeDoubleFaceSummary(
                    active, selectedDestNode,
                    out _, out _, out _, out _,
                    out _, out _, out float deltaNorm, out _);
                _sb.Append("\nDouble-Face Delta (Active vs Target): ").Append(deltaNorm.ToString("0.00"));
                if (deltaNorm >= 0.40f) _sb.Append("  [DECEPTION RISK]");
            }

            travelText.text = _sb.ToString();
        }

        private static void AppendGoalActionHint(StringBuilder sb, BlockerType blocker, int fundsNeeded)
        {
            switch (blocker)
            {
                case BlockerType.Funds:
                    sb.Append(" [Solve: ").Append(fundsNeeded > 0 ? fundsNeeded : 10).Append("g]");
                    break;
                case BlockerType.Fear:
                    sb.Append(" [Solve: Calm/Protect]");
                    break;
                case BlockerType.Intel:
                    sb.Append(" [Solve: Eavesdrop/Clue]");
                    break;
                case BlockerType.Timing:
                    sb.Append(" [Solve: Wait/Escort]");
                    break;
                case BlockerType.Waiting:
                    sb.Append(" [Solve: Check Back]");
                    break;
                default:
                    sb.Append(" [Solve]");
                    break;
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
