using Core.Data;
using Core.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Core.Presentation
{
    /// <summary>
    /// Minimal, zero-bloat greybox Objective Card & Ending/Defeat overlay driving the complete
    /// 6-chapter Rule-of-Three campaign loop, Rest controls, 4 Victory Endings, and Strategic Defeat.
    /// Zero per-frame GC (rebuilds text only when values change).
    /// </summary>
    public sealed class CampaignHudOverlay : MonoBehaviour
    {
        public SimBridge Bridge;
        public ChapterTracker Chapters;
        public CampaignGameLoop Loop;
        public UniversalActionExecutor ActionExecutor;

        private Canvas _canvas;
        private GameObject _cardRoot;
        private Text _cardTitle;
        private Text _cardBody;
        private Button _btnAdvance;
        private Button _btnRest2h;
        private Button _btnRestDawn;
        private GameObject _endingsRow;

        private GameObject _overlayRoot;
        private Text _overlayTitle;
        private Text _overlayBody;

        private int _lastCh = -1;
        private int _lastClueMask = -1;
        private int _lastRoleHolder = -2;
        private string _lastRoleZone = string.Empty;
        private bool _lastReplaced;
        private int _lastDay = -1;
        private bool _lastOverlayVisible;
        private CampaignEnding _lastEnding;
        private bool _cardVisible = true;
        private Font _font;

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Chapters == null) Chapters = GetComponent<ChapterTracker>();
            if (Chapters == null) Chapters = GetComponentInParent<ChapterTracker>();
            if (Chapters == null) Chapters = FindSingle<ChapterTracker>();

            if (Loop == null) Loop = GetComponent<CampaignGameLoop>();
            if (Loop == null) Loop = GetComponentInParent<CampaignGameLoop>();
            if (Loop == null) Loop = FindSingle<CampaignGameLoop>();

            if (ActionExecutor == null) ActionExecutor = GetComponent<UniversalActionExecutor>();
            if (ActionExecutor == null) ActionExecutor = GetComponentInParent<UniversalActionExecutor>();

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private static T FindSingle<T>() where T : Component
        {
            T[] all = FindObjectsByType<T>(FindObjectsInactive.Exclude);
            return (all != null && all.Length > 0) ? all[0] : null;
        }

        private void Start()
        {
            BuildUi();
            RefreshUi(true);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.oKey.wasPressedThisFrame)
            {
                _cardVisible = !_cardVisible;
                if (_cardRoot != null) _cardRoot.SetActive(_cardVisible);
            }

            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized) return;
            if (Chapters == null) Chapters = FindSingle<ChapterTracker>();
            if (Loop == null) Loop = FindSingle<CampaignGameLoop>();

            RefreshUi(false);
        }

        private void RefreshUi(bool force)
        {
            if (Chapters == null || Loop == null || Bridge == null) return;

            Chapters.ExportState(out int ch, out int clueMask);
            int role = Loop.CurrentRoleHolderCharIdx;
            string roleZone = Loop.CurrentRoleHolderZoneName;
            bool repl = Loop.RoleHolderWasReplaced;
            int day = Bridge.DayNumber;
            bool ov = Loop.IsEndingOverlayVisible;
            CampaignEnding end = Loop.ActiveEnding;

            if (!force && ch == _lastCh && clueMask == _lastClueMask && role == _lastRoleHolder
                && roleZone == _lastRoleZone && repl == _lastReplaced && day == _lastDay && ov == _lastOverlayVisible && end == _lastEnding)
            {
                return;
            }

            _lastCh = ch;
            _lastClueMask = clueMask;
            _lastRoleHolder = role;
            _lastRoleZone = roleZone;
            _lastReplaced = repl;
            _lastDay = day;
            _lastOverlayVisible = ov;
            _lastEnding = end;

            StoryChapterDef def = Chapters.GetActiveChapterDef();
            byte chMask = (byte)((clueMask >> (ch * 4)) & 0x7);
            bool pAlive = (chMask & (1 << (int)ClueAccessPath.PersonAlive)) != 0;
            bool pBody = (chMask & (1 << (int)ClueAccessPath.BodyOrHome)) != 0;
            bool pBlack = (chMask & (1 << (int)ClueAccessPath.AllyOrBlackMarket)) != 0;
            bool unlocked = chMask != 0;

            if (_cardTitle != null)
            {
                _cardTitle.text = "CH." + (ch + 1) + "/6: " + def.Title + "  [O]";
            }

            if (_cardBody != null)
            {
                string roleStr = role >= 0 ? ("#" + role + " @ " + roleZone + (repl ? " (HEIR)" : "")) : "None";
                _cardBody.text =
                    "Target (GOLD diamond): " + roleStr + "\n" +
                    "Clues (any 1 of 3 advances):\n" +
                    (pAlive ? "[X] " : "[ ] ") + "Talk/Bribe Target (20g/Trust)\n" +
                    (pBody ? "[X] " : "[ ] ") + "Clue Chest / Body\n" +
                    (pBlack ? "[X] " : "[ ] ") + "Black Market\n" +
                    "Props: Gold=Chest  Purple=Well  Green=Hide";
            }

            bool isFinal = ch >= StoryChapterCatalog.ChapterCount - 1;
            if (_btnAdvance != null)
            {
                _btnAdvance.gameObject.SetActive(!isFinal);
                _btnAdvance.interactable = unlocked;
            }
            if (_endingsRow != null)
            {
                _endingsRow.SetActive(isFinal && unlocked);
            }

            if (_overlayRoot != null)
            {
                _overlayRoot.SetActive(ov);
                if (ov)
                {
                    _overlayTitle.text = CampaignGameLoop.GetEndingDisplayName(end);
                    float avgStab = Loop.ComputeAverageStability();
                    int chrCount = (Bridge.World != null && Bridge.World.Chronicle != null) ? Bridge.World.Chronicle.Count : 0;
                    _overlayBody.text = CampaignGameLoop.GetEndingSummary(end) +
                        "\n\nDay " + Bridge.DayNumber +
                        "  |  Avg Stability: " + Mathf.RoundToInt(avgStab) + "%" +
                        "  |  Chronicle Events: " + chrCount +
                        "\nClues Unlocked: " + Chapters.UnlockedClueCount + "/6";
                }
            }
        }

        private void BuildUi()
        {
            GameObject go = new GameObject("CampaignHudCanvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 15;
            go.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            go.AddComponent<GraphicRaycaster>();

            // Compact Top-Right Objective Card
            _cardRoot = CreatePanel(go.transform, "ObjectiveCard", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(268f, 206f), new Color(0.06f, 0.08f, 0.11f, 0.84f));
            _cardTitle = CreateText(_cardRoot.transform, "Title", new Vector2(10f, -8f), new Vector2(248f, 22f), 13, FontStyle.Bold, new Color(0.95f, 0.85f, 0.45f, 1f), TextAnchor.MiddleLeft);
            _cardBody = CreateText(_cardRoot.transform, "Body", new Vector2(10f, -32f), new Vector2(248f, 92f), 11, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);

            _btnAdvance = CreateButton(_cardRoot.transform, "BtnAdvance", "ADVANCE CHAPTER", new Vector2(10f, -128f), new Vector2(248f, 24f), new Color(0.18f, 0.50f, 0.30f, 1f), () => { if (Loop != null) Loop.TryAdvanceChapter(); });
            _btnRest2h = CreateButton(_cardRoot.transform, "BtnRest2h", "REST +2H", new Vector2(10f, -158f), new Vector2(120f, 24f), new Color(0.22f, 0.32f, 0.48f, 1f), () =>
            {
                if (Bridge != null && Bridge.IsInitialized) SimCommands.Rest(Bridge.Scheduler, 120);
            });
            _btnRestDawn = CreateButton(_cardRoot.transform, "BtnDawn", "TO 06:00", new Vector2(138f, -158f), new Vector2(120f, 24f), new Color(0.45f, 0.36f, 0.18f, 1f), () =>
            {
                if (Bridge != null && Bridge.IsInitialized) Bridge.RestToMorning();
            });

            // 4 Ending buttons (only shown on Chapter 6 when clue unlocked)
            _endingsRow = new GameObject("EndingsRow");
            _endingsRow.transform.SetParent(_cardRoot.transform, false);
            RectTransform ert = _endingsRow.AddComponent<RectTransform>();
            ert.anchorMin = new Vector2(0f, 1f);
            ert.anchorMax = new Vector2(0f, 1f);
            ert.pivot = new Vector2(0f, 1f);
            ert.anchoredPosition = new Vector2(10f, -126f);
            ert.sizeDelta = new Vector2(248f, 28f);
            CreateButton(_endingsRow.transform, "EndLib", "LIB", new Vector2(0f, 0f), new Vector2(58f, 24f), new Color(0.16f, 0.52f, 0.32f, 1f), () => Loop?.TriggerEnding(CampaignEnding.Liberation));
            CreateButton(_endingsRow.transform, "EndBit", "BITR", new Vector2(63f, 0f), new Vector2(58f, 24f), new Color(0.42f, 0.38f, 0.20f, 1f), () => Loop?.TriggerEnding(CampaignEnding.BitterVictory));
            CreateButton(_endingsRow.transform, "EndShd", "SHDW", new Vector2(126f, 0f), new Vector2(58f, 24f), new Color(0.36f, 0.20f, 0.48f, 1f), () => Loop?.TriggerEnding(CampaignEnding.ShadowLord));
            CreateButton(_endingsRow.transform, "EndDeal", "DEAL", new Vector2(189f, 0f), new Vector2(58f, 24f), new Color(0.22f, 0.34f, 0.52f, 1f), () => Loop?.TriggerEnding(CampaignEnding.TheDeal));
            _endingsRow.SetActive(false);

            // Ending / Strategic Defeat Overlay
            _overlayRoot = CreatePanel(go.transform, "EndingOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 250f), new Color(0.04f, 0.05f, 0.08f, 0.94f));
            _overlayTitle = CreateText(_overlayRoot.transform, "OverTitle", new Vector2(20f, -18f), new Vector2(420f, 34f), 19, FontStyle.Bold, new Color(0.98f, 0.86f, 0.45f, 1f), TextAnchor.MiddleCenter);
            _overlayBody = CreateText(_overlayRoot.transform, "OverBody", new Vector2(24f, -62f), new Vector2(412f, 118f), 13, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            CreateButton(_overlayRoot.transform, "BtnReplay", "PLAY AGAIN", new Vector2(70f, -196f), new Vector2(150f, 32f), new Color(0.18f, 0.52f, 0.32f, 1f), () => Loop?.RestartCampaign());
            CreateButton(_overlayRoot.transform, "BtnRoam", "FREE ROAM", new Vector2(240f, -196f), new Vector2(150f, 32f), new Color(0.26f, 0.34f, 0.48f, 1f), () => Loop?.DismissOverlayForFreeRoam());
            _overlayRoot.SetActive(false);
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color bg)
        {
            GameObject p = new GameObject(name);
            p.transform.SetParent(parent, false);
            RectTransform rt = p.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            p.AddComponent<Image>().color = bg;
            return p;
        }

        private Text CreateText(Transform parent, string name, Vector2 pos, Vector2 size, int fontSize, FontStyle style, Color col, TextAnchor align)
        {
            GameObject tGo = new GameObject(name);
            tGo.transform.SetParent(parent, false);
            RectTransform rt = tGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = tGo.AddComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            GameObject bGo = new GameObject(name);
            bGo.transform.SetParent(parent, false);
            RectTransform rt = bGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            bGo.AddComponent<Image>().color = bg;
            Button btn = bGo.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            Text txt = CreateText(bGo.transform, "Lbl", Vector2.zero, size, 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            txt.text = label;
            return btn;
        }
    }
}
