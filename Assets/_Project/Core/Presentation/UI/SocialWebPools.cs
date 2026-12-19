using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation
{
    public enum SocialWebTab : byte
    {
        Graph = 0,
        Clues = 1,
        Rumors = 2,
        BlockedGoals = 3,
        Travel = 4
    }

    /// <summary>
    /// Pre-attached click forwarder used by pooled Social Web buttons to avoid
    /// per-rebuild closure/lambda allocations.
    /// </summary>
    public sealed class SocialWebClickBinder : MonoBehaviour
    {
        public SocialWebController Controller;
        public int TargetCharIdx = -1;
        public SocialWebTab TabTarget;
        public bool IsTabButton;
        public bool IsCloseButton;
        public bool IsFilterButton;
        public bool IsTravelButton;
        public bool IsCourierButton;
        public bool IsNextDestButton;
        public int TargetNodeIdx = -1;

        public void OnClicked()
        {
            if (Controller == null) return;
            if (IsCloseButton)
            {
                Controller.Close();
            }
            else if (IsTabButton)
            {
                Controller.SetTab(TabTarget);
            }
            else if (IsFilterButton)
            {
                Controller.CycleBlockerFilter();
            }
            else if (IsTravelButton && TargetNodeIdx >= 0)
            {
                Controller.TriggerTravel(TargetNodeIdx);
            }
            else if (IsCourierButton && TargetNodeIdx >= 0)
            {
                Controller.TriggerTestCourierRumor(TargetNodeIdx);
            }
            else if (IsNextDestButton)
            {
                Controller.CycleTravelDestination();
            }
            else if (TargetCharIdx >= 0)
            {
                Controller.SelectCharacter(TargetCharIdx);
            }
        }
    }

    /// <summary>
    /// Prewarmed zero-GC uGUI pools for the Investigator Board (Social Web).
    /// Zero Instantiate/Destroy after Awake/Prewarm.
    /// </summary>
    public sealed class SocialWebPools : MonoBehaviour
    {
        public const int MaxNodeCards = 65;
        public const int MaxEdgeLines = 128;
        public const int MaxClueRows = 16;
        public const int MaxRumorRows = 16;
        public const int MaxBlockedGoalRows = 16;

        public sealed class NodeCardEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Bg;
            public Button Button;
            public Text Label;
            public SocialWebClickBinder Binder;
            public int CharIdx;
        }

        public sealed class EdgeLineEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Line;
            public int SourceIdx;
            public int TargetIdx;
        }

        public sealed class RowEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Bg;
            public Button Button;
            public Text Label;
            public SocialWebClickBinder Binder;
            public int CharIdx;
        }

        public readonly NodeCardEntry[] Nodes = new NodeCardEntry[MaxNodeCards];
        public readonly EdgeLineEntry[] Edges = new EdgeLineEntry[MaxEdgeLines];
        public readonly RowEntry[] ClueRows = new RowEntry[MaxClueRows];
        public readonly RowEntry[] RumorRows = new RowEntry[MaxRumorRows];
        public readonly RowEntry[] BlockedGoalRows = new RowEntry[MaxBlockedGoalRows];

        private bool _prewarmed;
        private Font _uiFont;

        public bool IsPrewarmed
        {
            get { return _prewarmed; }
        }

        public int PrewarmedNodeCount { get; private set; }
        public int PrewarmedEdgeCount { get; private set; }
        public int PrewarmedClueRowCount { get; private set; }
        public int PrewarmedRumorRowCount { get; private set; }
        public int PrewarmedBlockedGoalRowCount { get; private set; }

        public Font UiFont
        {
            get
            {
                if (_uiFont == null)
                {
                    _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return _uiFont;
            }
        }

        public void Prewarm(
            SocialWebController controller,
            RectTransform edgeLayer,
            RectTransform nodeLayer,
            RectTransform clueLayer,
            RectTransform rumorLayer,
            RectTransform blockedGoalLayer)
        {
            if (_prewarmed)
            {
                return;
            }

            Font font = UiFont;

            if (edgeLayer != null)
            {
                for (int i = 0; i < MaxEdgeLines; i++)
                {
                    GameObject go = new GameObject("Edge_" + i);
                    go.transform.SetParent(edgeLayer, false);
                    RectTransform rt = go.AddComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.sizeDelta = new Vector2(10f, 2f);

                    Image img = go.AddComponent<Image>();
                    img.raycastTarget = false;
                    img.color = new Color(0.5f, 0.5f, 0.5f, 0.45f);

                    go.SetActive(false);
                    Edges[i] = new EdgeLineEntry
                    {
                        Root = go,
                        Rect = rt,
                        Line = img,
                        SourceIdx = -1,
                        TargetIdx = -1
                    };
                }
                PrewarmedEdgeCount = MaxEdgeLines;
            }

            if (nodeLayer != null)
            {
                for (int i = 0; i < MaxNodeCards; i++)
                {
                    GameObject go = new GameObject("Node_" + i);
                    go.transform.SetParent(nodeLayer, false);
                    RectTransform rt = go.AddComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(54f, 28f);

                    Image bg = go.AddComponent<Image>();
                    bg.color = new Color(0.16f, 0.21f, 0.28f, 0.95f);

                    Button btn = go.AddComponent<Button>();
                    btn.targetGraphic = bg;

                    SocialWebClickBinder binder = go.AddComponent<SocialWebClickBinder>();
                    binder.Controller = controller;
                    btn.onClick.AddListener(binder.OnClicked);

                    GameObject textGo = new GameObject("Label");
                    textGo.transform.SetParent(go.transform, false);
                    RectTransform trt = textGo.AddComponent<RectTransform>();
                    trt.anchorMin = Vector2.zero;
                    trt.anchorMax = Vector2.one;
                    trt.offsetMin = new Vector2(2f, 1f);
                    trt.offsetMax = new Vector2(-2f, -1f);

                    Text label = textGo.AddComponent<Text>();
                    label.font = font;
                    label.fontSize = 10;
                    label.color = new Color(0.95f, 0.97f, 1f, 1f);
                    label.alignment = TextAnchor.MiddleCenter;
                    label.horizontalOverflow = HorizontalWrapMode.Overflow;
                    label.verticalOverflow = VerticalWrapMode.Overflow;
                    label.raycastTarget = false;

                    go.SetActive(false);
                    Nodes[i] = new NodeCardEntry
                    {
                        Root = go,
                        Rect = rt,
                        Bg = bg,
                        Button = btn,
                        Label = label,
                        Binder = binder,
                        CharIdx = -1
                    };
                }
                PrewarmedNodeCount = MaxNodeCards;
            }

            if (clueLayer != null)
            {
                PrewarmRowPool(controller, clueLayer, ClueRows, MaxClueRows, "ClueRow_", font, 28f);
                PrewarmedClueRowCount = MaxClueRows;
            }

            if (rumorLayer != null)
            {
                PrewarmRowPool(controller, rumorLayer, RumorRows, MaxRumorRows, "RumorRow_", font, 34f);
                PrewarmedRumorRowCount = MaxRumorRows;
            }

            if (blockedGoalLayer != null)
            {
                PrewarmRowPool(controller, blockedGoalLayer, BlockedGoalRows, MaxBlockedGoalRows, "GoalRow_", font, 28f);
                PrewarmedBlockedGoalRowCount = MaxBlockedGoalRows;
            }

            _prewarmed = true;
        }

        private static void PrewarmRowPool(
            SocialWebController controller,
            RectTransform parent,
            RowEntry[] target,
            int count,
            string prefix,
            Font font,
            float rowHeight)
        {
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject(prefix + i);
                go.transform.SetParent(parent, false);
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -i * (rowHeight + 2f));
                rt.sizeDelta = new Vector2(0f, rowHeight);

                Image bg = go.AddComponent<Image>();
                bg.color = new Color(0.11f, 0.14f, 0.19f, 0.90f);

                Button btn = go.AddComponent<Button>();
                btn.targetGraphic = bg;

                SocialWebClickBinder binder = go.AddComponent<SocialWebClickBinder>();
                binder.Controller = controller;
                btn.onClick.AddListener(binder.OnClicked);

                GameObject textGo = new GameObject("Text");
                textGo.transform.SetParent(go.transform, false);
                RectTransform trt = textGo.AddComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(6f, 2f);
                trt.offsetMax = new Vector2(-6f, -2f);

                Text label = textGo.AddComponent<Text>();
                label.font = font;
                label.fontSize = 11;
                label.color = new Color(0.92f, 0.95f, 0.98f, 1f);
                label.alignment = TextAnchor.MiddleLeft;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.raycastTarget = false;

                go.SetActive(false);
                target[i] = new RowEntry
                {
                    Root = go,
                    Rect = rt,
                    Bg = bg,
                    Button = btn,
                    Label = label,
                    Binder = binder,
                    CharIdx = -1
                };
            }
        }

        public void HideAllNodesAndEdges()
        {
            for (int i = 0; i < MaxNodeCards; i++)
            {
                if (Nodes[i] != null && Nodes[i].Root != null)
                {
                    Nodes[i].Root.SetActive(false);
                }
            }
            for (int i = 0; i < MaxEdgeLines; i++)
            {
                if (Edges[i] != null && Edges[i].Root != null)
                {
                    Edges[i].Root.SetActive(false);
                }
            }
        }

        public static void HideRows(RowEntry[] rows)
        {
            if (rows == null) return;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] != null && rows[i].Root != null)
                {
                    rows[i].Root.SetActive(false);
                }
            }
        }
    }
}
