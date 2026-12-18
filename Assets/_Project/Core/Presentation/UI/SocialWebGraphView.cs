using System.Text;
using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Renders Village 1 residents grouped by profession/role and color-coded
    /// RelationshipEdge lines using prewarmed SocialWebPools.
    /// Zero allocations on render outside Text.text assignment on dirty rebuilds.
    /// </summary>
    public sealed class SocialWebGraphView : MonoBehaviour
    {
        private const int MaxEdgeQueryPerChar = 16;

        private readonly RelationshipEdge[] _edgeBuf = new RelationshipEdge[MaxEdgeQueryPerChar];
        private readonly Vector2[] _nodePos = new Vector2[SocialWebPools.MaxNodeCards];
        private readonly int[] _charToCard = new int[SocialWebPools.MaxNodeCards];
        private readonly StringBuilder _sb = new StringBuilder(32);

        public void Render(SocialWebPools pools, SimBridge bridge, RectTransform graphArea, int selectedCharIdx)
        {
            if (pools == null || !pools.IsPrewarmed)
            {
                return;
            }

            pools.HideAllNodesAndEdges();

            if (bridge == null || !bridge.IsInitialized || graphArea == null)
            {
                return;
            }

            int totalChars = bridge.CharacterCount;
            if (totalChars > SocialWebPools.MaxNodeCards)
            {
                totalChars = SocialWebPools.MaxNodeCards;
            }

            for (int i = 0; i < SocialWebPools.MaxNodeCards; i++)
            {
                _charToCard[i] = -1;
            }

            Rect rect = graphArea.rect;
            float halfW = rect.width > 80f ? (rect.width * 0.5f - 38f) : 260f;
            float halfH = rect.height > 80f ? (rect.height * 0.5f - 28f) : 180f;

            // Deterministic concentric ring placement grouped by Profession % 6.
            int cardIdx = 0;
            for (int c = 0; c < totalChars && cardIdx < SocialWebPools.MaxNodeCards; c++)
            {
                ref readonly CharacterRecord ch = ref bridge.GetCharacter(c);
                SocialWebPools.NodeCardEntry card = pools.Nodes[cardIdx];
                if (card == null) break;

                int group = ch.Profession % 6;
                float groupAngle = (group / 6f) * Mathf.PI * 2f;
                int slotInGroup = c / 6;
                float radiusFrac = 0.28f + 0.68f * ((slotInGroup % 4) / 3f);
                float angleJitter = ((slotInGroup / 4) - 0.5f) * 0.28f + ((c % 6) * 0.08f);
                float angle = groupAngle + angleJitter;

                Vector2 pos = new Vector2(
                    Mathf.Cos(angle) * halfW * radiusFrac,
                    Mathf.Sin(angle) * halfH * radiusFrac);

                _nodePos[cardIdx] = pos;
                _charToCard[c] = cardIdx;

                card.CharIdx = c;
                card.Binder.TargetCharIdx = c;
                card.Rect.anchoredPosition = pos;

                bool isSelected = (c == selectedCharIdx);
                card.Bg.color = GetNodeColor(ch.Life, bridge.GetPlayerRelation(c).Bond, isSelected);
                card.Rect.sizeDelta = isSelected ? new Vector2(62f, 32f) : new Vector2(54f, 26f);

                _sb.Length = 0;
                _sb.Append('#');
                _sb.Append(c);
                _sb.Append(' ');
                _sb.Append(GetShortRole(ch.Profession));
                card.Label.text = _sb.ToString();

                card.Root.SetActive(true);
                cardIdx++;
            }

            // Render relationship edges from prewarmed edge pool.
            int edgeIdx = 0;
            for (int c = 0; c < totalChars && edgeIdx < SocialWebPools.MaxEdgeLines; c++)
            {
                int srcCard = _charToCard[c];
                if (srcCard < 0) continue;

                int n = bridge.CopyIncidentEdges(c, _edgeBuf, MaxEdgeQueryPerChar);
                for (int i = 0; i < n && edgeIdx < SocialWebPools.MaxEdgeLines; i++)
                {
                    RelationshipEdge e = _edgeBuf[i];
                    int target = e.TargetId;
                    if (target < 0 || target >= totalChars || target == c) continue;
                    int dstCard = _charToCard[target];
                    if (dstCard < 0) continue;

                    // Deduplicate undirected pairs unless one side is selected.
                    if (target < c && c != selectedCharIdx && target != selectedCharIdx)
                    {
                        continue;
                    }

                    bool isIncidentToSelected = selectedCharIdx >= 0 && (c == selectedCharIdx || target == selectedCharIdx);
                    SocialWebPools.EdgeLineEntry line = pools.Edges[edgeIdx];
                    if (line == null) break;

                    Vector2 a = _nodePos[srcCard];
                    Vector2 b = _nodePos[dstCard];
                    Vector2 delta = b - a;
                    float len = delta.magnitude;
                    if (len < 1f) continue;

                    line.SourceIdx = c;
                    line.TargetIdx = target;
                    line.Rect.anchoredPosition = a;
                    line.Rect.sizeDelta = new Vector2(len, isIncidentToSelected ? 3.2f : 1.5f);
                    float angDeg = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    line.Rect.localRotation = Quaternion.Euler(0f, 0f, angDeg);
                    line.Line.color = GetEdgeColor((RelationType)e.Type, selectedCharIdx < 0 || isIncidentToSelected);
                    line.Root.SetActive(true);
                    edgeIdx++;
                }
            }
        }

        private static Color GetNodeColor(byte life, byte bond, bool selected)
        {
            if (selected) return new Color(0.95f, 0.72f, 0.16f, 1f);
            if (life == (byte)LifeState.Dead) return new Color(0.24f, 0.24f, 0.26f, 0.85f);
            if (life == (byte)LifeState.Captured) return new Color(0.62f, 0.22f, 0.22f, 0.95f);
            if (life == (byte)LifeState.Dying) return new Color(0.75f, 0.35f, 0.12f, 0.95f);

            switch ((BondState)bond)
            {
                case BondState.Compromised: return new Color(0.72f, 0.20f, 0.42f, 0.96f);
                case BondState.Friend: return new Color(0.18f, 0.56f, 0.36f, 0.95f);
                case BondState.Hostile: return new Color(0.65f, 0.24f, 0.20f, 0.95f);
                case BondState.Acquainted: return new Color(0.20f, 0.40f, 0.62f, 0.95f);
                default: return new Color(0.16f, 0.22f, 0.30f, 0.92f);
            }
        }

        private static Color GetEdgeColor(RelationType type, bool highlighted)
        {
            float a = highlighted ? 0.90f : 0.18f;
            switch (type)
            {
                case RelationType.Kin: return new Color(0.95f, 0.78f, 0.35f, a);
                case RelationType.Friend: return new Color(0.28f, 0.82f, 0.48f, a);
                case RelationType.Rival: return new Color(0.92f, 0.28f, 0.28f, a);
                case RelationType.Romance: return new Color(0.95f, 0.45f, 0.72f, a);
                case RelationType.Employer: return new Color(0.45f, 0.72f, 0.98f, a);
                case RelationType.Faction: return new Color(0.68f, 0.52f, 0.95f, a);
                default: return new Color(0.65f, 0.68f, 0.72f, a);
            }
        }

        public static string GetShortRole(byte profession)
        {
            switch (profession % 6)
            {
                case 0: return "GRD";
                case 1: return "MRK";
                case 2: return "HLK";
                case 3: return "SCR";
                case 4: return "WRK";
                default: return "CIT";
            }
        }
    }
}
