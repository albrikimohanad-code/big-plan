using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation
{
    /// <summary>
    /// Stub UI_Investigation overlay toggled by J (open/close) or Esc (close).
    /// Zero per-frame GC allocations; refreshes UI Text only on open or new intel events.
    /// </summary>
    public sealed class InvestigationOverlayStub : MonoBehaviour
    {
        public const int MaxIntelEntries = 16;

        public struct IntelEntry
        {
            public int ActorCharIdx;
            public int TargetCharIdx;
            public long SimTick;
            public Vector3 WorldPos;
        }

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public InputRouter Input;
        public GameObject OverlayRoot;
        public Text SummaryText;

        private readonly IntelEntry[] _intelRing = new IntelEntry[MaxIntelEntries];
        private int _intelHead;
        private int _intelCount;
        private int _totalIntelCaptured;
        private int _totalWitnessReports;
        private bool _isOpen;
        private bool _dirtyText = true;
        private InputMode _previousMode = InputMode.GameplayDirect;

        private static readonly System.Text.StringBuilder SharedSb = new System.Text.StringBuilder(512);

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        public int TotalIntelCaptured
        {
            get { return _totalIntelCaptured; }
        }

        public int TotalWitnessReports
        {
            get { return _totalWitnessReports; }
        }

        public int StoredIntelCount
        {
            get { return _intelCount; }
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Input == null) Input = GetComponent<InputRouter>();
            if (Input == null) Input = GetComponentInParent<InputRouter>();

            EnsureOverlayUi();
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
                else if (_isOpen && Input.Mode == InputMode.UiInvestigation && Input.CloseUiPressed)
                {
                    Close();
                }
            }

            if (_isOpen && _dirtyText)
            {
                RefreshText();
            }
        }

        public void Open()
        {
            if (_isOpen) return;
            _isOpen = true;
            if (Input != null)
            {
                _previousMode = Input.Mode == InputMode.UiInvestigation ? InputMode.GameplayDirect : Input.Mode;
                Input.SetMode(InputMode.UiInvestigation);
            }
            _dirtyText = true;
            SetOverlayVisible(true);
            RefreshText();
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

        public void RecordIntel(int actorCharIdx, int targetCharIdx, Vector3 pos, long simTick)
        {
            _intelRing[_intelHead] = new IntelEntry
            {
                ActorCharIdx = actorCharIdx,
                TargetCharIdx = targetCharIdx,
                SimTick = simTick,
                WorldPos = pos
            };
            _intelHead = (_intelHead + 1) % MaxIntelEntries;
            if (_intelCount < MaxIntelEntries) _intelCount++;
            _totalIntelCaptured++;
            _dirtyText = true;
        }

        public void RecordWitnessReport()
        {
            _totalWitnessReports++;
            _dirtyText = true;
        }

        private void SetOverlayVisible(bool visible)
        {
            if (OverlayRoot != null)
            {
                OverlayRoot.SetActive(visible);
            }
        }

        private void RefreshText()
        {
            _dirtyText = false;
            if (SummaryText == null) return;

            SharedSb.Length = 0;
            SharedSb.Append("INVESTIGATION LEDGER (PHASE 2 STUB)\n");
            SharedSb.Append("Mode: UI_Investigation  |  [J / Esc] Close\n");
            SharedSb.Append("----------------------------------------\n");
            if (Bridge != null && Bridge.IsInitialized)
            {
                SharedSb.Append("Sim Tick: ");
                SharedSb.Append(Bridge.Clock.Tick);
                SharedSb.Append("  |  TimeScale: ");
                SharedSb.Append(Bridge.TimeScale.ToString("0.00"));
                SharedSb.Append('\n');
            }
            SharedSb.Append("Intel Captured: ");
            SharedSb.Append(_totalIntelCaptured);
            SharedSb.Append("  |  Witness Reports: ");
            SharedSb.Append(_totalWitnessReports);
            SharedSb.Append("\n\nRecent Intel Entries:\n");

            if (_intelCount == 0)
            {
                SharedSb.Append("  (none yet — use Eavesdrop near a conversing pair)\n");
            }
            else
            {
                int start = _intelHead - _intelCount;
                if (start < 0) start += MaxIntelEntries;
                for (int i = 0; i < _intelCount; i++)
                {
                    IntelEntry e = _intelRing[(start + i) % MaxIntelEntries];
                    SharedSb.Append("  #");
                    SharedSb.Append(i + 1);
                    SharedSb.Append("  actor=");
                    SharedSb.Append(e.ActorCharIdx);
                    SharedSb.Append(" target=");
                    SharedSb.Append(e.TargetCharIdx);
                    SharedSb.Append(" tick=");
                    SharedSb.Append(e.SimTick);
                    SharedSb.Append('\n');
                }
            }

            SummaryText.text = SharedSb.ToString();
        }

        private void EnsureOverlayUi()
        {
            if (OverlayRoot != null && SummaryText != null) return;

            Canvas canvas = GetComponentInChildren<Canvas>(true);
            if (canvas == null)
            {
                GameObject canvasGo = new GameObject("InvestigationCanvas");
                canvasGo.transform.SetParent(transform, false);
                canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 50;
                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 720f);
                canvasGo.AddComponent<GraphicRaycaster>();
            }

            if (OverlayRoot == null)
            {
                GameObject panelGo = new GameObject("InvestigationPanel");
                panelGo.transform.SetParent(canvas.transform, false);
                Image bg = panelGo.AddComponent<Image>();
                bg.color = new Color(0.06f, 0.08f, 0.12f, 0.90f);

                RectTransform prt = panelGo.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.18f, 0.16f);
                prt.anchorMax = new Vector2(0.82f, 0.84f);
                prt.offsetMin = Vector2.zero;
                prt.offsetMax = Vector2.zero;

                OverlayRoot = panelGo;
            }

            if (SummaryText == null)
            {
                GameObject textGo = new GameObject("SummaryText");
                textGo.transform.SetParent(OverlayRoot.transform, false);
                Text txt = textGo.AddComponent<Text>();
                txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                txt.fontSize = 18;
                txt.color = new Color(0.92f, 0.94f, 0.96f, 1f);
                txt.alignment = TextAnchor.UpperLeft;
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                txt.verticalOverflow = VerticalWrapMode.Truncate;

                RectTransform trt = textGo.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.05f, 0.05f);
                trt.anchorMax = new Vector2(0.95f, 0.95f);
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;

                SummaryText = txt;
            }
        }
    }
}
