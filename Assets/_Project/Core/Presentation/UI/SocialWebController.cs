using Core.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Core.Presentation
{
    /// <summary>
    /// Investigator Board (Social Web UI) controller for Phase 3.
    /// Bound to InputRouter's UI_Investigation Action Map (J toggles, Esc closes).
    /// Strictly read-only against SimBridge; zero runtime Instantiate/Destroy after Awake;
    /// zero per-frame GC in Update.
    /// </summary>
    public sealed class SocialWebController : MonoBehaviour
    {
        private const int EventPollBatch = 16;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public InputRouter Input;
        public SocialWebPools Pools;
        public SocialWebGraphView GraphView;
        public SocialWebInspectorPanel InspectorPanel;
        public TravelController Travel;
        public ChapterTracker Chapters;

        [Header("UI Root")]
        public GameObject OverlayRoot;

        private RectTransform _graphArea;
        private RectTransform _edgeLayer;
        private RectTransform _nodeLayer;
        private RectTransform _clueLayer;
        private RectTransform _rumorLayer;
        private RectTransform _blockedGoalLayer;
        private RectTransform _travelLayer;
        private Text _travelInfoText;
        private Text _travelBtnText;
        private SocialWebClickBinder _travelBtnBinder;
        private SocialWebClickBinder _courierBtnBinder;
        private int _selectedTravelDest = 1;
        private Text _inspectorText;
        private Text _listHeaderText;
        private GameObject _filterButtonGo;

        private readonly PresentationEvent[] _eventBuf = new PresentationEvent[EventPollBatch];
        private int _lastBusTotal;
        private bool _isOpen;
        private bool _dirty = true;
        private int _selectedCharIdx = -1;
        private SocialWebTab _activeTab = SocialWebTab.Graph;
        private BlockerType _blockerFilter = BlockerType.None;
        private InputMode _previousMode = InputMode.GameplayDirect;
        private int _totalIntelCaptured;
        private int _totalWitnessReports;

        public bool IsOpen { get { return _isOpen; } }
        public int SelectedCharIdx { get { return _selectedCharIdx; } }
        public SocialWebTab ActiveTab { get { return _activeTab; } }
        public BlockerType BlockerFilter { get { return _blockerFilter; } }
        public int TotalIntelCaptured { get { return _totalIntelCaptured; } }
        public int TotalWitnessReports { get { return _totalWitnessReports; } }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Input == null) Input = GetComponent<InputRouter>();
            if (Input == null) Input = GetComponentInParent<InputRouter>();

            if (Pools == null) Pools = GetComponent<SocialWebPools>();
            if (Pools == null) Pools = gameObject.AddComponent<SocialWebPools>();

            if (GraphView == null) GraphView = GetComponent<SocialWebGraphView>();
            if (GraphView == null) GraphView = gameObject.AddComponent<SocialWebGraphView>();

            if (InspectorPanel == null) InspectorPanel = GetComponent<SocialWebInspectorPanel>();
            if (InspectorPanel == null) InspectorPanel = gameObject.AddComponent<SocialWebInspectorPanel>();

            if (Travel == null) Travel = GetComponent<TravelController>();
            if (Travel == null) Travel = GetComponentInParent<TravelController>();
            if (Travel == null) Travel = gameObject.AddComponent<TravelController>();

            if (Chapters == null) Chapters = GetComponent<ChapterTracker>();
            if (Chapters == null) Chapters = GetComponentInParent<ChapterTracker>();
            if (Chapters == null) Chapters = gameObject.AddComponent<ChapterTracker>();

            EnsureUiHierarchy();
            Pools.Prewarm(this, _edgeLayer, _nodeLayer, _clueLayer, _rumorLayer, _blockedGoalLayer);

            if (Bridge != null && Bridge.Bus != null)
            {
                _lastBusTotal = Bridge.Bus.TotalPublished;
            }

            SetOverlayVisible(false);
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Input != null)
            {
                if (!_isOpen && Input.Mode == InputMode.GameplayDirect && Input.ToggleInvestigationPressed)
                {
                    Open();
                }
                else if (_isOpen && Input.Mode == InputMode.UiInvestigation && (Input.CloseUiPressed || Input.UiCancelPressed))
                {
                    Close();
                }
            }

            PollPresentationEvents();

            if (_isOpen && _dirty)
            {
                RebuildActiveView();
            }
        }

        private void PollPresentationEvents()
        {
            if (Bridge == null || Bridge.Bus == null) return;
            int total = Bridge.Bus.TotalPublished;
            if (total == _lastBusTotal) return;

            int delta = total - _lastBusTotal;
            if (delta > EventPollBatch) delta = EventPollBatch;
            _lastBusTotal = total;

            int n = Bridge.Bus.CopyRecent(_eventBuf, delta);
            for (int i = 0; i < n; i++)
            {
                PresentationEventKind kind = _eventBuf[i].Kind;
                if (kind == PresentationEventKind.IntelCaptured)
                {
                    _totalIntelCaptured++;
                    _dirty = true;
                }
                else if (kind == PresentationEventKind.WitnessReported)
                {
                    _totalWitnessReports++;
                    _dirty = true;
                }
                else if (kind == PresentationEventKind.DefeatJumpCompleted
                    || kind == PresentationEventKind.LoadCompleted
                    || kind == PresentationEventKind.BreachAdapted
                    || kind == PresentationEventKind.TravelCompleted
                    || kind == PresentationEventKind.CourierRumorDispatched)
                {
                    _dirty = true;
                }
            }
        }

        public void Open()
        {
            if (_isOpen) return;
            EnsureUiEventSystem();
            _isOpen = true;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            if (Input != null)
            {
                _previousMode = Input.Mode == InputMode.UiInvestigation ? InputMode.GameplayDirect : Input.Mode;
                Input.SetMode(InputMode.UiInvestigation);
            }
            if (_selectedCharIdx < 0 && Bridge != null && Bridge.CharacterCount > 0)
            {
                _selectedCharIdx = 0;
            }
            _dirty = true;
            SetOverlayVisible(true);
            RebuildActiveView();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            SetOverlayVisible(false);
            if (Input != null)
            {
                Input.SetMode(_previousMode == InputMode.TacticalPlanning ? InputMode.TacticalPlanning : InputMode.GameplayDirect);
            }
        }

        public void Toggle()
        {
            if (_isOpen) Close();
            else Open();
        }

        public void SetTab(SocialWebTab tab)
        {
            if (_activeTab == tab && !_dirty) return;
            _activeTab = tab;
            _dirty = true;
            if (_isOpen)
            {
                RebuildActiveView();
            }
        }

        public void SelectCharacter(int charIdx)
        {
            _selectedCharIdx = charIdx;
            _dirty = true;
            if (_isOpen)
            {
                RebuildActiveView();
            }
        }

        public void CycleBlockerFilter()
        {
            int next = ((int)_blockerFilter + 1) % 6;
            _blockerFilter = (BlockerType)next;
            _dirty = true;
            if (_isOpen)
            {
                RebuildActiveView();
            }
        }

        public void RecordIntel(int actorCharIdx, int targetCharIdx, Vector3 pos, long simTick)
        {
            _totalIntelCaptured++;
            if (targetCharIdx >= 0) _selectedCharIdx = targetCharIdx;
            _dirty = true;
        }

        public void RecordWitnessReport()
        {
            _totalWitnessReports++;
            _dirty = true;
        }

        public void TriggerTravel(int targetNodeIdx)
        {
            if (Travel != null)
            {
                Travel.RequestTravel(targetNodeIdx);
            }
            else if (Bridge != null)
            {
                Bridge.CommandTravel(targetNodeIdx);
            }

            if (Bridge != null)
            {
                Bridge.GetNodeCharacterRange(Bridge.ActiveNodeIndex, out int start, out _);
                _selectedCharIdx = start;
            }
            _dirty = true;
            if (_isOpen)
            {
                RebuildActiveView();
            }
        }

        public void CycleTravelDestination()
        {
            if (Bridge == null || Bridge.NodeCount < 2) return;
            int next = (_selectedTravelDest + 1) % Bridge.NodeCount;
            if (next == Bridge.ActiveNodeIndex)
            {
                next = (next + 1) % Bridge.NodeCount;
            }
            _selectedTravelDest = next;
            _dirty = true;
            if (_isOpen)
            {
                RebuildActiveView();
            }
        }

        public void TriggerTestCourierRumor(int targetNodeIdx)
        {
            if (Travel != null)
            {
                Travel.DispatchTestCrossVillageRumor(targetNodeIdx, true);
            }
            else if (Bridge != null)
            {
                Vec4f delta = new Vec4f(-0.7f, -0.5f, -0.6f, -0.4f);
                Bridge.CommandDispatchCrossVillageRumor(Bridge.ActiveNodeIndex, targetNodeIdx, in delta, 0.9f);
            }
            _dirty = true;
            if (_isOpen)
            {
                RebuildActiveView();
            }
        }

        private void RebuildActiveView()
        {
            _dirty = false;
            if (Pools == null || !Pools.IsPrewarmed) return;

            bool showGraph = (_activeTab == SocialWebTab.Graph);
            bool showClues = (_activeTab == SocialWebTab.Clues);
            bool showRumors = (_activeTab == SocialWebTab.Rumors);
            bool showGoals = (_activeTab == SocialWebTab.BlockedGoals);
            bool showTravel = (_activeTab == SocialWebTab.Travel);

            if (_graphArea != null) _graphArea.gameObject.SetActive(showGraph);
            if (_clueLayer != null) _clueLayer.gameObject.SetActive(showClues);
            if (_rumorLayer != null) _rumorLayer.gameObject.SetActive(showRumors);
            if (_blockedGoalLayer != null) _blockedGoalLayer.gameObject.SetActive(showGoals);
            if (_travelLayer != null) _travelLayer.gameObject.SetActive(showTravel);
            if (_listHeaderText != null) _listHeaderText.gameObject.SetActive(!showGraph);
            if (_filterButtonGo != null) _filterButtonGo.SetActive(showGoals);

            if (showGraph && GraphView != null)
            {
                GraphView.Render(Pools, Bridge, _graphArea, _selectedCharIdx);
            }
            else if (showClues && InspectorPanel != null)
            {
                InspectorPanel.RenderClues(Pools, _listHeaderText, Bridge);
            }
            else if (showRumors && InspectorPanel != null)
            {
                InspectorPanel.RenderRumors(Pools, _listHeaderText, Bridge, _selectedCharIdx);
            }
            else if (showGoals && InspectorPanel != null)
            {
                InspectorPanel.RenderBlockedGoals(Pools, _listHeaderText, Bridge, _blockerFilter, _selectedCharIdx);
            }
            else if (showTravel && InspectorPanel != null)
            {
                int nodes = Bridge != null ? Bridge.NodeCount : 2;
                int active = Bridge != null ? Bridge.ActiveNodeIndex : 0;
                if (_selectedTravelDest < 0 || _selectedTravelDest >= nodes || _selectedTravelDest == active)
                {
                    _selectedTravelDest = (active + 1) % Mathf.Max(1, nodes);
                }
                InspectorPanel.RenderTravelOverview(_travelInfoText, Bridge, _listHeaderText, _selectedTravelDest, Chapters);
                if (_travelBtnBinder != null) _travelBtnBinder.TargetNodeIdx = _selectedTravelDest;
                if (_courierBtnBinder != null) _courierBtnBinder.TargetNodeIdx = _selectedTravelDest;
                if (_travelBtnText != null && Bridge != null)
                {
                    int mins = Bridge.GetTravelMinutes(active, _selectedTravelDest);
                    _travelBtnText.text = "TRAVEL -> NODE #" + _selectedTravelDest + " (" + (mins / 60f).ToString("0.0") + "h)";
                }
            }

            if (InspectorPanel != null)
            {
                InspectorPanel.RenderInspector(_inspectorText, Bridge, _selectedCharIdx, _totalIntelCaptured, _totalWitnessReports);
            }
        }

        private void SetOverlayVisible(bool visible)
        {
            if (OverlayRoot != null)
            {
                OverlayRoot.SetActive(visible);
            }
        }

        /// <summary>
        /// Guarantees a single EventSystem with InputSystemUIInputModule exists so uGUI
        /// buttons and clicks work under Unity Input System (activeInputHandler: 1).
        /// </summary>
        public static void EnsureUiEventSystem()
        {
            EventSystem existing = EventSystem.current;
            if (existing == null)
            {
                existing = FindFirstObjectByType<EventSystem>();
            }

            if (existing == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                existing = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }
            else if (existing.GetComponent<InputSystemUIInputModule>() == null && existing.GetComponent<BaseInputModule>() == null)
            {
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void EnsureUiHierarchy()
        {
            EnsureUiEventSystem();
            if (OverlayRoot != null && _graphArea != null && _inspectorText != null)
            {
                return;
            }

            Font font = Pools.UiFont;

            Canvas canvas = GetComponentInChildren<Canvas>(true);
            if (canvas == null)
            {
                GameObject canvasGo = new GameObject("SocialWebCanvas");
                canvasGo.transform.SetParent(transform, false);
                canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 50;
                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 720f);
                canvasGo.AddComponent<GraphicRaycaster>();
            }

            GameObject rootGo = new GameObject("SocialWebPanel");
            rootGo.transform.SetParent(canvas.transform, false);
            Image bg = rootGo.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.11f, 0.94f);
            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.04f, 0.06f);
            rootRt.anchorMax = new Vector2(0.96f, 0.92f);
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            OverlayRoot = rootGo;

            // Header bar with tab buttons and close button.
            CreateButton(rootGo.transform, "TabGraph", "GRAPH", font, new Vector2(0.01f, 0.91f), new Vector2(0.11f, 0.985f), new Color(0.18f, 0.28f, 0.42f, 1f), true, false, false, SocialWebTab.Graph);
            CreateButton(rootGo.transform, "TabClues", "CLUES", font, new Vector2(0.12f, 0.91f), new Vector2(0.22f, 0.985f), new Color(0.32f, 0.16f, 0.28f, 1f), true, false, false, SocialWebTab.Clues);
            CreateButton(rootGo.transform, "TabRumors", "RUMORS", font, new Vector2(0.23f, 0.91f), new Vector2(0.34f, 0.985f), new Color(0.22f, 0.26f, 0.18f, 1f), true, false, false, SocialWebTab.Rumors);
            CreateButton(rootGo.transform, "TabGoals", "GOALS", font, new Vector2(0.35f, 0.91f), new Vector2(0.46f, 0.985f), new Color(0.34f, 0.24f, 0.14f, 1f), true, false, false, SocialWebTab.BlockedGoals);
            CreateButton(rootGo.transform, "TabTravel", "TRAVEL", font, new Vector2(0.47f, 0.91f), new Vector2(0.60f, 0.985f), new Color(0.16f, 0.34f, 0.34f, 1f), true, false, false, SocialWebTab.Travel);
            _filterButtonGo = CreateButton(rootGo.transform, "FilterBtn", "FILTER", font, new Vector2(0.61f, 0.91f), new Vector2(0.71f, 0.985f), new Color(0.20f, 0.24f, 0.30f, 1f), false, false, true, SocialWebTab.BlockedGoals);
            CreateButton(rootGo.transform, "CloseBtn", "CLOSE [J/Esc]", font, new Vector2(0.84f, 0.91f), new Vector2(0.99f, 0.985f), new Color(0.42f, 0.16f, 0.16f, 1f), false, true, false, SocialWebTab.Graph);

            // Main left content viewport (Graph or Tabbed Lists).
            GameObject graphGo = new GameObject("GraphArea");
            graphGo.transform.SetParent(rootGo.transform, false);
            Image graphBg = graphGo.AddComponent<Image>();
            graphBg.color = new Color(0.03f, 0.04f, 0.07f, 0.90f);
            _graphArea = graphGo.GetComponent<RectTransform>();
            _graphArea.anchorMin = new Vector2(0.01f, 0.03f);
            _graphArea.anchorMax = new Vector2(0.69f, 0.89f);
            _graphArea.offsetMin = Vector2.zero;
            _graphArea.offsetMax = Vector2.zero;

            GameObject edgeGo = new GameObject("EdgeLayer");
            edgeGo.transform.SetParent(graphGo.transform, false);
            _edgeLayer = edgeGo.AddComponent<RectTransform>();
            _edgeLayer.anchorMin = Vector2.zero;
            _edgeLayer.anchorMax = Vector2.one;
            _edgeLayer.offsetMin = Vector2.zero;
            _edgeLayer.offsetMax = Vector2.zero;

            GameObject nodeGo = new GameObject("NodeLayer");
            nodeGo.transform.SetParent(graphGo.transform, false);
            _nodeLayer = nodeGo.AddComponent<RectTransform>();
            _nodeLayer.anchorMin = Vector2.zero;
            _nodeLayer.anchorMax = Vector2.one;
            _nodeLayer.offsetMin = Vector2.zero;
            _nodeLayer.offsetMax = Vector2.zero;

            // List header text for Clues / Rumors / Blocked Goals tabs.
            GameObject listHeaderGo = new GameObject("ListHeader");
            listHeaderGo.transform.SetParent(rootGo.transform, false);
            _listHeaderText = listHeaderGo.AddComponent<Text>();
            _listHeaderText.font = font;
            _listHeaderText.fontSize = 14;
            _listHeaderText.color = new Color(0.95f, 0.86f, 0.56f, 1f);
            _listHeaderText.alignment = TextAnchor.MiddleLeft;
            RectTransform lhrt = listHeaderGo.GetComponent<RectTransform>();
            lhrt.anchorMin = new Vector2(0.02f, 0.83f);
            lhrt.anchorMax = new Vector2(0.68f, 0.89f);
            lhrt.offsetMin = Vector2.zero;
            lhrt.offsetMax = Vector2.zero;

            _clueLayer = CreateListLayer(rootGo.transform, "ClueLayer");
            _rumorLayer = CreateListLayer(rootGo.transform, "RumorLayer");
            _blockedGoalLayer = CreateListLayer(rootGo.transform, "BlockedGoalLayer");
            _travelLayer = CreateListLayer(rootGo.transform, "TravelLayer");

            GameObject trInfoGo = new GameObject("TravelInfoText");
            trInfoGo.transform.SetParent(_travelLayer, false);
            _travelInfoText = trInfoGo.AddComponent<Text>();
            _travelInfoText.font = font;
            _travelInfoText.fontSize = 14;
            _travelInfoText.color = new Color(0.92f, 0.95f, 0.98f, 1f);
            _travelInfoText.alignment = TextAnchor.UpperLeft;
            _travelInfoText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _travelInfoText.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform trInfoRt = trInfoGo.GetComponent<RectTransform>();
            trInfoRt.anchorMin = new Vector2(0.02f, 0.16f);
            trInfoRt.anchorMax = new Vector2(0.98f, 0.96f);
            trInfoRt.offsetMin = Vector2.zero;
            trInfoRt.offsetMax = Vector2.zero;

            GameObject travelBtnGo = CreateButton(_travelLayer, "TravelActionBtn", "TRAVEL -> NODE #1 (3.0h)", font, new Vector2(0.02f, 0.02f), new Vector2(0.42f, 0.12f), new Color(0.16f, 0.44f, 0.40f, 1f), false, false, false, SocialWebTab.Travel);
            _travelBtnBinder = travelBtnGo.GetComponent<SocialWebClickBinder>();
            _travelBtnBinder.IsTravelButton = true;
            _travelBtnBinder.TargetNodeIdx = 1;
            _travelBtnText = travelBtnGo.GetComponentInChildren<Text>();

            GameObject nextDestGo = CreateButton(_travelLayer, "NextDestBtn", "NEXT DEST", font, new Vector2(0.44f, 0.02f), new Vector2(0.64f, 0.12f), new Color(0.24f, 0.30f, 0.42f, 1f), false, false, false, SocialWebTab.Travel);
            nextDestGo.GetComponent<SocialWebClickBinder>().IsNextDestButton = true;

            GameObject courierBtnGo = CreateButton(_travelLayer, "CourierBtn", "SEND RUMOR", font, new Vector2(0.66f, 0.02f), new Vector2(0.98f, 0.12f), new Color(0.46f, 0.24f, 0.30f, 1f), false, false, false, SocialWebTab.Travel);
            _courierBtnBinder = courierBtnGo.GetComponent<SocialWebClickBinder>();
            _courierBtnBinder.IsCourierButton = true;
            _courierBtnBinder.TargetNodeIdx = 1;

            // Right-side clickable inspector summary panel.
            GameObject inspGo = new GameObject("InspectorPanel");
            inspGo.transform.SetParent(rootGo.transform, false);
            Image inspBg = inspGo.AddComponent<Image>();
            inspBg.color = new Color(0.08f, 0.11f, 0.16f, 0.96f);
            RectTransform inspRt = inspGo.GetComponent<RectTransform>();
            inspRt.anchorMin = new Vector2(0.705f, 0.03f);
            inspRt.anchorMax = new Vector2(0.99f, 0.89f);
            inspRt.offsetMin = Vector2.zero;
            inspRt.offsetMax = Vector2.zero;

            GameObject inspTextGo = new GameObject("InspectorText");
            inspTextGo.transform.SetParent(inspGo.transform, false);
            _inspectorText = inspTextGo.AddComponent<Text>();
            _inspectorText.font = font;
            _inspectorText.fontSize = 13;
            _inspectorText.color = new Color(0.92f, 0.95f, 0.98f, 1f);
            _inspectorText.alignment = TextAnchor.UpperLeft;
            _inspectorText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _inspectorText.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform itrt = inspTextGo.GetComponent<RectTransform>();
            itrt.anchorMin = new Vector2(0.04f, 0.03f);
            itrt.anchorMax = new Vector2(0.96f, 0.97f);
            itrt.offsetMin = Vector2.zero;
            itrt.offsetMax = Vector2.zero;
        }

        private static RectTransform CreateListLayer(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.015f, 0.03f);
            rt.anchorMax = new Vector2(0.685f, 0.82f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.SetActive(false);
            return rt;
        }

        private GameObject CreateButton(
            Transform parent,
            string name,
            string label,
            Font font,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Color color,
            bool isTab,
            bool isClose,
            bool isFilter,
            SocialWebTab tabTarget)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image bg = go.AddComponent<Image>();
            bg.color = color;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;

            SocialWebClickBinder binder = go.AddComponent<SocialWebClickBinder>();
            binder.Controller = this;
            binder.IsTabButton = isTab;
            binder.IsCloseButton = isClose;
            binder.IsFilterButton = isFilter;
            binder.TabTarget = tabTarget;
            btn.onClick.AddListener(binder.OnClicked);

            GameObject txtGo = new GameObject("Text");
            txtGo.transform.SetParent(go.transform, false);
            Text txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 12;
            txt.color = new Color(0.95f, 0.97f, 1f, 1f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
            txt.raycastTarget = false;
            RectTransform trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            return go;
        }
    }
}
