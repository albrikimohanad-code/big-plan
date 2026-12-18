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

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public InputRouter Input;
        public PlayerMotor Motor;
        public PartyController Party;
        public UniversalActionExecutor ActionExecutor;
        public TacticalPlanner Planner;
        public SoundField Sound;
        public Text HudText;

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

            EnsureHudUi();
        }

        private void Update()
        {
            if (HudText == null) return;
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Sound == null) Sound = SoundField.Instance;

            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0f) return;
            _refreshTimer = RefreshIntervalSec;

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
                || orderMask != _lastOrderMask;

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

            RebuildText(mode, timePct, activeSlot, action, unaware, suspicious, alert, lockdown, crouch, shadow, crowd, drag, planning, downedMask, bleedSec);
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
            int bleedSec)
        {
            _sb.Length = 0;
            _sb.Append("MODE: ");
            _sb.Append(mode == InputMode.TacticalPlanning ? "TACTICAL_PLANNING" : (mode == InputMode.UiInvestigation ? "UI_INVESTIGATION" : "GAMEPLAY_DIRECT"));
            _sb.Append("  |  SIM: ");
            _sb.Append(timePct);
            _sb.Append('%');
            if (timePct == 0) _sb.Append(" (FREEZE)");
            else if (timePct == 5) _sb.Append(" (SLOW-MO)");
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
            _sb.Append('\n');

            _sb.Append("GUARDS  U:");
            _sb.Append(unaware);
            _sb.Append("  S:");
            _sb.Append(suspicious);
            _sb.Append("  A:");
            _sb.Append(alert);
            _sb.Append("  L:");
            _sb.Append(lockdown);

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

        private void EnsureHudUi()
        {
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
            }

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
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
        }
    }
}
