using Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation
{
    /// <summary>
    /// Minimal greybox HUD displaying input mode, SimBridge.TimeScale, party/bleedout status,
    /// active universal action, guard alert counts, and TacticalModifiers preview reasons.
    /// Zero per-frame allocations (dirty-checked StringBuilder updated at most 4 Hz).
    /// </summary>
    public sealed class GreyboxHud : MonoBehaviour
    {
        private const float RefreshIntervalSec = 0.25f;
        private const float ToastDurationSec = 4.0f;
        private const int EventPollBatch = 16;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public InputRouter Input;
        public PlayerMotor Motor;
        public PartyController Party;
        public UniversalActionExecutor ActionExecutor;
        public TacticalPlanner Planner;
        public SoundField Sound;
        public SaveLoadController SaveLoad;
        public VillageLifePresenter VillageLife;
        public ChapterTracker Chapters;
        public Text HudText;
        public Text StatusBannerText;
        public Button SaveButton;
        public Button LoadButton;
        public Button SpeedButton;
        private Text _speedButtonText;

        private readonly System.Text.StringBuilder _sb = new System.Text.StringBuilder(512);
        private float _refreshTimer;

        // Cached dirty keys to skip string rebuilds when nothing changed.
        private InputMode _lastMode;
        private int _lastTimePct = -1;
        private int _lastSlot = -1;
        private UniversalActionId _lastAction;
        private int _lastGuardStateMask = -1;
        private bool _lastCrouch;
        private bool _lastShadow;
        private bool _lastCrowd;
        private bool _lastDrag;
        private bool _lastPlanning;
        private int _lastDownedMask = -1;
        private int _lastBleedSec = -1;
        private int _lastOrderMask = -1;
        private bool _lastInJump;
        private bool _lastSaveBusy;
        private int _lastDayNumber = -1;
        private int _lastMinuteOfDay = -1;
        private int _lastMovingCivs = -1;
        private int _lastActiveCivs = -1;
        private int _lastSpeedMulInt = -1;
        private int _lastActiveNode = -1;
        private int _lastChapterIdx = -1;
        private bool _lastClueUnlocked;
        private int _lastStabilityPct = -1;
        private bool _lastInVacuum;
        private SpecialistSkillId _lastSkillId;
        private string _lastHostilityLabel = string.Empty;

        private readonly PresentationEvent[] _eventBuf = new PresentationEvent[EventPollBatch];
        private int _lastBusTotal;
        private string _toastMessage = string.Empty;
        private float _toastTimer;
        private string _lastBannerText;

        private static readonly string[] ActionLabels = new string[UniversalActionExecutor.ActionCount]
        {
            "Pebble / Whistle",
            "Toggle Lantern",
            "Drag & Hide Body",
            "Bind & Gag",
            "Simple Takedown",
            "Shadow / Crowd Blend",
            "Eavesdrop",
            "Verbal Distract (3s)",
            "First-Aid Bandage"
        };

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Input == null) Input = GetComponent<InputRouter>();
            if (Input == null) Input = GetComponentInParent<InputRouter>();

            if (Motor == null) Motor = GetComponent<PlayerMotor>();
            if (Motor == null) Motor = GetComponentInParent<PlayerMotor>();

            if (Party == null) Party = GetComponent<PartyController>();
            if (Party == null) Party = GetComponentInParent<PartyController>();

            if (ActionExecutor == null) ActionExecutor = GetComponent<UniversalActionExecutor>();
            if (ActionExecutor == null) ActionExecutor = GetComponentInParent<UniversalActionExecutor>();

            if (Planner == null) Planner = GetComponent<TacticalPlanner>();
            if (Planner == null) Planner = GetComponentInParent<TacticalPlanner>();

            if (Sound == null) Sound = GetComponent<SoundField>();
            if (Sound == null) Sound = GetComponentInParent<SoundField>();
            if (Sound == null) Sound = SoundField.Instance;

            if (SaveLoad == null) SaveLoad = GetComponent<SaveLoadController>();
            if (SaveLoad == null) SaveLoad = GetComponentInParent<SaveLoadController>();

            if (VillageLife == null) VillageLife = GetComponent<VillageLifePresenter>();
            if (VillageLife == null) VillageLife = GetComponentInParent<VillageLifePresenter>();

            if (Chapters == null) Chapters = GetComponent<ChapterTracker>();
            if (Chapters == null) Chapters = GetComponentInParent<ChapterTracker>();

            if (Bridge != null && Bridge.Bus != null)
            {
                _lastBusTotal = Bridge.Bus.TotalPublished;
            }

            EnsureHudUi();
        }

        private void Update()
        {
            if (HudText == null) return;
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Sound == null) Sound = SoundField.Instance;
            if (VillageLife == null && Bridge != null) VillageLife = Bridge.GetComponent<VillageLifePresenter>();
            if (Chapters == null && Bridge != null) Chapters = Bridge.GetComponent<ChapterTracker>();

            PollPresentationEvents();

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f)
                {
                    _toastTimer = 0f;
                    _toastMessage = string.Empty;
                }
            }

            bool isBusy = SaveLoad != null && SaveLoad.IsBusy;
            if (isBusy != _lastSaveBusy)
            {
                _lastSaveBusy = isBusy;
                if (SaveButton != null) SaveButton.interactable = !isBusy;
                if (LoadButton != null) LoadButton.interactable = !isBusy;
            }

            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0f) return;
            _refreshTimer = RefreshIntervalSec;

            UpdateStatusBanner();

            InputMode mode = Input != null ? Input.Mode : InputMode.GameplayDirect;
            int timePct = Bridge != null ? Mathf.RoundToInt(Bridge.TimeScale * 100f) : 100;
            int activeSlot = Party != null ? Party.ActiveSlot : 0;
            UniversalActionId action = ActionExecutor != null ? ActionExecutor.SelectedAction : UniversalActionId.SimpleTakedown;
            bool crouch = Motor != null && Motor.IsCrouched;
            bool shadow = Motor != null && Motor.IsInShadow;
            bool crowd = Motor != null && Motor.IsCrowdBlended;
            bool drag = Motor != null && Motor.IsDragging;
            bool planning = Planner != null && Planner.IsPlanning;

            int unaware = 0, suspicious = 0, alert = 0, lockdown = 0;
            if (Sound != null)
            {
                int gc = Sound.RegisteredGuardCount;
                for (int i = 0; i < gc; i++)
                {
                    GuardAwarenessController g = Sound.GetGuard(i);
                    if (g == null) continue;
                    switch (g.State)
                    {
                        case GuardAlertState.Unaware: unaware++; break;
                        case GuardAlertState.Suspicious: suspicious++; break;
                        case GuardAlertState.ActiveAlert: alert++; break;
                        case GuardAlertState.Lockdown: lockdown++; break;
                    }
                }
            }
            int guardMask = unaware | (suspicious << 8) | (alert << 16) | (lockdown << 24);

            int downedMask = 0;
            int bleedSec = 0;
            if (Party != null)
            {
                for (int i = 0; i < PartyController.MaxPartySize; i++)
                {
                    if (Party.IsSlotDowned(i))
                    {
                        downedMask |= (1 << i);
                        int sec = Mathf.CeilToInt(Party.GetBleedoutRemaining(i));
                        if (bleedSec == 0 || sec < bleedSec) bleedSec = sec;
                    }
                }
            }

            int orderMask = 0;
            if (Planner != null)
            {
                for (int i = 0; i < TacticalPlanner.MaxPartySlots; i++)
                {
                    ref readonly PlannedOrder o = ref Planner.GetOrder(i);
                    if (o.HasOrder)
                    {
                        orderMask |= (1 << (i * 4)) | (((int)o.Status + 1) << (i * 4 + 1));
                    }
                }
            }

            int dayNum = Bridge != null ? Bridge.DayNumber : 1;
            int minOfDay = Bridge != null ? Bridge.MinuteOfDay : 0;
            int speedMulInt = Bridge != null ? Mathf.RoundToInt(Bridge.DebugTimeMultiplier) : 1;
            int movingCivs = VillageLife != null ? VillageLife.MovingCivilianCount : 0;
            int activeCivs = VillageLife != null ? VillageLife.ActiveCivilianCount : 0;

            int activeNode = (Bridge != null && Bridge.IsInitialized) ? Bridge.ActiveNodeIndex : 0;
            int stabilityPct = 0;
            bool inVacuum = false;
            if (Bridge != null && Bridge.IsInitialized && activeNode >= 0 && activeNode < Bridge.NodeCount)
            {
                Bridge.GetVillageStatusSummary(activeNode, out float stab, out inVacuum, out _, out _, out _, out _);
                stabilityPct = Mathf.RoundToInt(stab);
            }

            int chapterIdx = -1;
            bool clueUnlocked = false;
            if (Chapters != null)
            {
                chapterIdx = Chapters.CurrentChapter;
                clueUnlocked = Chapters.IsChapterClueUnlocked(chapterIdx);
            }

            SpecialistSkillId activeSkill = SpecialistSkillId.None;
            if (Bridge != null && Bridge.IsInitialized && Party != null)
            {
                CharacterViewRig actor = Party.ActiveRig;
                if (actor != null && actor.CharIdx >= 0 && actor.CharIdx < Bridge.CharacterCount)
                {
                    byte prof = Bridge.GetCharacter(actor.CharIdx).Profession;
                    activeSkill = SpecialistSkillCatalog.GetPrimarySkillForProfession(prof);
                }
            }

            if (speedMulInt != _lastSpeedMulInt)
            {
                _lastSpeedMulInt = speedMulInt;
                UpdateSpeedButtonLabel(speedMulInt);
            }

            Vector3 playerPos = Motor != null ? Motor.ActivePosition : Vector3.zero;
            string hostilityLabel = GuardAwarenessController.GetHostilityStatusLabel(playerPos, Bridge);
            bool dirty = mode != _lastMode
                || timePct != _lastTimePct
                || activeSlot != _lastSlot
                || action != _lastAction
                || guardMask != _lastGuardStateMask
                || crouch != _lastCrouch
                || shadow != _lastShadow
                || crowd != _lastCrowd
                || drag != _lastDrag
                || planning != _lastPlanning
                || downedMask != _lastDownedMask
                || bleedSec != _lastBleedSec
                || orderMask != _lastOrderMask
                || dayNum != _lastDayNumber
                || minOfDay != _lastMinuteOfDay
                || movingCivs != _lastMovingCivs
                || activeCivs != _lastActiveCivs
                || activeNode != _lastActiveNode
                || chapterIdx != _lastChapterIdx
                || clueUnlocked != _lastClueUnlocked
                || stabilityPct != _lastStabilityPct
                || inVacuum != _lastInVacuum
                || activeSkill != _lastSkillId
                || hostilityLabel != _lastHostilityLabel;

            if (!dirty) return;

            _lastMode = mode;
            _lastTimePct = timePct;
            _lastSlot = activeSlot;
            _lastAction = action;
            _lastGuardStateMask = guardMask;
            _lastCrouch = crouch;
            _lastShadow = shadow;
            _lastCrowd = crowd;
            _lastDrag = drag;
            _lastPlanning = planning;
            _lastDownedMask = downedMask;
            _lastBleedSec = bleedSec;
            _lastOrderMask = orderMask;
            _lastDayNumber = dayNum;
            _lastMinuteOfDay = minOfDay;
            _lastMovingCivs = movingCivs;
            _lastActiveCivs = activeCivs;
            _lastActiveNode = activeNode;
            _lastChapterIdx = chapterIdx;
            _lastClueUnlocked = clueUnlocked;
            _lastStabilityPct = stabilityPct;
            _lastInVacuum = inVacuum;
            _lastSkillId = activeSkill;
            _lastHostilityLabel = hostilityLabel;

            RebuildText(mode, timePct, activeSlot, action, unaware, suspicious, alert, lockdown, crouch, shadow, crowd, drag, planning, downedMask, bleedSec, dayNum, minOfDay, movingCivs, activeCivs, activeNode, stabilityPct, inVacuum, chapterIdx, clueUnlocked, activeSkill);
        }

        private void RebuildText(
            InputMode mode,
            int timePct,
            int activeSlot,
            UniversalActionId action,
            int unaware,
            int suspicious,
            int alert,
            int lockdown,
            bool crouch,
            bool shadow,
            bool crowd,
            bool drag,
            bool planning,
            int downedMask,
            int bleedSec,
            int dayNum,
            int minOfDay,
            int movingCivs,
            int activeCivs,
            int activeNode,
            int stabilityPct,
            bool inVacuum,
            int chapterIdx,
            bool clueUnlocked,
            SpecialistSkillId activeSkill)
        {
            _sb.Length = 0;
            _sb.Append("MODE: ");
            _sb.Append(mode == InputMode.TacticalPlanning ? "TACTICAL_PLANNING" : (mode == InputMode.UiInvestigation ? "UI_INVESTIGATION" : "GAMEPLAY_DIRECT"));
            _sb.Append("  |  SIM: ");
            _sb.Append(timePct);
            _sb.Append('%');
            if (timePct == 0) _sb.Append(" (FREEZE)");
            else if (timePct == 5) _sb.Append(" (SLOW-MO)");
            _sb.Append("  |  Day ");
            _sb.Append(dayNum);
            _sb.Append("  ");
            int hh = minOfDay / 60;
            int mm = minOfDay % 60;
            if (hh < 10) _sb.Append('0');
            _sb.Append(hh);
            _sb.Append(':');
            if (mm < 10) _sb.Append('0');
            _sb.Append(mm);
            _sb.Append("  [");
            _sb.Append(Bridge != null ? Bridge.CurrentDayPhase : "Night");
            _sb.Append("]\n");

            _sb.Append(StoryChapterCatalog.GetVillageName(activeNode));
            if (Bridge != null && Bridge.IsInitialized)
            {
                _sb.Append("  |  Stab:");
                _sb.Append(stabilityPct);
                _sb.Append('%');
                if (inVacuum) _sb.Append(" [VACUUM]");
            }
            if (chapterIdx >= 0)
            {
                _sb.Append("  |  Ch.");
                _sb.Append(chapterIdx + 1);
                _sb.Append(" Clue:");
                _sb.Append(clueUnlocked ? "YES" : "NO");
            }
            _sb.Append("  |  [4] ");
            _sb.Append(GetShortSkillName(activeSkill));
            _sb.Append('\n');

            _sb.Append("PARTY SLOT: ");
            _sb.Append(activeSlot);
            _sb.Append("  |  ACTION: ");
            int actIdx = (int)action;
            _sb.Append(actIdx >= 0 && actIdx < ActionLabels.Length ? ActionLabels[actIdx] : "Unknown");
            if (crouch) _sb.Append(" [CROUCH]");
            if (shadow) _sb.Append(" [SHADOW -40%]");
            if (crowd) _sb.Append(" [CROWD BLEND]");
            if (drag) _sb.Append(" [DRAG 0.55x]");
            if (!string.IsNullOrEmpty(_lastHostilityLabel))
            {
                _sb.Append(" [");
                _sb.Append(_lastHostilityLabel);
                _sb.Append(']');
            }
            if (ActionExecutor != null)
            {
                _sb.Append("  |  ");
                _sb.Append(ActionExecutor.PlayerCoins);
                _sb.Append("g  Sup:");
                _sb.Append(ActionExecutor.SupplyCount);
            }
            _sb.Append('\n');

            _sb.Append("GUARDS  U:");
            _sb.Append(unaware);
            _sb.Append("  S:");
            _sb.Append(suspicious);
            _sb.Append("  A:");
            _sb.Append(alert);
            _sb.Append("  L:");
            _sb.Append(lockdown);
            _sb.Append("  |  Moving: ");
            _sb.Append(movingCivs);
            _sb.Append('/');
            _sb.Append(activeCivs);

            if (downedMask != 0)
            {
                _sb.Append("  |  COMPANION DYING: ");
                _sb.Append(bleedSec);
                _sb.Append('s');
            }
            _sb.Append('\n');

            if (planning && Planner != null)
            {
                _sb.Append("PLANNING [T: 0%/5% | Click: Order | Q/E: Action | 1-3: Slot | Enter/X: Execute]\n");
                for (int i = 0; i < TacticalPlanner.MaxPartySlots; i++)
                {
                    ref readonly PlannedOrder o = ref Planner.GetOrder(i);
                    if (!o.HasOrder) continue;
                    _sb.Append("  Slot ");
                    _sb.Append(i);
                    _sb.Append(": ");
                    _sb.Append(o.Status == OrderStatus.GreenGuaranteed ? "GREEN" : (o.Status == OrderStatus.YellowModified ? "YELLOW" : "RED"));
                    if (o.Status == OrderStatus.YellowModified)
                    {
                        _sb.Append(" (CD x");
                        _sb.Append(o.CooldownMul.ToString("0.00"));
                        _sb.Append(", Noise x");
                        _sb.Append(o.NoiseMul.ToString("0.00"));
                        _sb.Append(')');
                    }
                    else if (o.Status == OrderStatus.RedLocked)
                    {
                        _sb.Append(" [LOCK: ");
                        _sb.Append(TacticalPlanner.GetLockReasonText(o.ReasonCode));
                        _sb.Append(']');
                    }
                    _sb.Append('\n');
                }
            }
            else
            {
                _sb.Append("[WASD] Move [Q/E] Cam [C] Crouch [Shift] Cover [F] Act [R] Cycle [Tab] Swap [Space] Plan [J] Intel");
            }

            HudText.text = _sb.ToString();
        }

        private static string GetShortSkillName(SpecialistSkillId id)
        {
            switch (id)
            {
                case SpecialistSkillId.ArmorPiercingTakedown: return "AP-Takedown";
                case SpecialistSkillId.RangedShot: return "Ranged";
                case SpecialistSkillId.SnareTrap: return "Snare";
                case SpecialistSkillId.Pickpocket: return "Pickpocket";
                case SpecialistSkillId.DisguiseBluff: return "Bluff";
                default: return "None";
            }
        }

        public void OnSaveClicked()
        {
            if (SaveLoad == null || SaveLoad.IsBusy) return;
            SaveLoad.RequestSaveAsync();
            ShowToast("Saving snapshot...");
        }

        public void OnLoadClicked()
        {
            if (SaveLoad == null || SaveLoad.IsBusy) return;
            SaveLoad.RequestLoadAsync();
            ShowToast("Loading snapshot...");
        }

        public void OnSpeedClicked()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null) return;
            float next = Bridge.CycleDebugTimeMultiplier();
            int nextInt = Mathf.RoundToInt(next);
            _lastSpeedMulInt = nextInt;
            UpdateSpeedButtonLabel(nextInt);
            _refreshTimer = 0f;
            _lastMinuteOfDay = -1;
        }

        private void UpdateSpeedButtonLabel(int speedMulInt)
        {
            if (_speedButtonText == null && SpeedButton != null)
            {
                _speedButtonText = SpeedButton.GetComponentInChildren<Text>();
            }
            if (_speedButtonText != null)
            {
                _speedButtonText.text = "Speed: " + speedMulInt + "x";
            }
        }

        public void ShowToast(string msg)
        {
            _toastMessage = msg ?? string.Empty;
            _toastTimer = ToastDurationSec;
            UpdateStatusBanner();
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
                if (kind == PresentationEventKind.SaveCompleted)
                {
                    ShowToast("Save complete.");
                }
                else if (kind == PresentationEventKind.LoadCompleted)
                {
                    ShowToast("Load complete.");
                }
                else if (kind == PresentationEventKind.SaveLoadFailed)
                {
                    string err = SaveLoad != null ? SaveLoad.LastError : null;
                    ShowToast(string.IsNullOrEmpty(err) ? "Save/Load failed." : err);
                }
                else if (kind == PresentationEventKind.DefeatJumpCompleted)
                {
                    ShowToast("Recovery jump complete.");
                }
                else if (kind == PresentationEventKind.BreachAdapted)
                {
                    ShowToast("Security adapted.");
                }
            }
        }

        private void UpdateStatusBanner()
        {
            if (StatusBannerText == null) return;
            bool inJump = Bridge != null && Bridge.IsInJump;
            string next;
            if (inJump)
            {
                next = "RECOVERING — advancing simulation...";
            }
            else if (_toastTimer > 0f && !string.IsNullOrEmpty(_toastMessage))
            {
                next = _toastMessage;
            }
            else if (SaveLoad != null && SaveLoad.IsBusy)
            {
                next = "DISK I/O IN PROGRESS...";
            }
            else
            {
                next = string.Empty;
            }

            if (inJump != _lastInJump || !string.Equals(next, _lastBannerText, System.StringComparison.Ordinal))
            {
                _lastInJump = inJump;
                _lastBannerText = next;
                StatusBannerText.text = next;
                StatusBannerText.gameObject.SetActive(next.Length > 0);
            }
        }

        private void EnsureHudUi()
        {
            SocialWebController.EnsureUiEventSystem();
            if (HudText != null) return;

            Canvas canvas = transform.Find("HudCanvas") != null ? transform.Find("HudCanvas").GetComponent<Canvas>() : null;
            if (canvas == null)
            {
                GameObject canvasGo = new GameObject("HudCanvas");
                canvasGo.transform.SetParent(transform, false);
                canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 20;
                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 720f);
                canvasGo.AddComponent<GraphicRaycaster>();
            }
            else if (canvas.GetComponent<GraphicRaycaster>() == null)
            {
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject panelGo = new GameObject("HudPanel");
            panelGo.transform.SetParent(canvas.transform, false);
            Image bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.09f, 0.72f);

            RectTransform prt = panelGo.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.01f, 0.80f);
            prt.anchorMax = new Vector2(0.68f, 0.99f);
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;

            GameObject textGo = new GameObject("HudText");
            textGo.transform.SetParent(panelGo.transform, false);
            Text txt = textGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 14;
            txt.color = new Color(0.94f, 0.96f, 0.98f, 1f);
            txt.alignment = TextAnchor.UpperLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;

            RectTransform trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.02f, 0.06f);
            trt.anchorMax = new Vector2(0.98f, 0.94f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            HudText = txt;

            // Speed / Save / Load buttons (top-right corner).
            if (SpeedButton == null)
            {
                SpeedButton = CreateActionButton(canvas.transform, "SpeedBtn", "Speed: 1x", font, new Vector2(0.71f, 0.93f), new Vector2(0.83f, 0.985f), new Color(0.36f, 0.28f, 0.14f, 0.92f));
                SpeedButton.onClick.AddListener(OnSpeedClicked);
                _speedButtonText = SpeedButton.GetComponentInChildren<Text>();
            }
            if (SaveButton == null)
            {
                SaveButton = CreateActionButton(canvas.transform, "SaveBtn", "SAVE", font, new Vector2(0.84f, 0.93f), new Vector2(0.91f, 0.985f), new Color(0.16f, 0.36f, 0.24f, 0.92f));
                SaveButton.onClick.AddListener(OnSaveClicked);
            }
            if (LoadButton == null)
            {
                LoadButton = CreateActionButton(canvas.transform, "LoadBtn", "LOAD", font, new Vector2(0.92f, 0.93f), new Vector2(0.99f, 0.985f), new Color(0.18f, 0.28f, 0.44f, 0.92f));
                LoadButton.onClick.AddListener(OnLoadClicked);
            }

            // Recovery / Save status toast banner (top-right below buttons).
            if (StatusBannerText == null)
            {
                GameObject bannerGo = new GameObject("StatusBannerText");
                bannerGo.transform.SetParent(canvas.transform, false);
                Text btxt = bannerGo.AddComponent<Text>();
                btxt.font = font;
                btxt.fontSize = 13;
                btxt.color = new Color(0.98f, 0.86f, 0.42f, 1f);
                btxt.alignment = TextAnchor.MiddleRight;
                btxt.raycastTarget = false;
                RectTransform brt = bannerGo.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(0.70f, 0.86f);
                brt.anchorMax = new Vector2(0.99f, 0.92f);
                brt.offsetMin = Vector2.zero;
                brt.offsetMax = Vector2.zero;
                bannerGo.SetActive(false);
                StatusBannerText = btxt;
            }

            ContextualInteractPrompt prompt = GetComponent<ContextualInteractPrompt>();
            if (prompt == null) prompt = gameObject.AddComponent<ContextualInteractPrompt>();
            prompt.Initialize(canvas, ActionExecutor, Party, Input);
        }

        private static Button CreateActionButton(
            Transform parent,
            string name,
            string label,
            Font font,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Color color)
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

            return btn;
        }
    }
}
