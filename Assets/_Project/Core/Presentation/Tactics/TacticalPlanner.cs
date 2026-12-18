using Core.Data;
using Core.Simulation;
using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    public enum OrderLockReason : byte
    {
        None = 0,
        ArmoredTarget = 1,
        KillLocked = 2,
        OutOfRange = 3,
        InvalidTarget = 4,
        NoPath = 5
    }

    public struct PlannedOrder
    {
        public bool HasOrder;
        public int SlotIndex;
        public int ActorCharIdx;
        public UniversalActionId Action;
        public Vector3 TargetPos;
        public int TargetEntityId;
        public int TargetCharIdx;
        public OrderStatus Status;
        public OrderLockReason ReasonCode;
        public float CooldownMul;
        public float NoiseMul;
    }

    /// <summary>
    /// Space-toggled Tactical Planning controller (0% freeze default, T toggles 5% slow-mo via SimBridge.TimeScale).
    /// NEVER writes Time.timeScale. Evaluates deterministic Green/Yellow/Red preview lines using Core.Simulation.TacticalModifiers.
    /// Zero per-frame GC allocations.
    /// </summary>
    public sealed class TacticalPlanner : MonoBehaviour
    {
        public const int MaxPartySlots = PartyController.MaxPartySize;
        public const float ModifiedThreshold = 1.05f;
        public const float MaxOrderRange = 22.0f;
        public const float ArrivalExecuteRadius = 2.4f;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public InputRouter Input;
        public PartyController Party;
        public PlayerMotor Motor;
        public UniversalActionExecutor ActionExecutor;
        public TacticalPreviewRenderer PreviewRenderer;
        public NavPathBudget PathBudget;
        public CharacterViewPool Pool;
        public SoundField Sound;
        public Camera PickCamera;

        private readonly PlannedOrder[] _orders = new PlannedOrder[MaxPartySlots];
        private readonly bool[] _pendingArrivalAction = new bool[MaxPartySlots];
        private readonly RaycastHit[] _pickHits = new RaycastHit[12];
        private NavMeshPath _reusablePath;

        private bool _isPlanning;
        private bool _slowMo5Pct;
        private int _selectedSlot = 1;
        private UniversalActionId _selectedAction = UniversalActionId.SimpleTakedown;
        private float _cycleCooldown;

        public bool IsPlanning
        {
            get { return _isPlanning; }
        }

        public bool IsSlowMo5Pct
        {
            get { return _slowMo5Pct; }
        }

        public int SelectedSlot
        {
            get { return _selectedSlot; }
        }

        public UniversalActionId SelectedAction
        {
            get { return _selectedAction; }
        }

        public ref readonly PlannedOrder GetOrder(int slot)
        {
            int idx = (slot >= 0 && slot < MaxPartySlots) ? slot : 0;
            return ref _orders[idx];
        }

        public static string GetLockReasonText(OrderLockReason reason)
        {
            switch (reason)
            {
                case OrderLockReason.ArmoredTarget: return "ArmoredTarget";
                case OrderLockReason.KillLocked: return "KillLocked";
                case OrderLockReason.OutOfRange: return "OutOfRange";
                case OrderLockReason.InvalidTarget: return "InvalidTarget";
                case OrderLockReason.NoPath: return "NoPath";
                default: return "OK";
            }
        }

        public static OrderStatus ClassifyModifiers(bool valid, float cooldownMul, float noiseMul)
        {
            if (!valid)
            {
                return OrderStatus.RedLocked;
            }
            if (cooldownMul > ModifiedThreshold || noiseMul > ModifiedThreshold)
            {
                return OrderStatus.YellowModified;
            }
            return OrderStatus.GreenGuaranteed;
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Input == null) Input = GetComponent<InputRouter>();
            if (Input == null) Input = GetComponentInParent<InputRouter>();

            if (Party == null) Party = GetComponent<PartyController>();
            if (Party == null) Party = GetComponentInParent<PartyController>();

            if (Motor == null) Motor = GetComponent<PlayerMotor>();
            if (Motor == null) Motor = GetComponentInParent<PlayerMotor>();

            if (ActionExecutor == null) ActionExecutor = GetComponent<UniversalActionExecutor>();
            if (ActionExecutor == null) ActionExecutor = GetComponentInParent<UniversalActionExecutor>();

            if (PreviewRenderer == null) PreviewRenderer = GetComponent<TacticalPreviewRenderer>();
            if (PreviewRenderer == null) PreviewRenderer = GetComponentInParent<TacticalPreviewRenderer>();

            if (PathBudget == null) PathBudget = GetComponent<NavPathBudget>();
            if (PathBudget == null) PathBudget = GetComponentInParent<NavPathBudget>();

            if (Pool == null) Pool = GetComponent<CharacterViewPool>();
            if (Pool == null) Pool = GetComponentInParent<CharacterViewPool>();

            if (Sound == null) Sound = GetComponent<SoundField>();
            if (Sound == null) Sound = GetComponentInParent<SoundField>();
            if (Sound == null) Sound = SoundField.Instance;

            if (PickCamera == null) PickCamera = Camera.main;

            _reusablePath = new NavMeshPath();
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (PickCamera == null) PickCamera = Camera.main;

            if (_cycleCooldown > 0f)
            {
                _cycleCooldown -= Time.unscaledDeltaTime;
            }

            if (Input != null)
            {
                if (!_isPlanning && Input.Mode == InputMode.GameplayDirect && Input.ToggleTacticalPressed)
                {
                    EnterPlanning();
                }
                else if (_isPlanning && Input.Mode == InputMode.TacticalPlanning)
                {
                    if (Input.ExitTacticalPressed)
                    {
                        ExitPlanning(false);
                    }
                    else
                    {
                        HandlePlanningInputs();
                    }
                }
            }

            if (_isPlanning)
            {
                RefreshPreviewLines();
            }
            else
            {
                TickPendingArrivalActions();
            }
        }

        public void EnterPlanning()
        {
            _isPlanning = true;
            _slowMo5Pct = false;
            if (Bridge != null)
            {
                Bridge.SetPlanningMode(true, false);
            }
            if (Input != null)
            {
                Input.SetMode(InputMode.TacticalPlanning);
            }
            if (Party != null && Party.GetSlotRig(_selectedSlot) == null)
            {
                _selectedSlot = Party.GetSlotRig(1) != null ? 1 : (Party.GetSlotRig(2) != null ? 2 : 0);
            }
            RefreshPreviewLines();
        }

        public void ToggleSlowMo()
        {
            if (!_isPlanning) return;
            _slowMo5Pct = !_slowMo5Pct;
            if (Bridge != null)
            {
                Bridge.SetPlanningMode(true, _slowMo5Pct);
            }
        }

        public void ExitPlanning(bool executeOrders)
        {
            if (executeOrders)
            {
                ExecuteSyncedOrders();
                return;
            }

            _isPlanning = false;
            _slowMo5Pct = false;
            if (Bridge != null)
            {
                Bridge.SetPlanningMode(false, false);
            }
            if (Input != null)
            {
                Input.SetMode(InputMode.GameplayDirect);
            }
            if (Motor != null)
            {
                Motor.ResetTacticalPan();
            }
            if (PreviewRenderer != null)
            {
                PreviewRenderer.ClearAll();
            }
        }

        public void ExecuteSyncedOrders()
        {
            _isPlanning = false;
            _slowMo5Pct = false;

            if (Bridge != null)
            {
                Bridge.SetPlanningMode(false, false);
            }
            if (Input != null)
            {
                Input.SetMode(InputMode.GameplayDirect);
            }
            if (Motor != null)
            {
                Motor.ResetTacticalPan();
            }

            int dispatchedCount = 0;
            for (int i = 0; i < MaxPartySlots; i++)
            {
                PlannedOrder order = _orders[i];
                if (!order.HasOrder || order.Status == OrderStatus.RedLocked)
                {
                    _pendingArrivalAction[i] = false;
                    continue;
                }

                CharacterViewRig actor = Party != null ? Party.GetSlotRig(i) : null;
                if (actor == null || !actor.IsActive)
                {
                    _pendingArrivalAction[i] = false;
                    continue;
                }

                // Active player keeps immediate WASD control; companions dispatch via NavPathBudget.
                if (Party != null && i != Party.ActiveSlot)
                {
                    if (PathBudget != null && actor.NavAgent != null)
                    {
                        PathBudget.Enqueue(actor.NavAgent, order.TargetPos);
                    }
                    _pendingArrivalAction[i] = true;
                    dispatchedCount++;
                }
                else
                {
                    // Active slot executes instant/local action immediately while retaining WASD control.
                    if (ActionExecutor != null)
                    {
                        ActionFailureReason reason;
                        ActionExecutor.TryExecuteAction(actor, order.Action, order.TargetPos, order.TargetEntityId, false, out reason);
                    }
                    _pendingArrivalAction[i] = false;
                    _orders[i].HasOrder = false;
                    dispatchedCount++;
                }
            }

            if (PreviewRenderer != null)
            {
                PreviewRenderer.ClearAll();
            }

            if (Bridge != null && Bridge.IsInitialized)
            {
                PresentationEvent evt = new PresentationEvent
                {
                    Kind = PresentationEventKind.OrdersExecuted,
                    ActorCharIdx = Party != null ? Party.ActiveCharIdx : 0,
                    TargetCharIdx = -1,
                    AuxInt = dispatchedCount,
                    Value = 1f,
                    WorldPos = Motor != null ? Motor.ActivePosition : transform.position,
                    SimTick = Bridge.Clock.Tick
                };
                Bridge.Bus.Publish(in evt);
            }
        }

        public void CancelOrder(int slot)
        {
            if (slot < 0 || slot >= MaxPartySlots) return;
            _orders[slot] = default(PlannedOrder);
            _pendingArrivalAction[slot] = false;
            if (PreviewRenderer != null)
            {
                PreviewRenderer.ClearLine(slot);
            }
        }

        public PlannedOrder QueueOrder(int slot, UniversalActionId action, Vector3 targetPos, int targetEntityId, int targetCharIdx)
        {
            if (slot < 0 || slot >= MaxPartySlots)
            {
                return default(PlannedOrder);
            }

            CharacterViewRig actor = Party != null ? Party.GetSlotRig(slot) : null;
            Vector3 actorPos = actor != null ? actor.transform.position : transform.position;
            int actorCharIdx = actor != null ? actor.CharIdx : slot;

            PlannedOrder order = EvaluateOrder(slot, actorCharIdx, actorPos, action, targetPos, targetEntityId, targetCharIdx, actor);
            _orders[slot] = order;

            if (PreviewRenderer != null)
            {
                PreviewRenderer.SetOrderLine(slot, true, actorPos, targetPos, order.Status);
            }

            if (Bridge != null && Bridge.IsInitialized)
            {
                PresentationEvent evt = new PresentationEvent
                {
                    Kind = PresentationEventKind.OrderQueued,
                    ActorCharIdx = actorCharIdx,
                    TargetCharIdx = targetCharIdx,
                    AuxInt = (int)order.Status,
                    Value = order.CooldownMul,
                    WorldPos = targetPos,
                    SimTick = Bridge.Clock.Tick
                };
                Bridge.Bus.Publish(in evt);
            }

            return order;
        }

        public PlannedOrder EvaluateOrder(
            int slot,
            int actorCharIdx,
            Vector3 actorPos,
            UniversalActionId action,
            Vector3 targetPos,
            int targetEntityId,
            int targetCharIdx,
            CharacterViewRig actorRig)
        {
            float cdMul = Bridge != null ? Bridge.CooldownMul(actorCharIdx) : 1f;
            float noiseMul = Bridge != null ? Bridge.NoiseMul(actorCharIdx) : 1f;
            bool killLocked = Bridge != null && targetCharIdx >= 0 && Bridge.IsKillLocked(actorCharIdx, targetCharIdx);

            bool targetArmored = false;
            bool hasTargetRig = false;
            bool targetUnconscious = false;
            if (Pool != null && targetEntityId >= 0)
            {
                CharacterViewRig tr = Pool.FindByEntityId(targetEntityId);
                if (tr != null)
                {
                    hasTargetRig = true;
                    targetArmored = tr.IsArmored;
                    targetUnconscious = tr.IsUnconscious;
                }
            }

            if (action == UniversalActionId.SimpleTakedown && Sound != null)
            {
                int gc = Sound.RegisteredGuardCount;
                for (int i = 0; i < gc; i++)
                {
                    GuardAwarenessController g = Sound.GetGuard(i);
                    if (g == null || g.Rig == null) continue;
                    if (targetEntityId >= 0 && g.Rig.EntityId == targetEntityId)
                    {
                        hasTargetRig = true;
                        targetArmored = g.IsArmored || g.Rig.IsArmored;
                        break;
                    }
                    if (targetEntityId < 0 && (g.transform.position - targetPos).sqrMagnitude <= 4.0f)
                    {
                        hasTargetRig = true;
                        targetArmored = g.IsArmored || g.Rig.IsArmored;
                        targetCharIdx = g.GuardCharIdx;
                        targetEntityId = g.Rig.EntityId;
                        break;
                    }
                }
            }

            bool hasPath = CheckPathReachable(actorPos, targetPos, actorRig != null ? actorRig.NavAgent : null);

            OrderLockReason reason;
            OrderStatus status = EvaluateOrderRules(
                actorPos,
                targetPos,
                action,
                hasTargetRig,
                targetArmored,
                targetUnconscious,
                killLocked,
                hasPath,
                cdMul,
                noiseMul,
                out reason);

            return new PlannedOrder
            {
                HasOrder = true,
                SlotIndex = slot,
                ActorCharIdx = actorCharIdx,
                Action = action,
                TargetPos = targetPos,
                TargetEntityId = targetEntityId,
                TargetCharIdx = targetCharIdx,
                Status = status,
                ReasonCode = reason,
                CooldownMul = cdMul,
                NoiseMul = noiseMul
            };
        }

        /// <summary>
        /// Pure deterministic rule evaluator (also invoked directly by Phase2SmokeChecks).
        /// </summary>
        public static OrderStatus EvaluateOrderRules(
            Vector3 actorPos,
            Vector3 targetPos,
            UniversalActionId action,
            bool hasTargetRig,
            bool targetArmored,
            bool targetUnconscious,
            bool killLocked,
            bool hasPath,
            float cooldownMul,
            float noiseMul,
            out OrderLockReason reason)
        {
            reason = OrderLockReason.None;

            float distSq = (targetPos - actorPos).sqrMagnitude;
            if (distSq > MaxOrderRange * MaxOrderRange)
            {
                reason = OrderLockReason.OutOfRange;
                return OrderStatus.RedLocked;
            }

            if (action == UniversalActionId.SimpleTakedown)
            {
                if (killLocked)
                {
                    reason = OrderLockReason.KillLocked;
                    return OrderStatus.RedLocked;
                }
                if (targetArmored)
                {
                    reason = OrderLockReason.ArmoredTarget;
                    return OrderStatus.RedLocked;
                }
                if (!hasTargetRig)
                {
                    reason = OrderLockReason.InvalidTarget;
                    return OrderStatus.RedLocked;
                }
            }
            else if (action == UniversalActionId.BindAndGag || action == UniversalActionId.DragAndHideBody)
            {
                if (!hasTargetRig || !targetUnconscious)
                {
                    reason = OrderLockReason.InvalidTarget;
                    return OrderStatus.RedLocked;
                }
            }

            if (!hasPath)
            {
                reason = OrderLockReason.NoPath;
                return OrderStatus.RedLocked;
            }

            return ClassifyModifiers(true, cooldownMul, noiseMul);
        }

        private void HandlePlanningInputs()
        {
            if (Input.ToggleSlowMoPressed)
            {
                ToggleSlowMo();
            }

            if (Input.SelectSlot1Pressed) _selectedSlot = 0;
            else if (Input.SelectSlot2Pressed) _selectedSlot = 1;
            else if (Input.SelectSlot3Pressed) _selectedSlot = 2;

            float cycle = Input.CycleOrderAction;
            if (Mathf.Abs(cycle) > 0.25f && _cycleCooldown <= 0f)
            {
                int dir = cycle > 0f ? 1 : -1;
                int next = ((int)_selectedAction + dir) % UniversalActionExecutor.ActionCount;
                if (next < 0) next += UniversalActionExecutor.ActionCount;
                _selectedAction = (UniversalActionId)next;
                _cycleCooldown = 0.16f;
            }

            if (Input.CancelOrderPressed)
            {
                CancelOrder(_selectedSlot);
            }

            if (Input.SelectAndOrderPressed)
            {
                TryQueueFromPointer(Input.PointerPosition);
            }

            if (Input.ExecuteSyncPressed)
            {
                ExecuteSyncedOrders();
            }
        }

        private void TryQueueFromPointer(Vector2 screenPos)
        {
            if (PickCamera == null) return;
            Ray ray = PickCamera.ScreenPointToRay(new Vector3(screenPos.x, screenPos.y, 0f));
            int hits = Physics.RaycastNonAlloc(ray, _pickHits, 120f, ~0, QueryTriggerInteraction.Ignore);
            if (hits <= 0) return;

            float bestDist = float.MaxValue;
            int bestIdx = -1;
            for (int i = 0; i < hits; i++)
            {
                if (_pickHits[i].distance < bestDist)
                {
                    bestDist = _pickHits[i].distance;
                    bestIdx = i;
                }
            }
            if (bestIdx < 0) return;

            RaycastHit hit = _pickHits[bestIdx];
            CharacterViewRig targetRig = hit.collider != null ? hit.collider.GetComponentInParent<CharacterViewRig>() : null;
            int entityId = targetRig != null ? targetRig.EntityId : -1;
            int charIdx = targetRig != null ? targetRig.CharIdx : -1;
            Vector3 targetPos = targetRig != null ? targetRig.transform.position : hit.point;

            QueueOrder(_selectedSlot, _selectedAction, targetPos, entityId, charIdx);
        }

        private void RefreshPreviewLines()
        {
            if (PreviewRenderer == null) return;
            for (int i = 0; i < MaxPartySlots; i++)
            {
                if (!_orders[i].HasOrder)
                {
                    PreviewRenderer.ClearLine(i);
                    continue;
                }
                CharacterViewRig actor = Party != null ? Party.GetSlotRig(i) : null;
                Vector3 start = actor != null ? actor.transform.position : transform.position;
                PreviewRenderer.SetOrderLine(i, true, start, _orders[i].TargetPos, _orders[i].Status);
            }
        }

        private void TickPendingArrivalActions()
        {
            for (int i = 0; i < MaxPartySlots; i++)
            {
                if (!_pendingArrivalAction[i]) continue;
                CharacterViewRig actor = Party != null ? Party.GetSlotRig(i) : null;
                if (actor == null || !actor.IsActive || actor.IsDying)
                {
                    _pendingArrivalAction[i] = false;
                    continue;
                }

                float dSq = (actor.transform.position - _orders[i].TargetPos).sqrMagnitude;
                if (dSq <= ArrivalExecuteRadius * ArrivalExecuteRadius)
                {
                    _pendingArrivalAction[i] = false;
                    if (ActionExecutor != null)
                    {
                        ActionFailureReason reason;
                        ActionExecutor.TryExecuteAction(actor, _orders[i].Action, _orders[i].TargetPos, _orders[i].TargetEntityId, true, out reason);
                    }
                    _orders[i].HasOrder = false;
                }
            }
        }

        private bool CheckPathReachable(Vector3 start, Vector3 end, NavMeshAgent agent)
        {
            if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
            {
                return true;
            }
            if (_reusablePath == null)
            {
                _reusablePath = new NavMeshPath();
            }
            return NavMesh.CalculatePath(start, end, NavMesh.AllAreas, _reusablePath)
                && _reusablePath.status == NavMeshPathStatus.PathComplete;
        }
    }
}
