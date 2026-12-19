using Core.Data;
using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
    public enum RecoveryKind : byte
    {
        SafeHaven = 0,
        Hospital = 1,
        FriendHouse = 2,
        GangDetention = 3
    }

    public struct DefeatOutcome
    {
        public RecoveryKind Destination;
        public int JumpHours;
        public int EscapedCount;
        public int CapturedCount;
    }

    public sealed class SimBridge : MonoBehaviour
    {
        public static SimBridge Instance { get; private set; }

        [Header("Direct SO Config (Phase 2)")]
        public SimConfigAsset SimConfigData;
        public VillageWhiteboxAsset VillageData;
        [Tooltip("Optional multi-village list for Phase 4 travel. If null/len<2, a default Village 2 (River Port) node is appended at runtime.")]
        public VillageWhiteboxAsset[] WorldVillages;
        public SkillCatalogAsset SkillCatalog;
        public GreyboxMaterialPalette MaterialPalette;
        public TextAsset[] JsonConfigs;

        private IConfigProvider _configProvider;
        private SimWorld _world;
        private SimScheduler _scheduler;
        private readonly PresentationEventBus _bus = new PresentationEventBus();

        private SimConfigAsset _runtimeSimConfig;
        private VillageWhiteboxAsset _runtimeVillage;
        private SkillCatalogAsset _runtimeSkills;

        private CharacterRecord _emptyChar;
        private PlayerRelationRecord _emptyRelation;
        private BlockedGoal _emptyGoal;
        private WorldNodeRecord _emptyNode;
        private bool _initialized;
        public const float MinDebugTimeMultiplier = 1f;
        public const float MaxDebugTimeMultiplier = 300f;
        private static readonly float[] DebugTimePresets = new float[] { 1f, 10f, 60f, 240f };

        private bool _isPlanningMode;
        private bool _isSlowMo5Pct;
        [SerializeField, Range(MinDebugTimeMultiplier, MaxDebugTimeMultiplier)]
        private float _debugTimeMultiplier = 1f;
        private bool _wasInJump;
        private JumpReason _activeJumpReason;
        private RecoveryKind _lastDefeatDestination;

        public IConfigProvider ConfigProvider
        {
            get { return _configProvider; }
        }

        public SimWorld World
        {
            get { return _world; }
        }

        public SimScheduler Scheduler
        {
            get { return _scheduler; }
        }

        public PresentationEventBus Bus
        {
            get { return _bus; }
        }

        public const int DefaultPlayerCoins = 25;
        public const int DefaultSupplyCount = 2;
        public const ushort DefaultInterVillageTravelMinutes = 180;
        private int _crossVillageRumorCount;

        // Static cross-scene handoff buffer (avoids DontDestroyOnLoad duplicate SimBridges).
        private static SnapshotBuffer _pendingTravelSnapshot;
        private static int _pendingTravelNode = -1;
        private static int _pendingCrossRumors;
        private static int _pendingPlayerCoins = DefaultPlayerCoins;
        private static int _pendingSupplyCount = DefaultSupplyCount;
        private static int _pendingCurrentChapter;
        private static int _pendingClueUnlockMask;
        private static bool _hasPendingPlayerState;

        // Restored per-instance copy so Awake/Start consumers can read saved state after ClearPendingTravelTransfer().
        private int _savedPlayerCoins = DefaultPlayerCoins;
        private int _savedSupplyCount = DefaultSupplyCount;
        private int _savedCurrentChapter;
        private int _savedClueUnlockMask;
        private bool _hasSavedPlayerState;

        public static bool HasPendingTravelTransfer
        {
            get { return _pendingTravelSnapshot != null && _pendingTravelNode >= 0; }
        }

        public static void ClearPendingTravelTransfer()
        {
            _pendingTravelSnapshot = null;
            _pendingTravelNode = -1;
            _pendingCrossRumors = 0;
            _pendingPlayerCoins = DefaultPlayerCoins;
            _pendingSupplyCount = DefaultSupplyCount;
            _pendingCurrentChapter = 0;
            _pendingClueUnlockMask = 0;
            _hasPendingPlayerState = false;
        }

        public bool HasSavedPlayerState
        {
            get { return _hasSavedPlayerState; }
        }

        public int SavedPlayerCoins
        {
            get { return _savedPlayerCoins; }
        }

        public int SavedSupplyCount
        {
            get { return _savedSupplyCount; }
        }

        public int SavedCurrentChapter
        {
            get { return _savedCurrentChapter; }
        }

        public int SavedClueUnlockMask
        {
            get { return _savedClueUnlockMask; }
        }

        public int GetPendingOrSavedCoins()
        {
            if (_hasPendingPlayerState) return _pendingPlayerCoins;
            if (_hasSavedPlayerState) return _savedPlayerCoins;
            return DefaultPlayerCoins;
        }

        public int GetPendingOrSavedSupplies()
        {
            if (_hasPendingPlayerState) return _pendingSupplyCount;
            if (_hasSavedPlayerState) return _savedSupplyCount;
            return DefaultSupplyCount;
        }

        public void GetPendingOrSavedChapter(out int chapter, out int clueMask)
        {
            if (_hasPendingPlayerState)
            {
                chapter = _pendingCurrentChapter;
                clueMask = _pendingClueUnlockMask;
                return;
            }
            if (_hasSavedPlayerState)
            {
                chapter = _savedCurrentChapter;
                clueMask = _savedClueUnlockMask;
                return;
            }
            chapter = 0;
            clueMask = 0;
        }

        public void SavePlayerMetaState(int coins, int supplies, int chapter, int clueMask)
        {
            _savedPlayerCoins = coins;
            _savedSupplyCount = supplies;
            _savedCurrentChapter = chapter;
            _savedClueUnlockMask = clueMask;
            _hasSavedPlayerState = true;
        }

        public int CrossVillageRumorCount
        {
            get { return _crossVillageRumorCount; }
        }

        public bool IsInitialized
        {
            get { return _initialized; }
        }

        public bool IsPlanningMode
        {
            get { return _isPlanningMode; }
        }

        public bool IsSlowMo5Pct
        {
            get { return _isSlowMo5Pct; }
        }

        public SimClock Clock
        {
            get { return _world != null ? _world.Clock : default(SimClock); }
        }

        public int DayNumber
        {
            get { return _world != null ? _world.Clock.Day + 1 : 1; }
        }

        public int MinuteOfDay
        {
            get { return _world != null ? _world.Clock.MinuteOfDay : 0; }
        }

        public string CurrentDayPhase
        {
            get
            {
                int m = MinuteOfDay;
                if (m >= 300 && m < 480) return "Dawn";
                if (m >= 480 && m < 1020) return "Day";
                if (m >= 1020 && m < 1200) return "Dusk";
                return "Night";
            }
        }

        public float DebugTimeMultiplier
        {
            get { return _debugTimeMultiplier; }
            set { _debugTimeMultiplier = Mathf.Clamp(value, MinDebugTimeMultiplier, MaxDebugTimeMultiplier); }
        }

        public float CycleDebugTimeMultiplier()
        {
            float cur = _debugTimeMultiplier;
            for (int i = 0; i < DebugTimePresets.Length; i++)
            {
                if (cur < DebugTimePresets[i] - 0.5f)
                {
                    _debugTimeMultiplier = DebugTimePresets[i];
                    return _debugTimeMultiplier;
                }
                if (Mathf.Abs(cur - DebugTimePresets[i]) <= 0.5f)
                {
                    _debugTimeMultiplier = DebugTimePresets[(i + 1) % DebugTimePresets.Length];
                    return _debugTimeMultiplier;
                }
            }
            _debugTimeMultiplier = DebugTimePresets[0];
            return _debugTimeMultiplier;
        }

        public float CurrentSunAngle()
        {
            float m = _world != null ? (_world.Clock.MinuteOfDay + Mathf.Clamp01((float)_world.Clock.Accum)) : 720f;
            float s = Mathf.Sin(((m - 360f) / 1440f) * Mathf.PI * 2f);
            return s >= 0f ? Mathf.Lerp(18f, 68f, s) : Mathf.Lerp(18f, 10f, -s);
        }

        public float TimeScale
        {
            get { return _world != null ? _world.Clock.Scale : 1f; }
        }

        public int ActiveNodeIndex
        {
            get { return _scheduler != null ? _scheduler.ActiveNode : 0; }
        }

        public int CharacterCount
        {
            get { return _world != null ? _world.CharacterCount : 0; }
        }

        public int EdgeCount
        {
            get { return _world != null ? _world.EdgeCount : 0; }
        }

        public int NodeCount
        {
            get { return _world != null ? _world.NodeCount : 0; }
        }

        public bool IsInJump
        {
            get { return _world != null && _world.Clock.InJump; }
        }

        public RecoveryKind LastDefeatDestination
        {
            get { return _lastDefeatDestination; }
        }

        public float EffectiveDt(float unscaledDt)
        {
            if (unscaledDt <= 0f)
            {
                return 0f;
            }
            return unscaledDt * TimeScale;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[SimBridge] Duplicate SimBridge detected on " + name);
                return;
            }

            Instance = this;
            InitializeIfNeeded();
        }

        public void InitializeIfNeeded()
        {
            if (_initialized)
            {
                return;
            }

            SimConfigAsset simAsset = SimConfigData;
            if (simAsset == null)
            {
                _runtimeSimConfig = SimConfigAsset.CreateRuntimeDefault();
                simAsset = _runtimeSimConfig;
            }

            VillageWhiteboxAsset villageAsset = VillageData;
            if (villageAsset == null)
            {
                _runtimeVillage = VillageWhiteboxAsset.CreateRuntimeDefault();
                villageAsset = _runtimeVillage;
            }

            SkillCatalogAsset skillAsset = SkillCatalog;
            if (skillAsset == null)
            {
                _runtimeSkills = SkillCatalogAsset.CreateRuntimeDefault();
                skillAsset = _runtimeSkills;
            }

            _configProvider = new DirectConfigProvider(simAsset, villageAsset, skillAsset, MaterialPalette, JsonConfigs);

            SimConfig cfg = simAsset.ToSimConfig();
            NodeSeed[] playable;
            WorldLink[] links;
            int linkCount;
            if (WorldVillages != null && WorldVillages.Length >= 2)
            {
                playable = new NodeSeed[WorldVillages.Length];
                for (int i = 0; i < WorldVillages.Length; i++)
                {
                    VillageWhiteboxAsset va = WorldVillages[i] != null ? WorldVillages[i] : villageAsset;
                    playable[i] = va.ToNodeSeed();
                }
                linkCount = playable.Length - 1;
                links = new WorldLink[linkCount];
                for (int i = 0; i < linkCount; i++)
                {
                    links[i] = new WorldLink
                    {
                        A = (short)i,
                        B = (short)(i + 1),
                        TravelMinutes = DefaultInterVillageTravelMinutes,
                        Danger = 1,
                        Flags = 0
                    };
                }
            }
            else
            {
                // Phase 5 Batch 3: 6 playable villages connected in a non-linear graph
                // without modifying Whitebox_Village01.unity.
                NodeSeed v1 = villageAsset.ToNodeSeed();
                playable = new NodeSeed[6]
                {
                    v1,
                    new NodeSeed { PersistentNodeId = v1.PersistentNodeId + 1, EraId = v1.EraId, MapX = v1.MapX + 24f, MapY = v1.MapY + 14f, ResidentCount = 48, P0 = 55f, P1 = 50f, P2 = 75f, P3 = 60f, P4 = 80f, P5 = 65f },
                    new NodeSeed { PersistentNodeId = v1.PersistentNodeId + 2, EraId = v1.EraId, MapX = v1.MapX - 20f, MapY = v1.MapY + 26f, ResidentCount = 44, P0 = 60f, P1 = 70f, P2 = 85f, P3 = 45f, P4 = 45f, P5 = 50f },
                    new NodeSeed { PersistentNodeId = v1.PersistentNodeId + 3, EraId = v1.EraId, MapX = v1.MapX + 12f, MapY = v1.MapY + 40f, ResidentCount = 52, P0 = 85f, P1 = 90f, P2 = 60f, P3 = 65f, P4 = 70f, P5 = 35f },
                    new NodeSeed { PersistentNodeId = v1.PersistentNodeId + 4, EraId = v1.EraId, MapX = v1.MapX - 36f, MapY = v1.MapY + 48f, ResidentCount = 42, P0 = 50f, P1 = 45f, P2 = 70f, P3 = 75f, P4 = 55f, P5 = 40f },
                    new NodeSeed { PersistentNodeId = v1.PersistentNodeId + 5, EraId = v1.EraId, MapX = v1.MapX + 34f, MapY = v1.MapY + 60f, ResidentCount = 46, P0 = 65f, P1 = 60f, P2 = 65f, P3 = 55f, P4 = 85f, P5 = 85f }
                };

                links = new WorldLink[7]
                {
                    new WorldLink { A = 0, B = 1, TravelMinutes = 180, Danger = 1, Flags = 0 },
                    new WorldLink { A = 0, B = 2, TravelMinutes = 240, Danger = 2, Flags = 0 },
                    new WorldLink { A = 1, B = 3, TravelMinutes = 210, Danger = 2, Flags = 0 },
                    new WorldLink { A = 2, B = 3, TravelMinutes = 150, Danger = 2, Flags = 0 },
                    new WorldLink { A = 2, B = 4, TravelMinutes = 180, Danger = 1, Flags = 0 },
                    new WorldLink { A = 3, B = 5, TravelMinutes = 240, Danger = 3, Flags = 0 },
                    new WorldLink { A = 4, B = 5, TravelMinutes = 195, Danger = 2, Flags = 0 }
                };
                linkCount = links.Length;
            }

            _world = SimWorld.Create(in cfg, villageAsset.WorldSeed, playable, null, links, linkCount);
            _scheduler = new SimScheduler(_world);
            _scheduler.SetActiveNode(0);
            _crossVillageRumorCount = 0;

            if (HasPendingTravelTransfer)
            {
                _pendingTravelSnapshot.RestoreInto(_world);
                int targetNode = _pendingTravelNode;
                if (targetNode < 0 || targetNode >= _world.NodeCount)
                {
                    targetNode = 0;
                }
                _scheduler.SetActiveNode(targetNode);
                _crossVillageRumorCount = _pendingCrossRumors;
                if (_hasPendingPlayerState)
                {
                    _savedPlayerCoins = _pendingPlayerCoins;
                    _savedSupplyCount = _pendingSupplyCount;
                    _savedCurrentChapter = _pendingCurrentChapter;
                    _savedClueUnlockMask = _pendingClueUnlockMask;
                    _hasSavedPlayerState = true;
                }
                ClearPendingTravelTransfer();
            }
            else if (_world.Clock.Tick == 0L)
            {
                // Fresh campaign starts at 06:30 Dawn (safe daylight with living villagers waking up).
                _world.Clock.RequestJump(390, JumpReason.None);
                _scheduler.CatchUp(int.MaxValue);
            }

            _emptyChar = default(CharacterRecord);
            _emptyChar.CharacterId = -1;
            _emptyRelation = default(PlayerRelationRecord);
            _emptyRelation.Clue0 = -1;
            _emptyRelation.Clue1 = -1;
            _emptyRelation.Clue2 = -1;
            _emptyRelation.Clue3 = -1;
            _emptyGoal = default(BlockedGoal);
            _emptyGoal.GoalDefId = -1;
            _emptyNode = default(WorldNodeRecord);
            _emptyNode.PersistentNodeId = -1;

            _isPlanningMode = false;
            _isSlowMo5Pct = false;
            _wasInJump = false;
            _activeJumpReason = JumpReason.None;
            _lastDefeatDestination = RecoveryKind.SafeHaven;
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (_world.Clock.InJump)
            {
                if (!_wasInJump)
                {
                    _wasInJump = true;
                    _activeJumpReason = _world.Clock.Jump;
                }
                bool finished = _scheduler.CatchUp(_world.Config.CatchUpStepsPerFrame);
                if (finished && !_world.Clock.InJump)
                {
                    JumpReason completedReason = _activeJumpReason;
                    _wasInJump = false;
                    _activeJumpReason = JumpReason.None;
                    if (completedReason == JumpReason.Defeat)
                    {
                        PresentationEvent evt = new PresentationEvent
                        {
                            Kind = PresentationEventKind.DefeatJumpCompleted,
                            ActorCharIdx = SimCommands.PlayerActorId,
                            TargetCharIdx = -1,
                            AuxInt = (int)_lastDefeatDestination,
                            Value = 0f,
                            WorldPos = Vector3.zero,
                            SimTick = _world.Clock.Tick
                        };
                        _bus.Publish(in evt);
                    }
                    else if (completedReason == JumpReason.Travel)
                    {
                        PresentationEvent evt = new PresentationEvent
                        {
                            Kind = PresentationEventKind.TravelCompleted,
                            ActorCharIdx = SimCommands.PlayerActorId,
                            TargetCharIdx = _scheduler.ActiveNode,
                            AuxInt = _scheduler.ActiveNode,
                            Value = 0f,
                            WorldPos = Vector3.zero,
                            SimTick = _world.Clock.Tick
                        };
                        _bus.Publish(in evt);
                    }
                    else if (completedReason == JumpReason.Rest)
                    {
                        PresentationEvent evt = new PresentationEvent
                        {
                            Kind = PresentationEventKind.RestCompleted,
                            ActorCharIdx = SimCommands.PlayerActorId,
                            TargetCharIdx = _scheduler.ActiveNode,
                            AuxInt = _scheduler.ActiveNode,
                            Value = 0f,
                            WorldPos = Vector3.zero,
                            SimTick = _world.Clock.Tick
                        };
                        _bus.Publish(in evt);
                    }
                }
            }
            else
            {
                double dt = Time.unscaledDeltaTime;
                if (!_isPlanningMode && _debugTimeMultiplier > 1f)
                {
                    dt *= _debugTimeMultiplier;
                }
                _scheduler.Frame(dt);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_runtimeSimConfig != null)
            {
                DestroyImmediateOrRuntime(_runtimeSimConfig);
                _runtimeSimConfig = null;
            }

            if (_runtimeVillage != null)
            {
                DestroyImmediateOrRuntime(_runtimeVillage);
                _runtimeVillage = null;
            }

            if (_runtimeSkills != null)
            {
                DestroyImmediateOrRuntime(_runtimeSkills);
                _runtimeSkills = null;
            }
        }

        private static void DestroyImmediateOrRuntime(Object obj)
        {
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        public void SetPlanningMode(bool active, bool slowMo5Pct)
        {
            InitializeIfNeeded();

            _isPlanningMode = active;
            _isSlowMo5Pct = active && slowMo5Pct;

            float factor = active ? (slowMo5Pct ? _world.Config.PlanningSlowFactor : 0f) : 1f;
            SimCommands.SetTimeMode(_scheduler, factor);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.PlanningModeChanged,
                ActorCharIdx = -1,
                TargetCharIdx = -1,
                AuxInt = active ? 1 : 0,
                Value = factor,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
        }

        public void CommandInteract(int c, float delta)
        {
            InitializeIfNeeded();
            SimCommands.PlayerInteract(_scheduler, c, delta);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.ActionCompleted,
                ActorCharIdx = SimCommands.PlayerActorId,
                TargetCharIdx = c,
                AuxInt = 0,
                Value = delta,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
        }

        public void CommandReportWitness(int witness, in Vec4f action, float alpha, float sev, bool actorKnown)
        {
            InitializeIfNeeded();
            SimCommands.ReportPlayerAction(_scheduler, _scheduler.ActiveNode, witness, in action, alpha, sev, actorKnown);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.WitnessReported,
                ActorCharIdx = SimCommands.PlayerActorId,
                TargetCharIdx = witness,
                AuxInt = actorKnown ? 1 : 0,
                Value = sev,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
        }

        public void CommandDefeat(BreachKind kind, short zone)
        {
            CommandDefeat(kind, zone, -1);
        }

        public void CommandDefeat(BreachKind kind, short zone, int byCharacterId)
        {
            InitializeIfNeeded();
            BreachReport report = new BreachReport
            {
                Kind = (byte)kind,
                Pad = 0,
                Zone = zone,
                ByCharacterId = byCharacterId,
                Tick = _world.Clock.Tick
            };
            SimCommands.PlayerDefeated(_scheduler, _scheduler.ActiveNode, in report);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.PlayerDefeated,
                ActorCharIdx = byCharacterId,
                TargetCharIdx = SimCommands.PlayerActorId,
                AuxInt = (int)kind,
                Value = zone,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
        }

        public ref readonly CharacterRecord GetCharacter(int c)
        {
            if (_world != null && c >= 0 && c < _world.CharacterCount)
            {
                return ref _world.Characters[c];
            }
            return ref _emptyChar;
        }

        public ref readonly WorldNodeRecord GetActiveNode()
        {
            if (_world != null && _scheduler != null)
            {
                int node = _scheduler.ActiveNode;
                if (node >= 0 && node < _world.NodeCount)
                {
                    return ref _world.Nodes[node];
                }
            }
            return ref _emptyNode;
        }

        public ref readonly WorldNodeRecord GetNode(int nodeIdx)
        {
            if (_world != null && nodeIdx >= 0 && nodeIdx < _world.NodeCount)
            {
                return ref _world.Nodes[nodeIdx];
            }
            return ref _emptyNode;
        }

        public int GetTravelMinutes(int fromNode, int toNode)
        {
            if (_scheduler == null || _world == null) return -1;
            return _scheduler.TravelMinutes(fromNode, toNode);
        }

        public void GetNodeCharacterRange(int nodeIdx, out int start, out int end)
        {
            start = 0;
            end = 0;
            if (_world == null || nodeIdx < 0 || nodeIdx >= _world.NodeCount) return;

            ref WorldNodeRecord node = ref _world.Nodes[nodeIdx];
            if (node.CharBlockStart < 0) return;

            start = node.CharBlockStart;
            end = start + SimWorld.SlotsPerPlayableNode;
            if (end > _world.CharacterCount) end = _world.CharacterCount;
        }

        public bool CommandTravel(int targetNodeIdx)
        {
            InitializeIfNeeded();
            if (_world == null || _scheduler == null) return false;
            if (targetNodeIdx < 0 || targetNodeIdx >= _world.NodeCount) return false;
            if (targetNodeIdx == _scheduler.ActiveNode) return false;

            int fromNode = _scheduler.ActiveNode;
            int mins = _scheduler.TravelMinutes(fromNode, targetNodeIdx);
            if (mins < 0) return false;

            SimCommands.BeginTravel(_scheduler, targetNodeIdx);
            _wasInJump = _world.Clock.InJump;
            _activeJumpReason = _world.Clock.Jump;

            PresentationEvent startEvt = new PresentationEvent
            {
                Kind = PresentationEventKind.TravelStarted,
                ActorCharIdx = SimCommands.PlayerActorId,
                TargetCharIdx = targetNodeIdx,
                AuxInt = fromNode,
                Value = mins,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in startEvt);

            if (!_world.Clock.InJump)
            {
                PresentationEvent doneEvt = new PresentationEvent
                {
                    Kind = PresentationEventKind.TravelCompleted,
                    ActorCharIdx = SimCommands.PlayerActorId,
                    TargetCharIdx = targetNodeIdx,
                    AuxInt = targetNodeIdx,
                    Value = mins,
                    WorldPos = Vector3.zero,
                    SimTick = _world.Clock.Tick
                };
                _bus.Publish(in doneEvt);
            }
            return true;
        }

        public bool CommandDispatchCrossVillageRumor(int sourceNodeIdx, int targetNodeIdx, in Vec4f ethicsDelta, float severity)
        {
            InitializeIfNeeded();
            if (_world == null || targetNodeIdx < 0 || targetNodeIdx >= _world.NodeCount) return false;

            GetNodeCharacterRange(targetNodeIdx, out int start, out int end);
            if (end <= start) return false;

            InfoPacket pkt = new InfoPacket
            {
                ActorId = SimCommands.PlayerActorId,
                AttributedActorId = SimCommands.PlayerActorId,
                VictimId = -1,
                Node = (short)sourceNodeIdx,
                EventType = 40,
                Hops = 1,
                Severity = severity,
                Alpha = 1.0f,
                Confidence = 0.72f,
                Action = ethicsDelta,
                OriginTick = _world.Clock.Tick
            };

            int pIdx = RumorPropagation.Emit(_world, in pkt);
            if (pIdx < 0) return false;

            int seeded = 0;
            for (int c = start; c < end && seeded < 4; c++)
            {
                if (_world.Characters[c].Life != (byte)LifeState.Alive) continue;
                int rBase = SimWorld.RumorBase(c);
                int slot = _world.Characters[c].RumorCount % SimWorld.RumorSlots;
                _world.Rumors[rBase + slot] = new TransientRumor
                {
                    PacketIndex = pIdx,
                    SubjectId = SimCommands.PlayerActorId,
                    Confidence = 0.72f,
                    HeardTick = _world.Clock.Tick,
                    EventType = pkt.EventType,
                    Hops = 1,
                    Pad = 0
                };
                if (_world.Characters[c].RumorCount < SimWorld.RumorSlots)
                {
                    _world.Characters[c].RumorCount++;
                }

                ref PlayerRelationRecord rel = ref _world.PlayerRelations[c];
                rel.PerceivedEthics.X = SimMath.Clamp(rel.PerceivedEthics.X + ethicsDelta.X * 0.72f, -1f, 1f);
                rel.PerceivedEthics.Y = SimMath.Clamp(rel.PerceivedEthics.Y + ethicsDelta.Y * 0.72f, -1f, 1f);
                rel.PerceivedEthics.Z = SimMath.Clamp(rel.PerceivedEthics.Z + ethicsDelta.Z * 0.72f, -1f, 1f);
                rel.PerceivedEthics.W = SimMath.Clamp(rel.PerceivedEthics.W + ethicsDelta.W * 0.72f, -1f, 1f);
                seeded++;
            }

            ref WorldNodeRecord dstNode = ref _world.Nodes[targetNodeIdx];
            dstNode.RepTrust = SimMath.Clamp(dstNode.RepTrust + (ethicsDelta.X + ethicsDelta.Z) * 8.0f * severity, -100f, 100f);
            dstNode.RepFear = SimMath.Clamp(dstNode.RepFear + (-ethicsDelta.Y) * 10.0f * severity, 0f, 100f);

            _crossVillageRumorCount++;

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.CourierRumorDispatched,
                ActorCharIdx = sourceNodeIdx,
                TargetCharIdx = targetNodeIdx,
                AuxInt = seeded,
                Value = severity,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
            return seeded > 0;
        }

        public void ComputeDoubleFaceSummary(
            int nodeA,
            int nodeB,
            out float repTrustA,
            out float repFearA,
            out float repTrustB,
            out float repFearB,
            out Vec4f avgEthicsA,
            out Vec4f avgEthicsB,
            out float deltaNorm,
            out int crossRumors)
        {
            repTrustA = 0f; repFearA = 0f; repTrustB = 0f; repFearB = 0f;
            avgEthicsA = default(Vec4f);
            avgEthicsB = default(Vec4f);
            deltaNorm = 0f;
            crossRumors = _crossVillageRumorCount;

            if (_world == null) return;

            if (nodeA >= 0 && nodeA < _world.NodeCount)
            {
                repTrustA = _world.Nodes[nodeA].RepTrust;
                repFearA = _world.Nodes[nodeA].RepFear;
                avgEthicsA = ComputeAvgPerceivedEthics(nodeA);
            }
            if (nodeB >= 0 && nodeB < _world.NodeCount)
            {
                repTrustB = _world.Nodes[nodeB].RepTrust;
                repFearB = _world.Nodes[nodeB].RepFear;
                avgEthicsB = ComputeAvgPerceivedEthics(nodeB);
            }

            float dx = avgEthicsA.X - avgEthicsB.X;
            float dy = avgEthicsA.Y - avgEthicsB.Y;
            float dz = avgEthicsA.Z - avgEthicsB.Z;
            float dw = avgEthicsA.W - avgEthicsB.W;
            deltaNorm = Mathf.Sqrt(dx * dx + dy * dy + dz * dz + dw * dw);
        }

        private Vec4f ComputeAvgPerceivedEthics(int nodeIdx)
        {
            GetNodeCharacterRange(nodeIdx, out int start, out int end);
            float sx = 0f, sy = 0f, sz = 0f, sw = 0f;
            int cnt = 0;
            for (int c = start; c < end; c++)
            {
                if (_world.Characters[c].Life == (byte)LifeState.Dead) continue;
                Vec4f e = _world.PlayerRelations[c].PerceivedEthics;
                sx += e.X; sy += e.Y; sz += e.Z; sw += e.W;
                cnt++;
            }
            if (cnt == 0) return default(Vec4f);
            float inv = 1f / cnt;
            return new Vec4f(sx * inv, sy * inv, sz * inv, sw * inv);
        }

        public float CooldownMul(int c)
        {
            if (_world == null || c < 0 || c >= _world.CharacterCount)
            {
                return 1f;
            }
            ref readonly CharacterRecord ch = ref _world.Characters[c];
            return TacticalModifiers.CooldownMultiplier(ch.Fear, ch.Stress);
        }

        public float NoiseMul(int c)
        {
            if (_world == null || c < 0 || c >= _world.CharacterCount)
            {
                return 1f;
            }
            ref readonly CharacterRecord ch = ref _world.Characters[c];
            return TacticalModifiers.NoiseMultiplier(ch.Fear);
        }

        public DefeatOutcome CommandDefeat(
            BreachKind kind,
            short zone,
            RecoveryKind dest,
            float alertPressure = 50f,
            int byCharacterId = -1,
            int[] companionIndices = null,
            int companionCount = 0)
        {
            InitializeIfNeeded();

            int requestedHours;
            switch (dest)
            {
                case RecoveryKind.Hospital:
                    requestedHours = 18;
                    break;
                case RecoveryKind.GangDetention:
                    requestedHours = 24;
                    break;
                default:
                    requestedHours = 12;
                    break;
            }

            int escaped;
            int captured;
            SimCommands.ResolveCompanionDefeatRolls(_scheduler, alertPressure, companionIndices, companionCount, out escaped, out captured);

            BreachReport report = new BreachReport
            {
                Kind = (byte)kind,
                Pad = 0,
                Zone = zone,
                ByCharacterId = byCharacterId,
                Tick = _world.Clock.Tick
            };
            int jumpHours = SimCommands.RequestDefeatJumpHours(_scheduler, _scheduler.ActiveNode, in report, requestedHours);

            _lastDefeatDestination = dest;
            _wasInJump = _world.Clock.InJump;
            _activeJumpReason = JumpReason.Defeat;

            PresentationEvent defeatEvt = new PresentationEvent
            {
                Kind = PresentationEventKind.PlayerDefeated,
                ActorCharIdx = byCharacterId,
                TargetCharIdx = SimCommands.PlayerActorId,
                AuxInt = (int)kind,
                Value = zone,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in defeatEvt);

            PresentationEvent adaptEvt = new PresentationEvent
            {
                Kind = PresentationEventKind.BreachAdapted,
                ActorCharIdx = (int)dest,
                TargetCharIdx = -1,
                AuxInt = (int)kind,
                Value = zone,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in adaptEvt);

            return new DefeatOutcome
            {
                Destination = dest,
                JumpHours = jumpHours,
                EscapedCount = escaped,
                CapturedCount = captured
            };
        }

        public void CaptureSnapshot(SnapshotBuffer dst)
        {
            InitializeIfNeeded();
            if (dst == null)
            {
                return;
            }
            dst.CaptureFrom(_world);
        }

        public bool StageTravelTransfer(int targetNodeIdx)
        {
            int coins = _hasSavedPlayerState ? _savedPlayerCoins : DefaultPlayerCoins;
            int supplies = _hasSavedPlayerState ? _savedSupplyCount : DefaultSupplyCount;
            int chapter = _hasSavedPlayerState ? _savedCurrentChapter : 0;
            int clueMask = _hasSavedPlayerState ? _savedClueUnlockMask : 0;
            return StageTravelTransfer(targetNodeIdx, coins, supplies, chapter, clueMask);
        }

        public bool StageTravelTransfer(int targetNodeIdx, int playerCoins, int supplyCount, int currentChapter, int clueUnlockMask)
        {
            InitializeIfNeeded();
            if (_world == null) return false;
            if (targetNodeIdx < 0 || targetNodeIdx >= _world.NodeCount) return false;

            if (_pendingTravelSnapshot == null)
            {
                _pendingTravelSnapshot = new SnapshotBuffer(_world);
            }
            _pendingTravelSnapshot.CaptureFrom(_world);
            _pendingTravelNode = targetNodeIdx;
            _pendingCrossRumors = _crossVillageRumorCount;
            _pendingPlayerCoins = playerCoins;
            _pendingSupplyCount = supplyCount;
            _pendingCurrentChapter = currentChapter;
            _pendingClueUnlockMask = clueUnlockMask;
            _hasPendingPlayerState = true;
            _savedPlayerCoins = playerCoins;
            _savedSupplyCount = supplyCount;
            _savedCurrentChapter = currentChapter;
            _savedClueUnlockMask = clueUnlockMask;
            _hasSavedPlayerState = true;
            return true;
        }

        public void ApplySnapshot(SnapshotBuffer src)
        {
            InitializeIfNeeded();
            if (src == null)
            {
                return;
            }
            src.RestoreInto(_world);
            _wasInJump = _world.Clock.InJump;
            _activeJumpReason = _world.Clock.Jump;
            if (_scheduler != null)
            {
                int activeNode = _scheduler.ActiveNode;
                if (activeNode < 0 || activeNode >= _world.NodeCount)
                {
                    activeNode = 0;
                }
                _scheduler.SetActiveNode(activeNode);
            }
        }

        public ref readonly PlayerRelationRecord GetPlayerRelation(int c)
        {
            if (_world != null && c >= 0 && c < _world.CharacterCount)
            {
                return ref _world.PlayerRelations[c];
            }
            return ref _emptyRelation;
        }

        public ref readonly BlockedGoal GetGoal(int c)
        {
            if (_world != null && c >= 0 && c < _world.CharacterCount)
            {
                return ref _world.Goals[c];
            }
            return ref _emptyGoal;
        }

        public int CopyIncidentEdges(int c, RelationshipEdge[] dst, int maxCount)
        {
            if (_world == null || dst == null || maxCount <= 0 || c < 0 || c >= _world.CharacterCount)
            {
                return 0;
            }
            int begin = _world.EdgeBegin(c);
            int end = _world.EdgeEnd(c);
            int avail = end - begin;
            if (avail <= 0)
            {
                return 0;
            }
            int count = avail;
            if (count > maxCount) count = maxCount;
            if (count > dst.Length) count = dst.Length;
            for (int i = 0; i < count; i++)
            {
                dst[i] = _world.Edges[begin + i];
            }
            return count;
        }

        public int CopyClueIds(int c, short[] dst, int maxCount)
        {
            if (_world == null || dst == null || maxCount <= 0 || c < 0 || c >= _world.CharacterCount)
            {
                return 0;
            }
            ref readonly PlayerRelationRecord rel = ref _world.PlayerRelations[c];
            int limit = maxCount < dst.Length ? maxCount : dst.Length;
            int n = 0;
            if (rel.Clue0 >= 0 && n < limit) dst[n++] = rel.Clue0;
            if (rel.Clue1 >= 0 && n < limit) dst[n++] = rel.Clue1;
            if (rel.Clue2 >= 0 && n < limit) dst[n++] = rel.Clue2;
            if (rel.Clue3 >= 0 && n < limit) dst[n++] = rel.Clue3;
            return n;
        }

        public int CopyRumors(int c, TransientRumor[] dst, int maxCount)
        {
            if (_world == null || dst == null || maxCount <= 0 || c < 0 || c >= _world.CharacterCount || _world.Rumors == null)
            {
                return 0;
            }
            int rBase = SimWorld.RumorBase(c);
            if (rBase + SimWorld.RumorSlots > _world.Rumors.Length)
            {
                return 0;
            }
            int limit = maxCount < dst.Length ? maxCount : dst.Length;
            int n = 0;
            for (int s = 0; s < SimWorld.RumorSlots && n < limit; s++)
            {
                TransientRumor tr = _world.Rumors[rBase + s];
                if (tr.Confidence > 0f)
                {
                    dst[n++] = tr;
                }
            }
            return n;
        }

        public bool TryGetPacket(int packetIdx, out InfoPacket pkt)
        {
            if (_world != null && _world.Packets != null && packetIdx >= 0 && packetIdx < _world.Packets.Length)
            {
                pkt = _world.Packets[packetIdx];
                return true;
            }
            pkt = default(InfoPacket);
            return false;
        }

        public int CopyMemories(int c, PermanentMemory[] dst, int maxCount)
        {
            if (_world == null || dst == null || maxCount <= 0 || c < 0 || c >= _world.CharacterCount || _world.Memories == null)
            {
                return 0;
            }
            int mBase = SimWorld.MemoryBase(c);
            if (mBase + SimWorld.MemorySlots > _world.Memories.Length)
            {
                return 0;
            }
            int limit = maxCount < dst.Length ? maxCount : dst.Length;
            int n = 0;
            for (int s = 0; s < SimWorld.MemorySlots && n < limit; s++)
            {
                PermanentMemory pm = _world.Memories[mBase + s];
                if (pm.EventId != 0 || pm.Tick != 0)
                {
                    dst[n++] = pm;
                }
            }
            return n;
        }

        public int CopyBlockedGoals(int[] charIndicesDst, int maxCount)
        {
            if (_world == null || charIndicesDst == null || maxCount <= 0)
            {
                return 0;
            }
            int limit = maxCount < charIndicesDst.Length ? maxCount : charIndicesDst.Length;
            int n = 0;
            int cc = _world.CharacterCount;
            for (int c = 0; c < cc && n < limit; c++)
            {
                if (_world.Characters[c].Life == (byte)LifeState.Dead)
                {
                    continue;
                }
                ref readonly BlockedGoal g = ref _world.Goals[c];
                if (g.GoalDefId >= 0 && g.Blocker != (byte)BlockerType.None)
                {
                    charIndicesDst[n++] = c;
                }
            }
            return n;
        }

        public int CopyCompromisedClues(int[] charIndicesDst, short[] clueIdsDst, int maxCount)
        {
            if (_world == null || charIndicesDst == null || clueIdsDst == null || maxCount <= 0)
            {
                return 0;
            }
            int limit = maxCount;
            if (limit > charIndicesDst.Length) limit = charIndicesDst.Length;
            if (limit > clueIdsDst.Length) limit = clueIdsDst.Length;

            int n = 0;
            int cc = _world.CharacterCount;
            for (int c = 0; c < cc && n < limit; c++)
            {
                ref readonly PlayerRelationRecord rel = ref _world.PlayerRelations[c];
                if (rel.Clue0 >= 0 && n < limit) { charIndicesDst[n] = c; clueIdsDst[n] = rel.Clue0; n++; }
                if (rel.Clue1 >= 0 && n < limit) { charIndicesDst[n] = c; clueIdsDst[n] = rel.Clue1; n++; }
                if (rel.Clue2 >= 0 && n < limit) { charIndicesDst[n] = c; clueIdsDst[n] = rel.Clue2; n++; }
                if (rel.Clue3 >= 0 && n < limit) { charIndicesDst[n] = c; clueIdsDst[n] = rel.Clue3; n++; }
            }
            return n;
        }

        public bool HasFriendHouseAvailable(float minSFriend = 60f)
        {
            if (_world == null)
            {
                return false;
            }
            int cc = _world.CharacterCount;
            for (int c = 0; c < cc; c++)
            {
                ref readonly CharacterRecord ch = ref _world.Characters[c];
                if (ch.Life != (byte)LifeState.Alive)
                {
                    continue;
                }
                ref readonly PlayerRelationRecord rel = ref _world.PlayerRelations[c];
                if (rel.Bond != (byte)BondState.Compromised &&
                    rel.Bond != (byte)BondState.Hostile &&
                    rel.LastSFriend >= minSFriend)
                {
                    return true;
                }
            }
            return false;
        }

        public bool IsKillLocked(int actor, int target)
        {
            if (_world == null)
            {
                return false;
            }
            return TacticalModifiers.IsKillLocked(_world, actor, target);
        }

        public float GetVillageEconomyMultiplier(int nodeIdx)
        {
            if (_world == null || nodeIdx < 0 || nodeIdx >= _world.NodeCount)
            {
                return 1f;
            }
            ref readonly WorldNodeRecord n = ref _world.Nodes[nodeIdx];
            float supplyFactor = Mathf.Clamp((n.P2 - 65f) / 100f, -0.25f, 0.25f);
            float stabilityFactor = Mathf.Clamp((n.Stability - 60f) / 200f, -0.15f, 0.20f);
            float trustFactor = Mathf.Clamp(n.RepTrust / 250f, -0.20f, 0.20f);
            float fearFactor = Mathf.Clamp(n.RepFear / 250f, 0f, 0.15f);
            return Mathf.Clamp(1f + supplyFactor + stabilityFactor + trustFactor + fearFactor, 0.6f, 1.6f);
        }

        public void GetVillageStatusSummary(
            int nodeIdx,
            out float stability,
            out bool inVacuum,
            out int vacuumHours,
            out int compromisedCount,
            out int blockedGoalCount,
            out int chronicleCount)
        {
            stability = 0f;
            inVacuum = false;
            vacuumHours = 0;
            compromisedCount = 0;
            blockedGoalCount = 0;
            chronicleCount = 0;

            if (_world == null || nodeIdx < 0 || nodeIdx >= _world.NodeCount)
            {
                return;
            }

            ref readonly WorldNodeRecord node = ref _world.Nodes[nodeIdx];
            stability = node.Stability;
            inVacuum = node.VacuumMinutes > 0;
            vacuumHours = inVacuum ? (node.VacuumMinutes + 59) / 60 : 0;
            chronicleCount = _world.Chronicle != null ? _world.Chronicle.Count : 0;

            GetNodeCharacterRange(nodeIdx, out int start, out int end);
            for (int c = start; c < end; c++)
            {
                ref readonly PlayerRelationRecord rel = ref _world.PlayerRelations[c];
                if (rel.Bond == (byte)BondState.Compromised ||
                    rel.Clue0 >= 0 || rel.Clue1 >= 0 || rel.Clue2 >= 0 || rel.Clue3 >= 0)
                {
                    compromisedCount++;
                }

                if (_world.Characters[c].Life == (byte)LifeState.Dead)
                {
                    continue;
                }

                ref readonly BlockedGoal g = ref _world.Goals[c];
                if (g.GoalDefId >= 0 && g.Blocker != (byte)BlockerType.None && g.Status != (byte)GoalStatus.Done)
                {
                    blockedGoalCount++;
                }
            }
        }

        public bool TryFulfillBlockedGoal(int charIdx, int coinsAvailable, out int costCoins)
        {
            costCoins = 0;
            if (_world == null || charIdx < 0 || charIdx >= _world.CharacterCount)
            {
                return false;
            }

            ref readonly CharacterRecord ch = ref _world.Characters[charIdx];
            if (ch.Life == (byte)LifeState.Dead)
            {
                return false;
            }

            ref BlockedGoal g = ref _world.Goals[charIdx];
            if (g.GoalDefId < 0 || g.Blocker == (byte)BlockerType.None || g.Status == (byte)GoalStatus.Done)
            {
                return false;
            }

            costCoins = g.FundsNeeded > 0 ? g.FundsNeeded : 10;
            if (coinsAvailable < costCoins)
            {
                return false;
            }

            g.GoalDefId = -1;
            g.Blocker = (byte)BlockerType.None;
            g.Status = (byte)GoalStatus.Done;
            g.FundsNeeded = 0;
            g.Progress = 100f;

            int ownerNode = ActiveNodeIndex;
            for (int n = 0; n < _world.NodeCount; n++)
            {
                int ns = _world.Nodes[n].CharBlockStart;
                if (ns >= 0 && charIdx >= ns && charIdx < ns + SimWorld.SlotsPerPlayableNode)
                {
                    ownerNode = n;
                    break;
                }
            }

            ref PlayerRelationRecord rel = ref _world.PlayerRelations[charIdx];
            rel.TDeep = SimMath.Clamp(rel.TDeep + 18f, -100f, 100f);
            rel.IInit = SimMath.Clamp(rel.IInit + 10f, -100f, 100f);
            rel.LastInteractionTick = _world.Clock.Tick;

            float repTrust = 0f;
            if (ownerNode >= 0 && ownerNode < _world.NodeCount)
            {
                _world.Nodes[ownerNode].RepTrust = SimMath.Clamp(_world.Nodes[ownerNode].RepTrust + 6f, -100f, 100f);
                repTrust = _world.Nodes[ownerNode].RepTrust;
            }

            rel.Bond = (byte)FriendshipModel.EvaluateBond(in ch, ref rel, repTrust, in _world.Config);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.ActionCompleted,
                ActorCharIdx = SimCommands.PlayerActorId,
                TargetCharIdx = charIdx,
                AuxInt = costCoins,
                Value = rel.LastSFriend,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
            return true;
        }

        public void RestToMorning()
        {
            InitializeIfNeeded();
            if (_world == null || _scheduler == null) return;
            int min = _world.Clock.MinuteOfDay;
            int target = 360; // 06:00 Dawn
            int delta = min < target ? (target - min) : (1440 - min + target);
            if (delta < 60) delta = 60;
            if (delta > 720) delta = 720;
            SimCommands.Rest(_scheduler, delta);
        }

        public int GetRoleHolderCharIdx(int nodeIdx)
        {
            InitializeIfNeeded();
            if (_world == null || nodeIdx < 0 || nodeIdx >= _world.NodeCount) return -1;
            ref readonly WorldNodeRecord node = ref _world.Nodes[nodeIdx];
            if (node.LeaderId >= 0 && node.LeaderId < _world.CharacterCount)
            {
                ref readonly CharacterRecord ldr = ref _world.Characters[node.LeaderId];
                if (ldr.CharacterId >= 0 && (LifeState)ldr.Life == LifeState.Alive)
                {
                    return node.LeaderId;
                }
            }

            // Role-Based Casting fallback: pick highest-merit living resident as automatic heir.
            GetNodeCharacterRange(nodeIdx, out int start, out int end);
            int bestIdx = -1;
            float bestScore = -9999f;
            for (int c = start; c < end; c++)
            {
                ref readonly CharacterRecord ch = ref _world.Characters[c];
                if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive) continue;
                float score = ch.CBase + (100f - ch.Fear) * 0.25f + (ch.Profession == 0 ? 15f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = c;
                }
            }
            return bestIdx;
        }

        public int FindCompromisedWithEvidence(int nodeIdx, int minPlotProgress)
        {
            InitializeIfNeeded();
            if (_world == null || nodeIdx < 0 || nodeIdx >= _world.NodeCount) return -1;
            GetNodeCharacterRange(nodeIdx, out int start, out int end);
            for (int c = start; c < end; c++)
            {
                if (_world.Characters[c].CharacterId < 0 || (LifeState)_world.Characters[c].Life != LifeState.Alive) continue;
                ref readonly PlayerRelationRecord rel = ref _world.PlayerRelations[c];
                if (rel.Bond == (byte)BondState.Compromised && rel.PlotProgress >= minPlotProgress)
                {
                    return c;
                }
            }
            return -1;
        }

        public int FindCapturedCharacter(int nodeIdx)
        {
            InitializeIfNeeded();
            if (_world == null || nodeIdx < 0 || nodeIdx >= _world.NodeCount) return -1;
            GetNodeCharacterRange(nodeIdx, out int start, out int end);
            for (int c = start; c < end; c++)
            {
                if (_world.Characters[c].CharacterId >= 0 && (LifeState)_world.Characters[c].Life == LifeState.Captured)
                {
                    return c;
                }
            }
            return -1;
        }

        public bool RescueCapturedCharacter(int charIdx)
        {
            InitializeIfNeeded();
            if (_world == null || charIdx < 0 || charIdx >= _world.CharacterCount) return false;
            ref CharacterRecord ch = ref _world.Characters[charIdx];
            if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Captured) return false;

            ch.Life = (byte)LifeState.Alive;
            ch.Fear = SimMath.Clamp(ch.Fear - 25f, 0f, 100f);
            ref PlayerRelationRecord rel = ref _world.PlayerRelations[charIdx];
            rel.TDeep = SimMath.Clamp(rel.TDeep + 25f, -100f, 100f);
            rel.BFaith = SimMath.Clamp(rel.BFaith + 20f, 0f, 100f);
            int owner = ActiveNodeIndex;
            float repTrust = (owner >= 0 && owner < _world.NodeCount) ? _world.Nodes[owner].RepTrust : 0f;
            rel.Bond = (byte)FriendshipModel.EvaluateBond(in ch, ref rel, repTrust, in _world.Config);
            RecordChronicleEvent(20, owner, charIdx, 1);
            return true;
        }

        public bool TryConfrontCompromised(int charIdx)
        {
            InitializeIfNeeded();
            if (_world == null || charIdx < 0 || charIdx >= _world.CharacterCount) return false;
            ref PlayerRelationRecord rel = ref _world.PlayerRelations[charIdx];
            if (rel.Bond != (byte)BondState.Compromised) return false;
            rel.Bond = (byte)BondState.Hostile;
            rel.PlotProgress = 0;
            rel.PPenalty = SimMath.Clamp(rel.PPenalty + 35f, 0f, 100f);
            RecordChronicleEvent(21, ActiveNodeIndex, charIdx, 1);
            return true;
        }

        public void ApplyVillageActionImpact(int nodeIdx, float dGov, float dSec, float dSup, float dHealth, float dInfo, float dUnder, float dTrust, float dFear)
        {
            InitializeIfNeeded();
            if (_world == null || nodeIdx < 0 || nodeIdx >= _world.NodeCount) return;
            ref WorldNodeRecord n = ref _world.Nodes[nodeIdx];
            n.P0 = SimMath.Clamp(n.P0 + dGov, 0f, 100f);
            n.P1 = SimMath.Clamp(n.P1 + dSec, 0f, 100f);
            n.P2 = SimMath.Clamp(n.P2 + dSup, 0f, 100f);
            n.P3 = SimMath.Clamp(n.P3 + dHealth, 0f, 100f);
            n.P4 = SimMath.Clamp(n.P4 + dInfo, 0f, 100f);
            n.P5 = SimMath.Clamp(n.P5 + dUnder, 0f, 100f);
            n.RepTrust = SimMath.Clamp(n.RepTrust + dTrust, -100f, 100f);
            n.RepFear = SimMath.Clamp(n.RepFear + dFear, 0f, 100f);
            n.Stability = (n.P0 + n.P1 + n.P2 + n.P3 + n.P4 + (100f - n.P5)) / 6f;
        }

        public void RecordChronicleEvent(byte kind, int nodeIdx, int subjectId, int value)
        {
            InitializeIfNeeded();
            if (_world == null || _world.Chronicle == null || _world.Chronicle.Entries == null) return;
            WorldChronicle cr = _world.Chronicle;
            if (cr.Entries.Length == 0) return;
            int idx = cr.Head % cr.Entries.Length;
            cr.Entries[idx] = new ChronicleEntry
            {
                Tick = _world.Clock.Tick,
                Kind = kind,
                Pad = 0,
                Node = (short)nodeIdx,
                SubjectId = subjectId,
                Value = value
            };
            cr.Head = (idx + 1) % cr.Entries.Length;
            if (cr.Count < cr.Entries.Length) cr.Count++;
        }

        public void SetEnding(byte endingId)
        {
            InitializeIfNeeded();
            if (_world == null || _world.Chronicle == null) return;
            _world.Chronicle.EndingId = endingId;
        }

        public bool GetLinkDanger(int nodeA, int nodeB, out int danger)
        {
            danger = 1;
            if (_world == null || nodeA < 0 || nodeB < 0) return false;
            for (int i = 0; i < _world.LinkCount; i++)
            {
                ref readonly WorldLink l = ref _world.Links[i];
                if ((l.A == nodeA && l.B == nodeB) || (l.A == nodeB && l.B == nodeA))
                {
                    danger = l.Danger;
                    return true;
                }
            }
            return false;
        }
    }
}
