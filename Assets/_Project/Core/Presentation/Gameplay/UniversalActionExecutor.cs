using Core.Data;
using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
    public enum ActionFailureReason : byte
    {
        None = 0,
        ArmoredTarget = 1,
        OutOfRange = 2,
        InvalidTarget = 3,
        KillLocked = 4,
        NoHidingSpot = 5
    }

    public struct ContextualPromptTarget
    {
        public bool Valid;
        public bool Blocked;
        public UniversalActionId Action;
        public Vector3 WorldPos;
        public string Label;
    }

    /// <summary>
    /// Executes all 9 Layer-1 universal actions from Documentation/Phase2_Greybox_Spec.md.
    /// Zero per-frame GC allocations; uses fixed SoundField/StealthRegistry/CharacterViewPool scans.
    /// </summary>
    public sealed class UniversalActionExecutor : MonoBehaviour
    {
        public const int ActionCount = 9;
        public const float PebbleBaseRadius = 10.0f;
        public const float PebbleThrowDistance = 8.0f;
        public const float TakedownRange = 2.2f;
        public const float TakedownDuration = 2.0f;
        public const float BindDuration = 3.0f;
        public const float BindRange = 2.0f;
        public const float DragPickupRange = 2.0f;
        public const float EavesdropRange = 4.0f;
        public const float EavesdropDuration = 3.0f;
        public const float VerbalDistractRange = 5.0f;
        public const float VerbalDistractDuration = 3.0f;
        public const float FirstAidRange = 2.5f;
        public const float CrowdRadius = 3.5f;
        public const int CrowdMinCivilians = 3;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public InputRouter Input;
        public PlayerMotor Motor;
        public PartyController Party;
        public CharacterViewPool Pool;
        public SoundField Sound;
        public SocialWebController Investigation;
        public ChapterTracker Chapters;
        public CampaignGameLoop CampaignLoop;
        public GreyboxHud Hud;

        public bool TrySpendCoins(int amount)
        {
            if (amount <= 0) return true;
            if (PlayerCoins < amount) return false;
            PlayerCoins -= amount;
            return true;
        }

        public bool TrySpendSupplies(int amount)
        {
            if (amount <= 0) return true;
            if (SupplyCount < amount) return false;
            SupplyCount -= amount;
            return true;
        }

        private void EnsureLoopRefs()
        {
            if (CampaignLoop == null) CampaignLoop = GetComponent<CampaignGameLoop>();
            if (CampaignLoop == null) CampaignLoop = GetComponentInParent<CampaignGameLoop>();
            if (Hud == null) Hud = GetComponent<GreyboxHud>();
            if (Hud == null) Hud = GetComponentInParent<GreyboxHud>();
        }

        private void Toast(string msg)
        {
            EnsureLoopRefs();
            if (Hud != null) Hud.ShowToast(msg);
        }

        private UniversalActionId _selectedAction = UniversalActionId.SimpleTakedown;
        private CharacterViewRig _draggedRig;
        private bool _isChanneling;
        private UniversalActionId _channelAction;
        private float _channelTimer;
        private float _channelDuration;
        private CharacterViewRig _channelActor;
        private CharacterViewRig _channelTargetRig;
        private GuardAwarenessController _channelTargetGuard;
        private int _channelCompanionSlot = -1;
        private bool _isCrowdBlended;
        private ActionFailureReason _lastFailureReason;
        private bool _walletRestored;
        private bool _chapterRestored;
        public int PlayerCoins = 25;
        public int SupplyCount = 2;

        public UniversalActionId SelectedAction
        {
            get { return _selectedAction; }
        }

        public bool IsDraggingBody
        {
            get { return _draggedRig != null; }
        }

        public bool IsChanneling
        {
            get { return _isChanneling; }
        }

        public float ChannelProgress01
        {
            get
            {
                if (!_isChanneling || _channelDuration <= 0.001f) return 0f;
                return Mathf.Clamp01(_channelTimer / _channelDuration);
            }
        }

        public bool IsCrowdBlended
        {
            get { return _isCrowdBlended; }
        }

        public ActionFailureReason LastFailureReason
        {
            get { return _lastFailureReason; }
        }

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

            if (Pool == null) Pool = GetComponent<CharacterViewPool>();
            if (Pool == null) Pool = GetComponentInParent<CharacterViewPool>();

            if (Sound == null) Sound = GetComponent<SoundField>();
            if (Sound == null) Sound = GetComponentInParent<SoundField>();
            if (Sound == null) Sound = SoundField.Instance;

            if (Investigation == null) Investigation = GetComponent<SocialWebController>();
            if (Investigation == null) Investigation = GetComponentInParent<SocialWebController>();

            EnsureChaptersRef();
            RestoreSavedPlayerMetaIfNeeded();
        }

        private void Start()
        {
            EnsureChaptersRef();
            RestoreSavedPlayerMetaIfNeeded();
        }

        public void SetPlayerWallet(int coins, int supplies)
        {
            PlayerCoins = Mathf.Max(0, coins);
            SupplyCount = Mathf.Max(0, supplies);
            _walletRestored = true;
        }

        private void EnsureChaptersRef()
        {
            if (Chapters != null) return;
            Chapters = GetComponent<ChapterTracker>();
            if (Chapters == null) Chapters = GetComponentInParent<ChapterTracker>();
            if (Chapters == null && Investigation != null) Chapters = Investigation.GetComponent<ChapterTracker>();
        }

        private void RestoreSavedPlayerMetaIfNeeded()
        {
            if (_walletRestored && _chapterRestored) return;
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.HasSavedPlayerState) return;

            if (!_walletRestored)
            {
                PlayerCoins = Mathf.Max(0, Bridge.SavedPlayerCoins);
                SupplyCount = Mathf.Max(0, Bridge.SavedSupplyCount);
                _walletRestored = true;
            }
            if (!_chapterRestored && Chapters != null)
            {
                Chapters.ImportState(Bridge.SavedCurrentChapter, Bridge.SavedClueUnlockMask);
                _chapterRestored = true;
            }
        }

        private float GetActiveEconomyMultiplier()
        {
            if (Bridge == null || !Bridge.IsInitialized) return 1f;
            return Bridge.GetVillageEconomyMultiplier(Bridge.ActiveNodeIndex);
        }

        public void SelectAction(UniversalActionId id)
        {
            _selectedAction = id;
        }

        public void CycleSelectedAction(int dir)
        {
            int next = ((int)_selectedAction + dir) % ActionCount;
            if (next < 0) next += ActionCount;
            _selectedAction = (UniversalActionId)next;
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Sound == null) Sound = SoundField.Instance;

            float dt = Bridge != null ? Bridge.EffectiveDt(Time.unscaledDeltaTime) : Time.unscaledDeltaTime;

            UpdateCrowdBlendState();
            UpdateDraggedBody();

            if (_isChanneling && dt > 0f)
            {
                TickChannel(dt);
            }

            if (Input == null || Input.Mode != InputMode.GameplayDirect)
            {
                return;
            }

            if (Input.CycleActionPressed)
            {
                CycleSelectedAction(1);
            }

            if (Input.Skill1Pressed)
            {
                _selectedAction = UniversalActionId.SimpleTakedown;
                TryTriggerSelectedOnActivePlayer();
            }
            else if (Input.Skill2Pressed)
            {
                _selectedAction = UniversalActionId.PebbleOrWhistle;
                TryTriggerSelectedOnActivePlayer();
            }
            else if (Input.Skill3Pressed)
            {
                _selectedAction = UniversalActionId.VerbalDistract;
                TryTriggerSelectedOnActivePlayer();
            }
            else if (Input.SkillSpecialistPressed)
            {
                CharacterViewRig actor = Party != null ? Party.ActiveRig : null;
                byte prof = 0;
                if (Bridge != null && Bridge.IsInitialized && actor != null)
                {
                    prof = Bridge.GetCharacter(actor.CharIdx).Profession;
                }
                SpecialistSkillId skill = SpecialistSkillCatalog.GetPrimarySkillForProfession(prof);
                Vector3 pos = actor != null ? actor.transform.position : (Motor != null ? Motor.ActivePosition : transform.position);
                TryExecuteSpecialistSkill(actor, skill, pos, -1, out _lastFailureReason);
            }
            else if (Input.InteractPressed)
            {
                CharacterViewRig actor = Party != null ? Party.ActiveRig : null;
                if (TryResolveContextualTarget(actor, out ContextualPromptTarget ctx))
                {
                    if (ctx.Blocked)
                    {
                        _lastFailureReason = ActionFailureReason.ArmoredTarget;
                        PublishEvent(PresentationEventKind.ActionFailed, actor != null ? actor.CharIdx : GetActiveCharIdx(), -1, (int)ctx.Action, (float)_lastFailureReason, ctx.WorldPos);
                    }
                    else
                    {
                        Vector3 checkPos = actor != null ? actor.transform.position : transform.position;
                        if (actor != null && actor.IsHidden)
                        {
                            actor.SetHidden(false);
                            Toast("Exited hiding.");
                        }
                        else if (TryExecuteNearestPropOrSocial(actor, checkPos, ctx.Label))
                        {
                            // Handled by VillageInteractable / RoleHolder / Civilian social loop.
                        }
                        else
                        {
                            ActivityZone zone = ActivityRegistry.FindNearest(checkPos, ActivityZone.DefaultInteractRange);
                            if (zone != null && ctx.Label == zone.GetPromptLabel(GetActiveEconomyMultiplier()))
                            {
                                TryExecuteActivityZone(actor, zone);
                            }
                            else
                            {
                                _selectedAction = ctx.Action;
                                TryExecuteAction(actor, ctx.Action, ctx.WorldPos, -1, false, out _lastFailureReason);
                            }
                        }
                    }
                }
                else
                {
                    TryTriggerSelectedOnActivePlayer();
                }
            }
        }

        /// <summary>
        /// Zero-GC resolution of the single best contextual F interaction near the active player.
        /// </summary>
        public bool TryResolveContextualTarget(CharacterViewRig actor, out ContextualPromptTarget target)
        {
            target = default(ContextualPromptTarget);
            Vector3 actorPos = actor != null ? actor.transform.position : (Motor != null ? Motor.ActivePosition : transform.position);

            if (actor != null && actor.IsHidden)
            {
                target.Valid = true;
                target.Action = UniversalActionId.ShadowOrCrowdBlend;
                target.WorldPos = actorPos;
                target.Label = "[F] Exit Hide";
                return true;
            }

            if (_draggedRig != null)
            {
                HidingSpot spot = StealthRegistry.FindNearestHidingSpot(actorPos, DragPickupRange);
                target.Valid = true;
                target.Action = UniversalActionId.DragAndHideBody;
                if (spot != null)
                {
                    target.WorldPos = spot.transform.position;
                    target.Label = "[F] Hide Body";
                }
                else
                {
                    target.WorldPos = _draggedRig.transform.position;
                    target.Label = "[F] Drop Body";
                }
                return true;
            }

            if (Party != null)
            {
                int dyingSlot = Party.FindNearestDyingCompanion(actorPos, FirstAidRange);
                if (dyingSlot >= 0)
                {
                    CharacterViewRig dRig = Party.GetSlotRig(dyingSlot);
                    target.Valid = true;
                    target.Action = UniversalActionId.FirstAidBandage;
                    target.WorldPos = dRig != null ? dRig.transform.position : actorPos;
                    target.Label = "[F] First Aid";
                    return true;
                }
            }

            CharacterViewRig body = FindNearestUnconsciousRig(actorPos, DragPickupRange);
            if (body != null)
            {
                target.Valid = true;
                target.WorldPos = body.transform.position;
                EnsureLoopRefs();
                bool isTargetBody = CampaignLoop != null && body.CharIdx == CampaignLoop.CurrentRoleHolderCharIdx;
                if (isTargetBody)
                {
                    target.Action = UniversalActionId.Eavesdrop;
                    target.Label = "[F] Search Body (Clue)";
                }
                else if (!body.IsBound && _selectedAction == UniversalActionId.BindAndGag)
                {
                    target.Action = UniversalActionId.BindAndGag;
                    target.Label = "[F] Bind & Gag";
                }
                else
                {
                    target.Action = UniversalActionId.DragAndHideBody;
                    target.Label = "[F] Drag Body";
                }
                return true;
            }

            AlarmNode alarm = StealthRegistry.FindNearestAlarm(actorPos, AlarmNode.SabotageRange, true);
            if (alarm != null)
            {
                target.Valid = true;
                target.Action = UniversalActionId.ToggleLantern;
                target.WorldPos = alarm.transform.position;
                target.Label = "[F] Disable Alarm";
                return true;
            }

            LanternNode lantern = StealthRegistry.FindNearestLantern(actorPos, LanternNode.ToggleRange);
            if (lantern != null)
            {
                target.Valid = true;
                target.Action = UniversalActionId.ToggleLantern;
                target.WorldPos = lantern.transform.position;
                target.Label = lantern.IsLit ? "[F] Extinguish" : "[F] Light Lantern";
                return true;
            }

            GuardAwarenessController guard = FindTargetOrNearestGuard(actorPos, TakedownRange, -1);
            if (guard != null && guard.Rig != null && !guard.Rig.IsUnconscious)
            {
                bool armored = guard.IsArmored || guard.Rig.IsArmored;
                target.Valid = true;
                target.Blocked = armored;
                target.Action = UniversalActionId.SimpleTakedown;
                target.WorldPos = guard.transform.position;
                target.Label = armored ? "[!] Armored" : "[F] Takedown";
                return true;
            }

            EnsureLoopRefs();
            CharacterViewRig targetCiv = FindNearestLivingCivilian(actorPos, 2.8f, actor);
            if (targetCiv != null && CampaignLoop != null && targetCiv.CharIdx == CampaignLoop.CurrentRoleHolderCharIdx)
            {
                target.Valid = true;
                target.Action = UniversalActionId.ShadowOrCrowdBlend;
                target.WorldPos = targetCiv.transform.position;
                target.Label = "[F] Question Target (Clue)";
                return true;
            }

            VillageInteractable prop = VillageInteractableRegistry.FindNearest(actorPos, VillageInteractable.DefaultInteractRange, true);
            if (prop != null)
            {
                target.Valid = true;
                target.Action = UniversalActionId.ShadowOrCrowdBlend;
                target.WorldPos = prop.transform.position;
                target.Label = prop.GetPromptLabel();
                return true;
            }

            CharacterViewRig civ = targetCiv;
            if (civ != null && Bridge != null && Bridge.IsInitialized && civ.CharIdx >= 0 && civ.CharIdx < Bridge.CharacterCount)
            {
                EnsureLoopRefs();
                ref readonly PlayerRelationRecord rel = ref Bridge.GetPlayerRelation(civ.CharIdx);
                ref readonly BlockedGoal goal = ref Bridge.GetGoal(civ.CharIdx);
                bool isTarget = CampaignLoop != null && civ.CharIdx == CampaignLoop.CurrentRoleHolderCharIdx;
                target.Valid = true;
                target.Action = UniversalActionId.ShadowOrCrowdBlend;
                target.WorldPos = civ.transform.position;
                if (rel.Bond == (byte)BondState.Compromised && rel.PlotProgress >= 25)
                {
                    target.Label = "[F] Confront Traitor";
                }
                else if (rel.Bond == (byte)BondState.Friend)
                {
                    target.Label = "[F] Recruit to Party";
                }
                else if (goal.Status == (byte)GoalStatus.Blocked && goal.Blocker != (byte)BlockerType.None)
                {
                    target.Label = "[F] Help Goal";
                }
                else if (isTarget)
                {
                    target.Label = "[F] Question Target (Clue)";
                }
                else
                {
                    target.Label = "[F] Talk (+Trust)";
                }
                return true;
            }

            CharacterViewRig speaker = FindNearestConversingRig(actorPos, EavesdropRange);
            if (speaker != null)
            {
                target.Valid = true;
                target.Action = UniversalActionId.Eavesdrop;
                target.WorldPos = speaker.transform.position;
                target.Label = "[F] Eavesdrop";
                return true;
            }

            GuardAwarenessController distractGuard = FindTargetOrNearestGuard(actorPos, VerbalDistractRange, -1);
            if (distractGuard != null && distractGuard.State == GuardAlertState.Unaware)
            {
                target.Valid = true;
                target.Action = UniversalActionId.VerbalDistract;
                target.WorldPos = distractGuard.transform.position;
                target.Label = "[F] Distract";
                return true;
            }

            ActivityZone activity = ActivityRegistry.FindNearest(actorPos, ActivityZone.DefaultInteractRange);
            if (activity != null)
            {
                target.Valid = true;
                target.Action = UniversalActionId.ShadowOrCrowdBlend;
                target.WorldPos = activity.transform.position;
                target.Label = activity.GetPromptLabel(GetActiveEconomyMultiplier());
                return true;
            }

            return false;
        }

        public bool TryExecuteActivityZone(CharacterViewRig actor, ActivityZone zone)
        {
            if (zone == null) return false;
            int actorIdx = actor != null ? actor.CharIdx : GetActiveCharIdx();
            float econMul = GetActiveEconomyMultiplier();

            switch (zone.Kind)
            {
                case ActivityKind.Work:
                    int pay = Mathf.Max(1, zone.ComputeEffectiveCoinDelta(econMul));
                    PlayerCoins += pay;
                    if (Bridge != null) Bridge.ApplyVillageActionImpact(Bridge.ActiveNodeIndex, 0.5f, 0f, 2f, 0f, 0f, 0f, 1.5f, 0f);
                    Toast("Worked shift (+" + pay + "g)");
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)zone.Kind, PlayerCoins, zone.transform.position);
                    return true;

                case ActivityKind.MarketBuy:
                    int cost = Mathf.Max(1, Mathf.Abs(zone.ComputeEffectiveCoinDelta(econMul)));
                    if (PlayerCoins < cost) { Toast("Need " + cost + "g to buy supplies."); return false; }
                    PlayerCoins -= cost;
                    SupplyCount += Mathf.Max(1, zone.SupplyDelta > 0 ? zone.SupplyDelta : 1);
                    Toast("Bought supplies (-" + cost + "g, +1 Sup)");
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)zone.Kind, PlayerCoins, zone.transform.position);
                    return true;

                case ActivityKind.MarketSell:
                    if (SupplyCount <= 0) { Toast("No supplies to sell."); return false; }
                    SupplyCount--;
                    int gain = Mathf.Max(1, zone.ComputeEffectiveCoinDelta(econMul));
                    PlayerCoins += gain;
                    Toast("Sold supplies (+" + gain + "g, -1 Sup)");
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)zone.Kind, PlayerCoins, zone.transform.position);
                    return true;

                case ActivityKind.BlackMarket:
                    EnsureChaptersRef();
                    EnsureLoopRefs();
                    if (CampaignLoop != null)
                    {
                        CampaignLoop.UnlockCurrentChapterClue(ClueAccessPath.AllyOrBlackMarket, "Black Market");
                    }
                    else if (Chapters != null)
                    {
                        Chapters.UnlockClue(Chapters.CurrentChapter, ClueAccessPath.AllyOrBlackMarket);
                    }
                    if (Bridge != null)
                    {
                        Bridge.ApplyVillageActionImpact(Bridge.ActiveNodeIndex, -1f, -2f, 2f, 0f, 3f, 4f, -1f, 2f);
                    }
                    if (Investigation != null)
                    {
                        Investigation.RecordIntel(actorIdx, -1, zone.transform.position, Bridge != null ? Bridge.Clock.Tick : 0L);
                    }
                    PublishEvent(PresentationEventKind.IntelCaptured, actorIdx, -1, (int)zone.Kind, 1f, zone.transform.position);
                    return true;

                case ActivityKind.RestInn:
                    if (Bridge != null && Bridge.IsInitialized && Bridge.Scheduler != null)
                    {
                        Core.Simulation.SimCommands.Rest(Bridge.Scheduler, zone.RestMinutes);
                    }
                    SoundField sf = Sound != null ? Sound : SoundField.Instance;
                    if (sf != null)
                    {
                        for (int i = 0; i < sf.RegisteredGuardCount; i++)
                        {
                            GuardAwarenessController g = sf.GetGuard(i);
                            if (g != null) g.ResetAwarenessAfterTimeJump();
                        }
                    }
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)zone.Kind, zone.RestMinutes, zone.transform.position);
                    return true;
            }
            return false;
        }

        private CharacterViewRig FindNearestLivingCivilian(Vector3 pos, float maxDist, CharacterViewRig exclude)
        {
            if (Pool == null) return null;
            EnsureLoopRefs();
            int targetIdx = CampaignLoop != null ? CampaignLoop.CurrentRoleHolderCharIdx : -1;
            float bestSq = maxDist * maxDist;
            float targetRangeSq = (maxDist + 0.6f) * (maxDist + 0.6f);
            CharacterViewRig best = null;
            CharacterViewRig targetMatch = null;
            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                CharacterViewRig r = Pool.GetRig(i);
                if (r == null || !r.IsActive || r == exclude || r.Role != CharacterRole.Civilian) continue;
                if (r.IsUnconscious || r.IsDying || r.IsHidden || r.IsBound) continue;
                Vector3 d = r.transform.position - pos;
                d.y = 0f;
                float dSq = d.sqrMagnitude;
                if (targetIdx >= 0 && r.CharIdx == targetIdx && dSq <= targetRangeSq)
                {
                    targetMatch = r;
                }
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = r;
                }
            }
            return targetMatch != null ? targetMatch : best;
        }

        private bool TryExecuteNearestPropOrSocial(CharacterViewRig actor, Vector3 checkPos, string ctxLabel)
        {
            EnsureLoopRefs();
            int actorIdx = actor != null ? actor.CharIdx : GetActiveCharIdx();

            CharacterViewRig body = FindNearestUnconsciousRig(checkPos, DragPickupRange);
            if (body != null && ctxLabel == "[F] Search Body (Clue)")
            {
                if (CampaignLoop != null)
                {
                    CampaignLoop.UnlockCurrentChapterClue(ClueAccessPath.BodyOrHome, "Target Body");
                }
                PublishEvent(PresentationEventKind.IntelCaptured, actorIdx, body.CharIdx, 0, 1f, body.transform.position);
                return true;
            }

            // 2. Prioritize Role Holder target questioning before nearby locker/well props.
            CharacterViewRig targetCiv = FindNearestLivingCivilian(checkPos, 2.8f, actor);
            if (targetCiv != null && Bridge != null && Bridge.IsInitialized && ctxLabel == "[F] Question Target (Clue)")
            {
                ref readonly PlayerRelationRecord tr = ref Bridge.GetPlayerRelation(targetCiv.CharIdx);
                bool canUnlock = tr.LastSFriend >= 15f || GuardAwarenessController.IsPlayerDisguised;
                if (!canUnlock && PlayerCoins >= 20)
                {
                    PlayerCoins -= 20;
                    canUnlock = true;
                    Toast("Bribed target #" + targetCiv.CharIdx + " (-20g)");
                }
                if (canUnlock && CampaignLoop != null)
                {
                    CampaignLoop.UnlockCurrentChapterClue(ClueAccessPath.PersonAlive, "Target Alive");
                }
                else
                {
                    Bridge.CommandInteract(targetCiv.CharIdx, 12f);
                    Toast("Build trust (+12) or bring 20g / Disguise to question #" + targetCiv.CharIdx);
                }
                return true;
            }

            VillageInteractable prop = VillageInteractableRegistry.FindNearest(checkPos, VillageInteractable.DefaultInteractRange, true);
            if (prop != null && ctxLabel == prop.GetPromptLabel())
            {
                switch (prop.Kind)
                {
                    case VillageInteractableKind.ClueChest:
                        prop.IsConsumed = true;
                        PlayerCoins += 20;
                        if (CampaignLoop != null)
                        {
                            CampaignLoop.UnlockCurrentChapterClue(ClueAccessPath.BodyOrHome, "Clue Chest");
                        }
                        if (Bridge != null && StealthRegistry.IsPointRestricted(prop.transform.position))
                        {
                            GuardAwarenessController.MarkWanted(45f, "Theft");
                        }
                        PublishEvent(PresentationEventKind.IntelCaptured, actorIdx, -1, 1, 1f, prop.transform.position);
                        return true;

                    case VillageInteractableKind.PoisonWell:
                        if (SupplyCount <= 0)
                        {
                            Toast("Need 1 Supply to poison the well.");
                            return true;
                        }
                        SupplyCount--;
                        prop.IsConsumed = true;
                        GuardAwarenessController.MarkWanted(60f, "Poison");
                        if (Bridge != null)
                        {
                            Bridge.ApplyVillageActionImpact(Bridge.ActiveNodeIndex, -2f, -12f, -10f, -8f, 0f, 5f, -6f, 10f);
                            Bridge.RecordChronicleEvent(30, Bridge.ActiveNodeIndex, actorIdx, 1);
                        }
                        Toast("Supply poisoned! (-1 Sup, security weakened, WANTED)");
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)UniversalActionId.ShadowOrCrowdBlend, 1f, prop.transform.position);
                        return true;

                    case VillageInteractableKind.HidingLocker:
                        if (actor != null)
                        {
                            actor.SetHidden(true);
                            Toast("Hidden inside locker (press F to exit).");
                        }
                        return true;

                    case VillageInteractableKind.TraitorEvidence:
                        prop.IsConsumed = true;
                        prop.gameObject.SetActive(false);
                        if (Bridge != null && prop.LinkedCharIdx >= 0)
                        {
                            Bridge.RecordChronicleEvent(22, Bridge.ActiveNodeIndex, prop.LinkedCharIdx, 1);
                        }
                        Toast("Traitor evidence collected! Confront #" + prop.LinkedCharIdx);
                        PublishEvent(PresentationEventKind.IntelCaptured, actorIdx, prop.LinkedCharIdx, 2, 1f, prop.transform.position);
                        return true;

                    case VillageInteractableKind.CapturedAllyCell:
                        if (Bridge != null && prop.LinkedCharIdx >= 0 && Bridge.RescueCapturedCharacter(prop.LinkedCharIdx))
                        {
                            prop.IsConsumed = true;
                            prop.gameObject.SetActive(false);
                            Toast("Rescued ally #" + prop.LinkedCharIdx + "!");
                            PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, prop.LinkedCharIdx, 99, 1f, prop.transform.position);
                        }
                        return true;
                }
            }

            CharacterViewRig civ = FindNearestLivingCivilian(checkPos, 2.8f, actor);
            if (civ != null && Bridge != null && Bridge.IsInitialized &&
                (ctxLabel == "[F] Confront Traitor" || ctxLabel == "[F] Recruit to Party" ||
                 ctxLabel == "[F] Help Goal" || ctxLabel == "[F] Question Target (Clue)" ||
                 ctxLabel == "[F] Talk (+Trust)"))
            {
                if (ctxLabel == "[F] Confront Traitor")
                {
                    if (Bridge.TryConfrontCompromised(civ.CharIdx))
                    {
                        Toast("Confronted traitor #" + civ.CharIdx + "!");
                    }
                    return true;
                }
                if (ctxLabel == "[F] Recruit to Party")
                {
                    if (Party != null && Party.RecruitRig(civ, out int slot))
                    {
                        Toast("Recruited #" + civ.CharIdx + " to party slot " + slot + "! (Tab to switch)");
                    }
                    else
                    {
                        Toast("#" + civ.CharIdx + " is already in your party.");
                    }
                    return true;
                }
                if (ctxLabel == "[F] Help Goal")
                {
                    if (Bridge.TryFulfillBlockedGoal(civ.CharIdx, PlayerCoins, out int costCoins))
                    {
                        PlayerCoins -= costCoins;
                        Toast("Helped goal of #" + civ.CharIdx + " (-" + costCoins + "g, +18 Trust!)");
                    }
                    else
                    {
                        Toast("Cannot fulfill goal yet (check coins/intel).");
                    }
                    return true;
                }
                if (ctxLabel == "[F] Question Target (Clue)")
                {
                    ref readonly PlayerRelationRecord tr = ref Bridge.GetPlayerRelation(civ.CharIdx);
                    bool canUnlock = tr.LastSFriend >= 15f || GuardAwarenessController.IsPlayerDisguised;
                    if (!canUnlock && PlayerCoins >= 20)
                    {
                        PlayerCoins -= 20;
                        canUnlock = true;
                        Toast("Bribed target #" + civ.CharIdx + " (-20g)");
                    }
                    if (canUnlock && CampaignLoop != null)
                    {
                        CampaignLoop.UnlockCurrentChapterClue(ClueAccessPath.PersonAlive, "Target Alive");
                    }
                    else
                    {
                        Bridge.CommandInteract(civ.CharIdx, 12f);
                        Toast("Build trust (+12) or bring 20g / Disguise to question #" + civ.CharIdx);
                    }
                    return true;
                }
                if (ctxLabel == "[F] Talk (+Trust)")
                {
                    Bridge.CommandInteract(civ.CharIdx, 15f);
                    ref readonly PlayerRelationRecord rel = ref Bridge.GetPlayerRelation(civ.CharIdx);
                    Toast("Talked to #" + civ.CharIdx + " | Bond=" + (BondState)rel.Bond + " S=" + Mathf.RoundToInt(rel.LastSFriend));
                    return true;
                }
            }

            return false;
        }

        private void UpdateCrowdBlendState()
        {
            Vector3 pos = Motor != null ? Motor.ActivePosition : transform.position;
            bool crouched = Motor != null && Motor.IsCrouched;
            bool inCrowdZone = StealthRegistry.IsPointInCrowdZone(pos);
            int nearbyCivs = (Pool != null && inCrowdZone) ? Pool.CountCiviliansNear(pos, CrowdRadius) : 0;
            _isCrowdBlended = crouched && inCrowdZone && nearbyCivs >= CrowdMinCivilians;
            if (Motor != null)
            {
                Motor.IsCrowdBlended = _isCrowdBlended;
            }
        }

        private void UpdateDraggedBody()
        {
            if (_draggedRig == null)
            {
                if (Motor != null) Motor.IsDragging = false;
                return;
            }

            if (!_draggedRig.IsActive || _draggedRig.IsHidden)
            {
                _draggedRig = null;
                if (Motor != null) Motor.IsDragging = false;
                return;
            }

            Transform holder = Party != null && Party.ActiveRig != null
                ? Party.ActiveRig.transform
                : (Motor != null ? Motor.ControlledTarget : transform);

            Vector3 behind = holder.position - holder.forward * 1.1f;
            behind.y = holder.position.y;
            _draggedRig.transform.position = behind;
            if (Motor != null) Motor.IsDragging = true;
        }

        private void TickChannel(float dt)
        {
            _channelTimer += dt;

            // Eavesdrop requires staying within 4.0m of conversing target.
            if (_channelAction == UniversalActionId.Eavesdrop && _channelActor != null && _channelTargetRig != null)
            {
                float dSq = (_channelActor.transform.position - _channelTargetRig.transform.position).sqrMagnitude;
                if (dSq > EavesdropRange * EavesdropRange)
                {
                    CancelChannel(ActionFailureReason.OutOfRange);
                    return;
                }
            }

            if (_channelTimer < _channelDuration) return;

            FinishChannel();
        }

        private void CancelChannel(ActionFailureReason reason)
        {
            _lastFailureReason = reason;
            _isChanneling = false;
            _channelTimer = 0f;
            _channelTargetRig = null;
            _channelTargetGuard = null;
            _channelCompanionSlot = -1;
            PublishEvent(PresentationEventKind.ActionFailed, GetActiveCharIdx(), -1, (int)_channelAction, (float)reason, transform.position);
        }

        private void FinishChannel()
        {
            UniversalActionId action = _channelAction;
            CharacterViewRig actor = _channelActor;
            CharacterViewRig targetRig = _channelTargetRig;
            GuardAwarenessController targetGuard = _channelTargetGuard;
            int companionSlot = _channelCompanionSlot;

            _isChanneling = false;
            _channelTimer = 0f;
            _channelTargetRig = null;
            _channelTargetGuard = null;
            _channelCompanionSlot = -1;

            int actorIdx = actor != null ? actor.CharIdx : GetActiveCharIdx();
            Vector3 pos = targetRig != null ? targetRig.transform.position : transform.position;

            switch (action)
            {
                case UniversalActionId.BindAndGag:
                    if (targetRig != null)
                    {
                        targetRig.IsBound = true;
                        targetRig.SetPostureVisual(false, true);
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, targetRig.CharIdx, (int)action, 1f, pos);
                    }
                    break;

                case UniversalActionId.SimpleTakedown:
                    CompleteTakedown(actorIdx, targetRig, targetGuard);
                    break;

                case UniversalActionId.Eavesdrop:
                    int targetIdx = targetRig != null ? targetRig.CharIdx : -1;
                    PublishEvent(PresentationEventKind.IntelCaptured, actorIdx, targetIdx, (int)action, 1f, pos);
                    if (Investigation != null)
                    {
                        Investigation.RecordIntel(actorIdx, targetIdx, pos, Bridge != null ? Bridge.Clock.Tick : 0L);
                    }
                    break;

                case UniversalActionId.VerbalDistract:
                    if (targetGuard != null)
                    {
                        if (Bridge != null)
                        {
                            Bridge.CommandInteract(targetGuard.GuardCharIdx, 0.25f);
                        }
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, targetGuard.GuardCharIdx, (int)action, VerbalDistractDuration, targetGuard.transform.position);
                    }
                    break;

                case UniversalActionId.FirstAidBandage:
                    if (Party != null && companionSlot >= 0)
                    {
                        Party.StabilizeCompanion(companionSlot);
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, companionSlot, (int)action, 1f, pos);
                    }
                    break;
            }
        }

        public bool TryTriggerSelectedOnActivePlayer()
        {
            CharacterViewRig actor = Party != null ? Party.ActiveRig : null;
            Vector3 pos = actor != null ? actor.transform.position : (Motor != null ? Motor.ActivePosition : transform.position);
            Vector3 fwd = actor != null ? actor.transform.forward : (Motor != null ? Motor.ActiveForward : transform.forward);
            Vector3 targetPos = _selectedAction == UniversalActionId.PebbleOrWhistle
                ? pos + fwd * PebbleThrowDistance
                : pos;

            return TryExecuteAction(actor, _selectedAction, targetPos, -1, false, out _lastFailureReason);
        }

        /// <summary>
        /// Deterministic entry point for all 9 universal actions.
        /// Set immediate=true for tactical/test direct resolution without waiting on channel timers.
        /// </summary>
        public bool TryExecuteAction(
            CharacterViewRig actor,
            UniversalActionId action,
            Vector3 targetPos,
            int targetEntityId,
            bool immediate,
            out ActionFailureReason failReason)
        {
            failReason = ActionFailureReason.None;
            Vector3 actorPos = actor != null ? actor.transform.position : (Motor != null ? Motor.ActivePosition : transform.position);
            int actorIdx = actor != null ? actor.CharIdx : GetActiveCharIdx();
            float cdMul = Bridge != null ? Bridge.CooldownMul(actorIdx) : 1f;

            switch (action)
            {
                case UniversalActionId.PebbleOrWhistle:
                    if (Sound == null) Sound = SoundField.Instance;
                    if (Sound != null)
                    {
                        float eff = Sound.EmitNoise(targetPos, PebbleBaseRadius, actorIdx, NoiseKind.PebbleOrWhistle);
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)action, eff, targetPos);
                        return true;
                    }
                    failReason = ActionFailureReason.InvalidTarget;
                    return false;

                case UniversalActionId.ToggleLantern:
                    AlarmNode alarmToSabotage = StealthRegistry.FindNearestAlarm(actorPos, AlarmNode.SabotageRange, true);
                    if (alarmToSabotage != null && alarmToSabotage.TrySabotage())
                    {
                        GuardAwarenessController.MarkWanted(60f, "Sabotage");
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)action, 1f, alarmToSabotage.transform.position);
                        return true;
                    }
                    LanternNode lantern = StealthRegistry.FindNearestLantern(actorPos, LanternNode.ToggleRange);
                    if (lantern == null)
                    {
                        failReason = ActionFailureReason.OutOfRange;
                        PublishEvent(PresentationEventKind.ActionFailed, actorIdx, -1, (int)action, (float)failReason, actorPos);
                        return false;
                    }
                    bool nowLit = lantern.Toggle();
                    PublishEvent(PresentationEventKind.LanternToggled, actorIdx, -1, nowLit ? 1 : 0, lantern.LightRange, lantern.transform.position);
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)action, nowLit ? 1f : 0f, lantern.transform.position);
                    return true;

                case UniversalActionId.DragAndHideBody:
                    if (_draggedRig != null)
                    {
                        HidingSpot spot = StealthRegistry.FindNearestHidingSpot(actorPos, DragPickupRange);
                        if (spot != null && spot.TryStashBody())
                        {
                            _draggedRig.SetHidden(true);
                            int hiddenIdx = _draggedRig.CharIdx;
                            _draggedRig = null;
                            if (Motor != null) Motor.IsDragging = false;
                            PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, hiddenIdx, (int)action, 1f, spot.transform.position);
                            return true;
                        }
                        // Drop body in place if no hiding spot within range.
                        _draggedRig = null;
                        if (Motor != null) Motor.IsDragging = false;
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)action, 0f, actorPos);
                        return true;
                    }
                    CharacterViewRig body = FindNearestUnconsciousRig(actorPos, DragPickupRange);
                    if (body == null)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        PublishEvent(PresentationEventKind.ActionFailed, actorIdx, -1, (int)action, (float)failReason, actorPos);
                        return false;
                    }
                    _draggedRig = body;
                    if (Motor != null) Motor.IsDragging = true;
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, body.CharIdx, (int)action, 0.55f, body.transform.position);
                    return true;

                case UniversalActionId.BindAndGag:
                    CharacterViewRig toBind = FindTargetOrNearestUnconscious(actorPos, BindRange, targetEntityId);
                    if (toBind == null || !toBind.IsUnconscious)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        PublishEvent(PresentationEventKind.ActionFailed, actorIdx, -1, (int)action, (float)failReason, actorPos);
                        return false;
                    }
                    if (immediate)
                    {
                        toBind.IsBound = true;
                        toBind.SetPostureVisual(false, true);
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, toBind.CharIdx, (int)action, 1f, toBind.transform.position);
                        return true;
                    }
                    StartChannel(action, actor, toBind, null, -1, BindDuration * cdMul);
                    return true;

                case UniversalActionId.SimpleTakedown:
                    GuardAwarenessController guard = FindTargetOrNearestGuard(actorPos, TakedownRange, targetEntityId);
                    if (guard == null || guard.Rig == null || guard.Rig.IsUnconscious)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        PublishEvent(PresentationEventKind.ActionFailed, actorIdx, -1, (int)action, (float)failReason, actorPos);
                        return false;
                    }
                    if (guard.IsArmored || guard.Rig.IsArmored)
                    {
                        failReason = ActionFailureReason.ArmoredTarget;
                        guard.OnFailedArmoredTakedown(actorPos);
                        PublishEvent(PresentationEventKind.ActionFailed, actorIdx, guard.GuardCharIdx, (int)action, (float)failReason, guard.transform.position);
                        return false;
                    }
                    if (immediate)
                    {
                        CompleteTakedown(actorIdx, guard.Rig, guard);
                        return true;
                    }
                    StartChannel(action, actor, guard.Rig, guard, -1, TakedownDuration * cdMul);
                    return true;

                case UniversalActionId.ShadowOrCrowdBlend:
                    if (Motor != null)
                    {
                        Motor.SetCrouch(!Motor.IsCrouched);
                    }
                    UpdateCrowdBlendState();
                    bool blended = (Motor != null && Motor.IsInShadow) || _isCrowdBlended;
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)action, blended ? 1f : 0f, actorPos);
                    return true;

                case UniversalActionId.Eavesdrop:
                    CharacterViewRig speaker = FindNearestConversingRig(actorPos, EavesdropRange);
                    if (speaker == null)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        PublishEvent(PresentationEventKind.ActionFailed, actorIdx, -1, (int)action, (float)failReason, actorPos);
                        return false;
                    }
                    if (immediate)
                    {
                        PublishEvent(PresentationEventKind.IntelCaptured, actorIdx, speaker.CharIdx, (int)action, 1f, speaker.transform.position);
                        if (Investigation != null)
                        {
                            Investigation.RecordIntel(actorIdx, speaker.CharIdx, speaker.transform.position, Bridge != null ? Bridge.Clock.Tick : 0L);
                        }
                        return true;
                    }
                    StartChannel(action, actor, speaker, null, -1, EavesdropDuration * cdMul);
                    return true;

                case UniversalActionId.VerbalDistract:
                    GuardAwarenessController dg = FindTargetOrNearestGuard(actorPos, VerbalDistractRange, targetEntityId);
                    if (dg == null || dg.State != GuardAlertState.Unaware)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        PublishEvent(PresentationEventKind.ActionFailed, actorIdx, -1, (int)action, (float)failReason, actorPos);
                        return false;
                    }
                    Transform speakerTf = actor != null ? actor.transform : transform;
                    dg.ApplyVerbalDistract(speakerTf, VerbalDistractDuration);
                    if (immediate)
                    {
                        if (Bridge != null) Bridge.CommandInteract(dg.GuardCharIdx, 0.25f);
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, dg.GuardCharIdx, (int)action, VerbalDistractDuration, dg.transform.position);
                        return true;
                    }
                    StartChannel(action, actor, dg.Rig, dg, -1, VerbalDistractDuration);
                    return true;

                case UniversalActionId.FirstAidBandage:
                    if (Party == null)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        return false;
                    }
                    int dyingSlot = Party.FindNearestDyingCompanion(actorPos, FirstAidRange);
                    if (dyingSlot < 0)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        PublishEvent(PresentationEventKind.ActionFailed, actorIdx, -1, (int)action, (float)failReason, actorPos);
                        return false;
                    }
                    if (immediate)
                    {
                        Party.StabilizeCompanion(dyingSlot);
                        PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, dyingSlot, (int)action, 1f, actorPos);
                        return true;
                    }
                    StartChannel(action, actor, Party.GetSlotRig(dyingSlot), null, dyingSlot, 1.5f * cdMul);
                    return true;

                default:
                    failReason = ActionFailureReason.InvalidTarget;
                    return false;
            }
        }

        /// <summary>
        /// Layer-2 Specialist Skill entry point (Phase 5). Zero GC; counters GuardArchetype.Armored/Lookout/Officer.
        /// </summary>
        public bool TryExecuteSpecialistSkill(
            CharacterViewRig actor,
            SpecialistSkillId skill,
            Vector3 targetPos,
            int targetEntityId,
            out ActionFailureReason failReason)
        {
            failReason = ActionFailureReason.None;
            if (skill == SpecialistSkillId.None)
            {
                failReason = ActionFailureReason.InvalidTarget;
                return false;
            }

            SpecialistSkillDef def = SpecialistSkillCatalog.GetDef(skill);
            Vector3 actorPos = actor != null ? actor.transform.position : (Motor != null ? Motor.ActivePosition : transform.position);
            int actorIdx = actor != null ? actor.CharIdx : GetActiveCharIdx();

            switch (skill)
            {
                case SpecialistSkillId.ArmorPiercingTakedown:
                case SpecialistSkillId.RangedShot:
                {
                    GuardAwarenessController g = FindTargetOrNearestGuard(actorPos, def.MaxRange, targetEntityId);
                    if (g == null || g.Rig == null || g.Rig.IsUnconscious)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        return false;
                    }
                    CompleteTakedown(actorIdx, g.Rig, g);
                    if (g.Archetype == GuardArchetype.Officer && Investigation != null)
                    {
                        Investigation.RecordIntel(actorIdx, g.GuardCharIdx, g.transform.position, Bridge != null ? Bridge.Clock.Tick : 0L);
                    }
                    if (Sound != null && def.BaseNoiseRadius > 0f)
                    {
                        Sound.EmitNoise(g.transform.position, def.BaseNoiseRadius, actorIdx, NoiseKind.Takedown);
                    }
                    return true;
                }

                case SpecialistSkillId.SnareTrap:
                    if (Sound != null)
                    {
                        Sound.EmitNoise(targetPos, def.BaseNoiseRadius, actorIdx, NoiseKind.PebbleOrWhistle);
                    }
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)skill, 1f, targetPos);
                    return true;

                case SpecialistSkillId.Pickpocket:
                {
                    GuardAwarenessController g = FindTargetOrNearestGuard(actorPos, def.MaxRange, targetEntityId);
                    if (g == null || g.State != GuardAlertState.Unaware)
                    {
                        failReason = ActionFailureReason.InvalidTarget;
                        return false;
                    }
                    PublishEvent(PresentationEventKind.IntelCaptured, actorIdx, g.GuardCharIdx, (int)skill, 1f, g.transform.position);
                    if (Investigation != null)
                    {
                        Investigation.RecordIntel(actorIdx, g.GuardCharIdx, g.transform.position, Bridge != null ? Bridge.Clock.Tick : 0L);
                    }
                    return true;
                }

                case SpecialistSkillId.DisguiseBluff:
                    GuardAwarenessController.GrantDisguise(def.DurationSec);
                    PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, -1, (int)skill, def.DurationSec, actorPos);
                    return true;

                default:
                    failReason = ActionFailureReason.InvalidTarget;
                    return false;
            }
        }

        private void CompleteTakedown(int actorIdx, CharacterViewRig targetRig, GuardAwarenessController guard)
        {
            if (targetRig == null) return;
            targetRig.IsUnconscious = true;
            targetRig.SetPostureVisual(false, true);
            if (guard != null && guard.Sensor != null)
            {
                guard.Sensor.ConesVisible = false;
            }
            if (targetRig.NavAgent != null && targetRig.NavAgent.isActiveAndEnabled && targetRig.NavAgent.isOnNavMesh)
            {
                targetRig.NavAgent.isStopped = true;
            }
            GuardAwarenessController.MarkWanted(60f, "Crime");
            PublishEvent(PresentationEventKind.ActionCompleted, actorIdx, targetRig.CharIdx, (int)UniversalActionId.SimpleTakedown, 1f, targetRig.transform.position);
        }

        private void StartChannel(
            UniversalActionId action,
            CharacterViewRig actor,
            CharacterViewRig targetRig,
            GuardAwarenessController targetGuard,
            int companionSlot,
            float duration)
        {
            _isChanneling = true;
            _channelAction = action;
            _channelTimer = 0f;
            _channelDuration = duration > 0.05f ? duration : 0.05f;
            _channelActor = actor;
            _channelTargetRig = targetRig;
            _channelTargetGuard = targetGuard;
            _channelCompanionSlot = companionSlot;
        }

        private CharacterViewRig FindNearestUnconsciousRig(Vector3 pos, float maxDist)
        {
            if (Pool == null) return null;
            float bestSq = maxDist * maxDist;
            CharacterViewRig best = null;
            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                CharacterViewRig r = Pool.GetRig(i);
                if (r == null || !r.IsActive || !r.IsUnconscious || r.IsHidden) continue;
                float dSq = (r.transform.position - pos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = r;
                }
            }
            return best;
        }

        private CharacterViewRig FindTargetOrNearestUnconscious(Vector3 pos, float maxDist, int targetEntityId)
        {
            if (Pool == null) return null;
            if (targetEntityId >= 0)
            {
                CharacterViewRig explicitRig = Pool.FindByEntityId(targetEntityId);
                if (explicitRig != null && explicitRig.IsActive && explicitRig.IsUnconscious && !explicitRig.IsHidden)
                {
                    if ((explicitRig.transform.position - pos).sqrMagnitude <= maxDist * maxDist)
                    {
                        return explicitRig;
                    }
                }
                return null;
            }
            return FindNearestUnconsciousRig(pos, maxDist);
        }

        private CharacterViewRig FindNearestConversingRig(Vector3 pos, float maxDist)
        {
            if (Pool == null) return null;
            float bestSq = maxDist * maxDist;
            CharacterViewRig best = null;
            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                CharacterViewRig r = Pool.GetRig(i);
                if (r == null || !r.IsActive || !r.IsConversing || r.IsUnconscious) continue;
                float dSq = (r.transform.position - pos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = r;
                }
            }
            return best;
        }

        private GuardAwarenessController FindTargetOrNearestGuard(Vector3 pos, float maxDist, int targetEntityId)
        {
            if (Sound == null) Sound = SoundField.Instance;
            if (Sound == null) return null;

            float maxSq = maxDist * maxDist;
            GuardAwarenessController best = null;
            float bestSq = maxSq;
            int count = Sound.RegisteredGuardCount;

            for (int i = 0; i < count; i++)
            {
                GuardAwarenessController g = Sound.GetGuard(i);
                if (g == null || g.Rig == null || !g.Rig.IsActive || g.Rig.IsUnconscious) continue;
                if (targetEntityId >= 0 && g.Rig.EntityId != targetEntityId) continue;

                float dSq = (g.transform.position - pos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = g;
                }
            }

            return best;
        }

        private int GetActiveCharIdx()
        {
            return Party != null ? Party.ActiveCharIdx : 0;
        }

        private void PublishEvent(PresentationEventKind kind, int actorIdx, int targetIdx, int aux, float value, Vector3 pos)
        {
            if (Bridge == null || !Bridge.IsInitialized) return;
            PresentationEvent evt = new PresentationEvent
            {
                Kind = kind,
                ActorCharIdx = actorIdx,
                TargetCharIdx = targetIdx,
                AuxInt = aux,
                Value = value,
                WorldPos = pos,
                SimTick = Bridge.Clock.Tick
            };
            Bridge.Bus.Publish(in evt);
        }
    }
}
