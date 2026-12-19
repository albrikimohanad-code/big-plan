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
        private const int GroupCount = 6;
        private const float CardWidth = 54f;
        private const float CardHeight = 26f;
        private const float SelectedCardWidth = 62f;
        private const float SelectedCardHeight = 32f;

        private readonly RelationshipEdge[] _edgeBuf = new RelationshipEdge[MaxEdgeQueryPerChar];
        private readonly Vector2[] _nodePos = new Vector2[SocialWebPools.MaxNodeCards];
        private readonly int[] _charToCard = new int[SocialWebPools.MaxNodeCards];
        private readonly int[] _groupCounts = new int[GroupCount];
        private readonly int[] _groupCursors = new int[GroupCount];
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

            bridge.GetNodeCharacterRange(bridge.ActiveNodeIndex, out int nodeStart, out int nodeEnd);
            int totalChars = nodeEnd > nodeStart ? (nodeEnd - nodeStart) : bridge.CharacterCount;
            if (totalChars > SocialWebPools.MaxNodeCards)
            {
                totalChars = SocialWebPools.MaxNodeCards;
            }

            for (int i = 0; i < SocialWebPools.MaxNodeCards; i++)
            {
                _charToCard[i] = -1;
            }

            Rect rect = graphArea.rect;
            float areaW = rect.width > 120f ? (rect.width - 24f) : 640f;
            float areaH = rect.height > 120f ? (rect.height - 24f) : 440f;

            // Count residents per profession cluster (3x2 grid) to guarantee zero node overlap.
            for (int g = 0; g < GroupCount; g++)
            {
                _groupCounts[g] = 0;
                _groupCursors[g] = 0;
            }
            for (int i = 0; i < totalChars; i++)
            {
                int c = nodeStart + i;
                ref readonly CharacterRecord chCount = ref bridge.GetCharacter(c);
                int g = chCount.Profession % GroupCount;
                if (g < 0) g += GroupCount;
                _groupCounts[g]++;
            }

            float cellW = areaW / 3f;
            float cellH = areaH / 2f;
            float usableCellW = Mathf.Max(CardWidth, cellW - 14f);
            float usableCellH = Mathf.Max(CardHeight, cellH - 14f);

            // Check if any cluster cannot fit comfortably inside one 3x2 sector; fall back to full grid if so.
            bool useFullGrid = false;
            for (int g = 0; g < GroupCount; g++)
            {
                int cnt = _groupCounts[g];
                if (cnt <= 0) continue;
                int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(cnt * (usableCellW / usableCellH))));
                int rows = Mathf.CeilToInt((float)cnt / cols);
                if (cols * (CardWidth + 4f) > usableCellW + 2f || rows * (CardHeight + 4f) > usableCellH + 2f)
                {
                    useFullGrid = true;
                    break;
                }
            }

            int fullCols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(1, totalChars) * (areaW / areaH))));
            int fullRows = Mathf.Max(1, Mathf.CeilToInt((float)totalChars / fullCols));

            int cardIdx = 0;
            for (int i = 0; i < totalChars && cardIdx < SocialWebPools.MaxNodeCards; i++)
            {
                int c = nodeStart + i;
                ref readonly CharacterRecord ch = ref bridge.GetCharacter(c);
                SocialWebPools.NodeCardEntry card = pools.Nodes[cardIdx];
                if (card == null) break;

                Vector2 pos;
                if (useFullGrid)
                {
                    int col = cardIdx % fullCols;
                    int row = cardIdx / fullCols;
                    float stepX = fullCols > 1 ? (areaW - CardWidth) / (fullCols - 1) : 0f;
                    float stepY = fullRows > 1 ? (areaH - CardHeight) / (fullRows - 1) : 0f;
                    float px = (fullCols > 1 ? (-areaW * 0.5f + CardWidth * 0.5f + col * stepX) : 0f);
                    float py = (fullRows > 1 ? (areaH * 0.5f - CardHeight * 0.5f - row * stepY) : 0f);
                    pos = new Vector2(px, py);
                }
                else
                {
                    int group = ch.Profession % GroupCount;
                    if (group < 0) group += GroupCount;
                    int cnt = _groupCounts[group];
                    int slot = _groupCursors[group]++;

                    int gCol = group % 3;
                    int gRow = group / 3;
                    float cellCenterX = (gCol - 1f) * cellW;
                    float cellCenterY = (0.5f - gRow) * cellH;

                    int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(cnt * (usableCellW / usableCellH))));
                    int rows = Mathf.CeilToInt((float)cnt / cols);
                    int col = slot % cols;
                    int row = slot / cols;

                    float stepX = cols > 1 ? Mathf.Min(CardWidth + 14f, (usableCellW - CardWidth) / (cols - 1)) : 0f;
                    float stepY = rows > 1 ? Mathf.Min(CardHeight + 14f, (usableCellH - CardHeight) / (rows - 1)) : 0f;

                    float localX = (col - (cols - 1) * 0.5f) * stepX;
                    float localY = ((rows - 1) * 0.5f - row) * stepY;
                    pos = new Vector2(cellCenterX + localX, cellCenterY + localY);
                }

                _nodePos[cardIdx] = pos;
                _charToCard[i] = cardIdx;

                card.CharIdx = c;
                card.Binder.TargetCharIdx = c;
                card.Rect.anchoredPosition = pos;

                bool isSelected = (c == selectedCharIdx);
                card.Bg.color = GetNodeColor(ch.Life, bridge.GetPlayerRelation(c).Bond, isSelected);
                card.Rect.sizeDelta = isSelected
                    ? new Vector2(SelectedCardWidth, SelectedCardHeight)
                    : new Vector2(CardWidth, CardHeight);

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
            for (int i = 0; i < totalChars && edgeIdx < SocialWebPools.MaxEdgeLines; i++)
            {
                int c = nodeStart + i;
                int srcCard = _charToCard[i];
                if (srcCard < 0) continue;

                int n = bridge.CopyIncidentEdges(c, _edgeBuf, MaxEdgeQueryPerChar);
                for (int eIdx = 0; eIdx < n && edgeIdx < SocialWebPools.MaxEdgeLines; eIdx++)
                {
                    RelationshipEdge e = _edgeBuf[eIdx];
                    int target = e.TargetId;
                    int tLocal = target - nodeStart;
                    if (tLocal < 0 || tLocal >= totalChars || target == c) continue;
                    int dstCard = _charToCard[tLocal];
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
            switch (profession)
            {
                case 0: return "GRD";
                case 1: return "FRM";
                case 2: return "SMT";
                case 3: return "TRD";
                case 4: return "RLR";
                case 5: return "HLR";
                case 6: return "BKR";
                case 7: return "MNR";
                case 8: return "INN";
                case 9: return "LBR";
                case 10: return "OTL";
                default: return "CIT";
            }
        }
    }
}
