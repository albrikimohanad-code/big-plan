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

        public const ushort DefaultInterVillageTravelMinutes = 180;
        private int _crossVillageRumorCount;

        // Static cross-scene handoff buffer (avoids DontDestroyOnLoad duplicate SimBridges).
        private static SnapshotBuffer _pendingTravelSnapshot;
        private static int _pendingTravelNode = -1;
        private static int _pendingCrossRumors;

        public static bool HasPendingTravelTransfer
        {
            get { return _pendingTravelSnapshot != null && _pendingTravelNode >= 0; }
        }

        public static void ClearPendingTravelTransfer()
        {
            _pendingTravelSnapshot = null;
            _pendingTravelNode = -1;
            _pendingCrossRumors = 0;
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
                ClearPendingTravelTransfer();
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
    }
}
