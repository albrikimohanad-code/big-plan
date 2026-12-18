using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Activates pre-authored SecuritySlotMarker fortifications from SimBridge.GetActiveNode().B0..B2
    /// after defeat CatchUp completes and after save loads. Zero runtime NavMesh rebakes.
    /// </summary>
    public sealed class SecurityAdaptationController : MonoBehaviour
    {
        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public SecuritySlotMarker[] Slots;

        private readonly PresentationEvent[] _eventScratch = new PresentationEvent[32];
        private int _lastPublishedSeen;
        private int _activeSlotCount;

        public int ActiveSlotCount
        {
            get { return _activeSlotCount; }
        }

        public int TotalSlotCount
        {
            get { return Slots != null ? Slots.Length : 0; }
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;
        }

        private void Start()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge != null)
            {
                _lastPublishedSeen = Bridge.Bus.TotalPublished;
            }
            ApplyActiveBreaches();
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized)
            {
                return;
            }

            PresentationEventBus bus = Bridge.Bus;
            int total = bus.TotalPublished;
            int delta = total - _lastPublishedSeen;
            if (delta <= 0)
            {
                return;
            }

            int toCopy = delta > _eventScratch.Length ? _eventScratch.Length : delta;
            int copied = bus.CopyRecent(_eventScratch, toCopy);
            _lastPublishedSeen = total;

            bool shouldApply = false;
            for (int i = 0; i < copied; i++)
            {
                PresentationEventKind kind = _eventScratch[i].Kind;
                if (kind == PresentationEventKind.DefeatJumpCompleted ||
                    kind == PresentationEventKind.LoadCompleted ||
                    (kind == PresentationEventKind.BreachAdapted && !Bridge.IsInJump))
                {
                    shouldApply = true;
                }
            }

            if (shouldApply)
            {
                ApplyActiveBreaches();
            }
        }

        public void ApplyActiveBreaches()
        {
            _activeSlotCount = 0;
            if (Slots == null || Slots.Length == 0)
            {
                return;
            }

            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized)
            {
                for (int i = 0; i < Slots.Length; i++)
                {
                    if (Slots[i] != null) Slots[i].SetActivated(false);
                }
                return;
            }

            ref readonly WorldNodeRecord node = ref Bridge.GetActiveNode();
            bool hasB0 = IsBreachPopulated(in node.B0);
            bool hasB1 = IsBreachPopulated(in node.B1);
            bool hasB2 = IsBreachPopulated(in node.B2);

            bool b0Exact = hasB0 && HasExactMatch(in node.B0);
            bool b1Exact = hasB1 && HasExactMatch(in node.B1);
            bool b2Exact = hasB2 && HasExactMatch(in node.B2);

            for (int i = 0; i < Slots.Length; i++)
            {
                SecuritySlotMarker marker = Slots[i];
                if (marker == null) continue;

                bool activate =
                    (hasB0 && MatchesMarker(marker, in node.B0, b0Exact)) ||
                    (hasB1 && MatchesMarker(marker, in node.B1, b1Exact)) ||
                    (hasB2 && MatchesMarker(marker, in node.B2, b2Exact));

                marker.SetActivated(activate);
                if (activate)
                {
                    _activeSlotCount++;
                }
            }
        }

        private bool HasExactMatch(in BreachReport report)
        {
            for (int i = 0; i < Slots.Length; i++)
            {
                SecuritySlotMarker marker = Slots[i];
                if (marker != null && (byte)marker.BreachKind == report.Kind && marker.ZoneId == report.Zone)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool MatchesMarker(SecuritySlotMarker marker, in BreachReport report, bool hasExactForReport)
        {
            if ((byte)marker.BreachKind != report.Kind)
            {
                return false;
            }
            if (hasExactForReport)
            {
                return marker.ZoneId == report.Zone;
            }
            return true;
        }

        private static bool IsBreachPopulated(in BreachReport report)
        {
            return report.Tick > 0L || report.ByCharacterId != 0 || report.Zone != 0;
        }
    }
}
