using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Replaces checkpoint reload on player defeat:
    /// 1) Selects nearest unlocked SafeHaven/Hospital/FriendHouse (S_friend &gt;= 60) or GangDetention.
    /// 2) Calls SimBridge.CommandDefeat for deterministic companion escape/capture rolls (0 off-screen deaths)
    ///    and a budgeted 12-24h CatchUp jump (zero frame freeze, zero Time.timeScale writes).
    /// 3) Relocates player/companions on DefeatJumpCompleted, applies breach adaptations, and triggers autosave.
    /// </summary>
    public sealed class PlayerDefeatController : MonoBehaviour
    {
        public const float SurroundedRadius = 10.0f;
        public const float FriendHouseMinSFriend = 60.0f;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public PartyController Party;
        public SoundField Sound;
        public SaveLoadController SaveLoad;
        public VillageLiveSyncController LiveSync;
        public SecurityAdaptationController SecurityAdaptation;
        public RecoveryAnchor[] Anchors;

        private readonly int[] _companionIndices = new int[PartyController.MaxCompanions];
        private readonly int[] _companionSlots = new int[PartyController.MaxCompanions];
        private readonly CharacterViewRig[] _companionRigs = new CharacterViewRig[PartyController.MaxCompanions];
        private readonly PresentationEvent[] _eventScratch = new PresentationEvent[32];

        private int _pendingCompanionCount;
        private bool _isRecovering;
        private bool _inSelfDefeatCall;
        private RecoveryKind _activeDestination = RecoveryKind.SafeHaven;
        private DefeatOutcome _lastOutcome;
        private int _defeatCount;
        private int _lastPublishedSeen;
        private string _lastBannerText = string.Empty;

        public bool IsRecovering
        {
            get { return _isRecovering; }
        }

        public RecoveryKind ActiveDestination
        {
            get { return _activeDestination; }
        }

        public DefeatOutcome LastOutcome
        {
            get { return _lastOutcome; }
        }

        public int DefeatCount
        {
            get { return _defeatCount; }
        }

        public string LastBannerText
        {
            get { return _lastBannerText; }
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Party == null) Party = GetComponent<PartyController>();
            if (Party == null) Party = GetComponentInParent<PartyController>();

            if (Sound == null) Sound = GetComponent<SoundField>();
            if (Sound == null) Sound = GetComponentInParent<SoundField>();
            if (Sound == null) Sound = SoundField.Instance;

            if (SaveLoad == null) SaveLoad = GetComponent<SaveLoadController>();
            if (SaveLoad == null) SaveLoad = GetComponentInParent<SaveLoadController>();

            if (LiveSync == null) LiveSync = GetComponent<VillageLiveSyncController>();
            if (LiveSync == null) LiveSync = GetComponentInParent<VillageLiveSyncController>();

            if (SecurityAdaptation == null) SecurityAdaptation = GetComponent<SecurityAdaptationController>();
            if (SecurityAdaptation == null) SecurityAdaptation = GetComponentInParent<SecurityAdaptationController>();
        }

        private void Start()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge != null)
            {
                _lastPublishedSeen = Bridge.Bus.TotalPublished;
            }
        }

        public RecoveryAnchor FindAnchor(RecoveryKind kind)
        {
            if (Anchors == null)
            {
                return null;
            }
            for (int i = 0; i < Anchors.Length; i++)
            {
                RecoveryAnchor a = Anchors[i];
                if (a != null && a.Kind == kind)
                {
                    return a;
                }
            }
            return null;
        }

        public RecoveryKind SelectRecoveryDestination(Vector3 playerPos, bool forcedCapture, bool surrounded)
        {
            if (forcedCapture || surrounded)
            {
                return RecoveryKind.GangDetention;
            }

            bool friendAllowed = Bridge != null && Bridge.IsInitialized && Bridge.HasFriendHouseAvailable(FriendHouseMinSFriend);
            RecoveryAnchor best = null;
            float bestDistSq = float.MaxValue;

            if (Anchors != null)
            {
                for (int i = 0; i < Anchors.Length; i++)
                {
                    RecoveryAnchor a = Anchors[i];
                    if (a == null || !a.IsUnlocked)
                    {
                        continue;
                    }
                    if (a.Kind == RecoveryKind.GangDetention)
                    {
                        continue;
                    }
                    if (a.Kind == RecoveryKind.FriendHouse && !friendAllowed)
                    {
                        continue;
                    }

                    float dSq = (a.transform.position - playerPos).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = a;
                    }
                }
            }

            if (best != null)
            {
                return best.Kind;
            }

            return RecoveryKind.GangDetention;
        }

        public DefeatOutcome TriggerDefeat(BreachKind kind, short zone, bool forcedCapture = false, int byCharacterId = -1)
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized)
            {
                return default(DefeatOutcome);
            }

            CharacterViewRig playerRig = GetPlayerRig();
            Vector3 playerPos = playerRig != null ? playerRig.transform.position : Vector3.zero;

            float alertPressure = ComputeAlertPressure(playerPos, out bool surrounded);
            RecoveryKind dest = SelectRecoveryDestination(playerPos, forcedCapture, surrounded);
            int companionCount = CollectFieldCompanions();

            _inSelfDefeatCall = true;
            DefeatOutcome outcome;
            try
            {
                outcome = Bridge.CommandDefeat(
                    kind,
                    zone,
                    dest,
                    alertPressure,
                    byCharacterId,
                    _companionIndices,
                    companionCount);
            }
            finally
            {
                _inSelfDefeatCall = false;
            }

            _defeatCount++;
            _activeDestination = outcome.Destination;
            _lastOutcome = outcome;
            _isRecovering = true;
            _lastBannerText = BuildRecoveryBanner(outcome);

            if (!Bridge.IsInJump)
            {
                CompleteRecovery();
            }

            return outcome;
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized)
            {
                return;
            }

            PollBusEvents();

            if (_isRecovering && !Bridge.IsInJump)
            {
                CompleteRecovery();
            }
        }

        private void PollBusEvents()
        {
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

            for (int i = 0; i < copied; i++)
            {
                PresentationEvent evt = _eventScratch[i];
                if (evt.Kind == PresentationEventKind.DefeatJumpCompleted && _isRecovering)
                {
                    CompleteRecovery();
                }
                else if (evt.Kind == PresentationEventKind.PlayerDefeated && !_inSelfDefeatCall && !_isRecovering)
                {
                    // External caller (e.g. GuardAwarenessController.TriggerPlayerCatch) already called SimBridge.CommandDefeat.
                    CharacterViewRig playerRig = GetPlayerRig();
                    Vector3 playerPos = playerRig != null ? playerRig.transform.position : Vector3.zero;
                    ComputeAlertPressure(playerPos, out bool surrounded);
                    _activeDestination = SelectRecoveryDestination(playerPos, false, surrounded);
                    CollectFieldCompanions();
                    _defeatCount++;
                    _isRecovering = true;
                    _lastOutcome = new DefeatOutcome
                    {
                        Destination = _activeDestination,
                        JumpHours = 12,
                        EscapedCount = _pendingCompanionCount,
                        CapturedCount = 0
                    };
                    _lastBannerText = BuildRecoveryBanner(_lastOutcome);
                }
            }
        }

        private void CompleteRecovery()
        {
            _isRecovering = false;

            RecoveryAnchor destAnchor = FindAnchor(_activeDestination);
            if (destAnchor == null)
            {
                destAnchor = FindAnchor(RecoveryKind.SafeHaven);
            }
            RecoveryAnchor detentionAnchor = FindAnchor(RecoveryKind.GangDetention);

            CharacterViewRig playerRig = GetPlayerRig();
            if (playerRig != null && destAnchor != null)
            {
                WarpRig(playerRig, destAnchor.SpawnPosition, destAnchor.SpawnRotation);
                playerRig.IsUnconscious = false;
                playerRig.IsDying = false;
                playerRig.IsBound = false;
                playerRig.SetPostureVisual(false, false);
            }

            int escapedIdx = 0;
            int capturedIdx = 0;
            for (int i = 0; i < _pendingCompanionCount; i++)
            {
                CharacterViewRig cRig = _companionRigs[i];
                if (cRig == null)
                {
                    continue;
                }

                int slot = _companionSlots[i];
                ref readonly CharacterRecord ch = ref Bridge.GetCharacter(cRig.CharIdx);
                bool captured = ch.Life == (byte)LifeState.Captured;

                if (Party != null && slot >= 0 && Party.IsSlotDowned(slot))
                {
                    Party.StabilizeCompanion(slot);
                }

                if (captured && detentionAnchor != null)
                {
                    Vector3 offset = new Vector3((capturedIdx == 0 ? -1.4f : 1.4f), 0f, -1.0f);
                    WarpRig(cRig, detentionAnchor.SpawnPosition + offset, detentionAnchor.SpawnRotation);
                    cRig.IsBound = true;
                    cRig.IsDying = false;
                    cRig.IsUnconscious = false;
                    cRig.SetPostureVisual(false, false);
                    capturedIdx++;
                }
                else if (destAnchor != null)
                {
                    Vector3 offset = new Vector3((escapedIdx == 0 ? -1.8f : 1.8f), 0f, -0.8f);
                    WarpRig(cRig, destAnchor.SpawnPosition + offset, destAnchor.SpawnRotation);
                    cRig.IsBound = false;
                    cRig.IsDying = false;
                    cRig.IsUnconscious = false;
                    cRig.SetPostureVisual(false, false);
                    escapedIdx++;
                }
            }

            _pendingCompanionCount = 0;

            if (LiveSync != null)
            {
                LiveSync.ForceFullSync();
            }

            if (SecurityAdaptation != null)
            {
                SecurityAdaptation.ApplyActiveBreaches();
            }

            SoundField sf = Sound != null ? Sound : SoundField.Instance;
            if (sf != null)
            {
                int guardCount = sf.RegisteredGuardCount;
                for (int i = 0; i < guardCount; i++)
                {
                    GuardAwarenessController g = sf.GetGuard(i);
                    if (g != null)
                    {
                        g.ResetAwarenessAfterTimeJump();
                    }
                }
            }

            _lastBannerText = string.Empty;

            if (SaveLoad != null && !SaveLoad.IsBusy)
            {
                SaveLoad.RequestSaveAsync();
            }
        }

        private int CollectFieldCompanions()
        {
            _pendingCompanionCount = 0;
            if (Party == null)
            {
                return 0;
            }

            for (int slot = 1; slot < PartyController.MaxPartySize && _pendingCompanionCount < PartyController.MaxCompanions; slot++)
            {
                CharacterViewRig rig = Party.GetSlotRig(slot);
                if (rig == null || !rig.IsActive || Party.IsSlotDead(slot))
                {
                    continue;
                }
                _companionIndices[_pendingCompanionCount] = rig.CharIdx;
                _companionSlots[_pendingCompanionCount] = slot;
                _companionRigs[_pendingCompanionCount] = rig;
                _pendingCompanionCount++;
            }

            return _pendingCompanionCount;
        }

        private CharacterViewRig GetPlayerRig()
        {
            if (Party != null)
            {
                CharacterViewRig slot0 = Party.GetSlotRig(0);
                if (slot0 != null) return slot0;
                return Party.ActiveRig;
            }
            return null;
        }

        private float ComputeAlertPressure(Vector3 playerPos, out bool surrounded)
        {
            surrounded = false;
            SoundField sf = Sound != null ? Sound : SoundField.Instance;
            if (sf == null || sf.RegisteredGuardCount == 0)
            {
                return 25f;
            }

            float maxScore = 0f;
            float sumScore = 0f;
            int closeAlertCount = 0;
            bool anyLockdown = false;
            float radiusSq = SurroundedRadius * SurroundedRadius;
            int n = sf.RegisteredGuardCount;

            for (int i = 0; i < n; i++)
            {
                GuardAwarenessController g = sf.GetGuard(i);
                if (g == null) continue;

                float s = 0f;
                switch (g.State)
                {
                    case GuardAlertState.Suspicious:
                        s = 25f;
                        break;
                    case GuardAlertState.ActiveAlert:
                        s = 60f;
                        break;
                    case GuardAlertState.Lockdown:
                        s = 100f;
                        anyLockdown = true;
                        break;
                }

                sumScore += s;
                if (s > maxScore) maxScore = s;

                if (g.State == GuardAlertState.ActiveAlert || g.State == GuardAlertState.Lockdown)
                {
                    if ((g.transform.position - playerPos).sqrMagnitude <= radiusSq)
                    {
                        closeAlertCount++;
                    }
                }
            }

            surrounded = anyLockdown || closeAlertCount >= 2;
            float avgScore = sumScore / n;
            return Mathf.Clamp(maxScore * 0.65f + avgScore * 0.35f, 0f, 100f);
        }

        private static void WarpRig(CharacterViewRig rig, Vector3 pos, Quaternion rot)
        {
            if (rig.NavAgent != null && rig.NavAgent.isActiveAndEnabled && rig.NavAgent.isOnNavMesh)
            {
                rig.NavAgent.Warp(pos);
                rig.transform.rotation = rot;
            }
            else
            {
                rig.transform.SetPositionAndRotation(pos, rot);
            }
        }

        private static string BuildRecoveryBanner(DefeatOutcome outcome)
        {
            return "RECOVERING -> " + outcome.Destination + " (" + outcome.JumpHours + "h)";
        }
    }
}
