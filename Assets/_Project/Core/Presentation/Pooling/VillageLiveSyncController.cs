using Core.Data;
using Core.Simulation;
using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    /// <summary>
    /// One-way live sync from SimBridge into the prewarmed CharacterViewPool (Capacity = 96)
    /// for 40-65 active Village 1 characters (default 48).
    /// - Fixed int[96] slot lookup tables (zero allocations).
    /// - On-screen rigs refresh every 0.15s; off-screen rigs slice at 1.5s (&lt;= 30 chars/frame).
    /// - Movement repaths route strictly through NavPathBudget (MaxPerFrame = 3).
    /// </summary>
    public sealed class VillageLiveSyncController : MonoBehaviour
    {
        public const int MinResidents = 40;
        public const int MaxResidents = 65;
        public const int DefaultTargetResidents = 48;
        public const float OnScreenRefreshInterval = 0.15f;
        public const float OffScreenRefreshInterval = 1.5f;
        public const int MaxOffScreenPerFrame = 30;
        public const float GridHalfExtent = 32f;
        public const float PlayableClamp = 25.5f;
        public const float BoundaryPadding = 4.0f;

        // Active runtime world bounds detected from the baked NavMesh (falls back to ±25.5f).
        public static float ActivePlayableMinX { get; private set; } = -PlayableClamp;
        public static float ActivePlayableMaxX { get; private set; } = PlayableClamp;
        public static float ActivePlayableMinZ { get; private set; } = -PlayableClamp;
        public static float ActivePlayableMaxZ { get; private set; } = PlayableClamp;
        public static float ActivePlayableHalfExtent { get; private set; } = PlayableClamp;
        public static Vector3 ActivePlayableCenter { get; private set; } = Vector3.zero;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public CharacterViewPool Pool;
        public NavPathBudget PathBudget;
        public Camera MainCam;
        public GreyboxMaterialPalette Palette;

        [Header("Population Window")]
        [Range(MinResidents, MaxResidents)]
        public int TargetResidentCount = DefaultTargetResidents;

        private readonly int[] _charToPoolSlot = new int[CharacterViewPool.Capacity];
        private readonly int[] _poolSlotToChar = new int[CharacterViewPool.Capacity];
        private readonly float[] _nextOnScreenTime = new float[CharacterViewPool.Capacity];
        private readonly float[] _nextOffScreenTime = new float[CharacterViewPool.Capacity];
        private readonly ushort[] _lastCellX = new ushort[CharacterViewPool.Capacity];
        private readonly ushort[] _lastCellZ = new ushort[CharacterViewPool.Capacity];
        private readonly bool[] _hasSyncedCell = new bool[CharacterViewPool.Capacity];
        private readonly PresentationEvent[] _eventScratch = new PresentationEvent[32];

        private int _syncedCount;
        private int _activeCharStart;
        private int _lastActiveNode = -1;
        private int _offscreenCursor;
        private int _lastOnScreenUpdated;
        private int _lastOffScreenUpdated;
        private int _lastPublishedSeen;
        private bool _tablesInitialized;
        private bool _slotMapBuilt;

        public int SyncedCount
        {
            get { return _syncedCount; }
        }

        public int LastOnScreenUpdated
        {
            get { return _lastOnScreenUpdated; }
        }

        public int LastOffScreenUpdated
        {
            get { return _lastOffScreenUpdated; }
        }

        public int ClampedTargetCount
        {
            get
            {
                int count = TargetResidentCount;
                if (count < MinResidents) count = MinResidents;
                else if (count > MaxResidents) count = MaxResidents;
                return count;
            }
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Pool == null) Pool = GetComponent<CharacterViewPool>();
            if (Pool == null) Pool = GetComponentInParent<CharacterViewPool>();

            if (PathBudget == null) PathBudget = GetComponent<NavPathBudget>();
            if (PathBudget == null) PathBudget = GetComponentInParent<NavPathBudget>();

            if (MainCam == null) MainCam = Camera.main;

            if (Palette == null && Pool != null) Palette = Pool.Palette;
            if (Palette == null && Bridge != null) Palette = Bridge.MaterialPalette;

            if (GetComponent<VillageLifePresenter>() == null)
            {
                gameObject.AddComponent<VillageLifePresenter>();
            }

            RefreshWorldBoundsFromNavMesh();
            ClearTables();
        }

        public static void RefreshWorldBoundsFromNavMesh()
        {
            UnityEngine.AI.NavMeshTriangulation tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
            if (tri.vertices == null || tri.vertices.Length == 0)
            {
                ActivePlayableMinX = -PlayableClamp;
                ActivePlayableMaxX = PlayableClamp;
                ActivePlayableMinZ = -PlayableClamp;
                ActivePlayableMaxZ = PlayableClamp;
                ActivePlayableHalfExtent = PlayableClamp;
                ActivePlayableCenter = Vector3.zero;
                return;
            }

            float minX = tri.vertices[0].x;
            float maxX = tri.vertices[0].x;
            float minZ = tri.vertices[0].z;
            float maxZ = tri.vertices[0].z;
            for (int i = 1; i < tri.vertices.Length; i++)
            {
                Vector3 v = tri.vertices[i];
                if (v.x < minX) minX = v.x;
                if (v.x > maxX) maxX = v.x;
                if (v.z < minZ) minZ = v.z;
                if (v.z > maxZ) maxZ = v.z;
            }

            float spanX = maxX - minX;
            float spanZ = maxZ - minZ;
            float padX = Mathf.Min(BoundaryPadding, spanX * 0.12f);
            float padZ = Mathf.Min(BoundaryPadding, spanZ * 0.12f);

            ActivePlayableMinX = minX + padX;
            ActivePlayableMaxX = maxX - padX;
            ActivePlayableMinZ = minZ + padZ;
            ActivePlayableMaxZ = maxZ - padZ;
            ActivePlayableCenter = new Vector3(
                (ActivePlayableMinX + ActivePlayableMaxX) * 0.5f,
                0f,
                (ActivePlayableMinZ + ActivePlayableMaxZ) * 0.5f);
            ActivePlayableHalfExtent = Mathf.Max(
                8f,
                Mathf.Min(ActivePlayableMaxX - ActivePlayableMinX, ActivePlayableMaxZ - ActivePlayableMinZ) * 0.5f);
        }

        private void Start()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge != null)
            {
                _lastPublishedSeen = Bridge.Bus.TotalPublished;
            }
            RebuildSlotMap();
            ForceFullSync();
        }

        public void ClearTables()
        {
            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                _charToPoolSlot[i] = -1;
                _poolSlotToChar[i] = -1;
                _nextOnScreenTime[i] = 0f;
                _nextOffScreenTime[i] = 0f;
                _lastCellX[i] = 0;
                _lastCellZ[i] = 0;
                _hasSyncedCell[i] = false;
            }
            _syncedCount = 0;
            _offscreenCursor = 0;
            _tablesInitialized = true;
            _slotMapBuilt = false;
        }

        public int GetPoolSlotForChar(int charIdx)
        {
            int local = charIdx - _activeCharStart;
            if (!_tablesInitialized || local < 0 || local >= CharacterViewPool.Capacity)
            {
                return -1;
            }
            return _charToPoolSlot[local];
        }

        public int GetCharForPoolSlot(int poolSlot)
        {
            if (!_tablesInitialized || poolSlot < 0 || poolSlot >= CharacterViewPool.Capacity)
            {
                return -1;
            }
            return _poolSlotToChar[poolSlot];
        }

        public void OnActiveNodeChanged()
        {
            _slotMapBuilt = false;
            RebuildSlotMap();
            ForceFullSync();
        }

        public void RebuildSlotMap()
        {
            if (!_tablesInitialized)
            {
                ClearTables();
            }
            else
            {
                for (int i = 0; i < CharacterViewPool.Capacity; i++)
                {
                    _charToPoolSlot[i] = -1;
                    _poolSlotToChar[i] = -1;
                    _hasSyncedCell[i] = false;
                }
                _syncedCount = 0;
            }

            if (Pool == null)
            {
                _slotMapBuilt = false;
                return;
            }

            int nodeStart = 0;
            int nodeEnd = CharacterViewPool.Capacity;
            if (Bridge != null && Bridge.IsInitialized)
            {
                _lastActiveNode = Bridge.ActiveNodeIndex;
                Bridge.GetNodeCharacterRange(_lastActiveNode, out nodeStart, out nodeEnd);
                if (nodeEnd <= nodeStart)
                {
                    nodeStart = 0;
                    nodeEnd = Mathf.Min(Bridge.CharacterCount, CharacterViewPool.Capacity);
                }
            }
            _activeCharStart = nodeStart;
            int nodeCharSpan = Mathf.Min(CharacterViewPool.Capacity, nodeEnd - nodeStart);

            Pool.PrewarmIfNeeded();

            int mapped = 0;
            for (int s = 0; s < CharacterViewPool.Capacity; s++)
            {
                CharacterViewRig rig = Pool.GetRig(s);
                if (rig == null || !rig.IsActive)
                {
                    continue;
                }

                int c = rig.CharIdx;
                int local = c - _activeCharStart;
                if (local >= 0 && local < nodeCharSpan && _charToPoolSlot[local] < 0)
                {
                    _charToPoolSlot[local] = s;
                    _poolSlotToChar[s] = c;
                    mapped++;
                }
                else if (rig.Role == CharacterRole.Civilian)
                {
                    // Release civilians belonging to a different village so they never linger as ghosts.
                    Pool.Release(rig);
                }
            }

            // Fill remaining unmapped residents up to ClampedTargetCount within active node's char block.
            int target = Mathf.Min(ClampedTargetCount, nodeCharSpan);
            int nextLocal = 0;
            while (mapped < target && nextLocal < nodeCharSpan && Pool.FreeCount > 0)
            {
                if (_charToPoolSlot[nextLocal] >= 0)
                {
                    nextLocal++;
                    continue;
                }

                int globalCharIdx = _activeCharStart + nextLocal;
                Vector3 spawnPos = ComputeFallbackPosition(nextLocal);
                if (NavMesh.SamplePosition(spawnPos, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    spawnPos = hit.position;
                }

                CharacterViewRig acquired = Pool.Acquire(
                    CharacterRole.Civilian,
                    globalCharIdx,
                    3000 + globalCharIdx,
                    spawnPos,
                    Quaternion.identity,
                    false,
                    true);

                if (acquired == null)
                {
                    break;
                }

                int slot = acquired.PoolIndex;
                if (slot >= 0 && slot < CharacterViewPool.Capacity)
                {
                    _charToPoolSlot[nextLocal] = slot;
                    _poolSlotToChar[slot] = globalCharIdx;
                    mapped++;
                }
                nextLocal++;
            }

            _syncedCount = mapped;
            _slotMapBuilt = true;
        }

        public void ForceFullSync()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized || Pool == null)
            {
                return;
            }

            if (!_slotMapBuilt)
            {
                RebuildSlotMap();
            }

            int simCount = Bridge.CharacterCount;
            int updated = 0;
            for (int s = 0; s < CharacterViewPool.Capacity; s++)
            {
                int c = _poolSlotToChar[s];
                if (c < 0 || c >= simCount)
                {
                    continue;
                }
                CharacterViewRig rig = Pool.GetRig(s);
                if (rig == null || !rig.IsActive)
                {
                    continue;
                }
                SyncSingleRig(s, c, rig, false);
                updated++;
            }

            _lastOnScreenUpdated = updated;
            _lastOffScreenUpdated = 0;
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized || Pool == null)
            {
                return;
            }

            if (!_slotMapBuilt)
            {
                RebuildSlotMap();
            }

            PollBusEvents();

            float now = Time.unscaledTime;
            int simCount = Bridge.CharacterCount;
            Camera cam = MainCam;
            if (cam == null)
            {
                cam = Camera.main;
                MainCam = cam;
            }

            int onScreenUpdated = 0;
            for (int s = 0; s < CharacterViewPool.Capacity; s++)
            {
                int c = _poolSlotToChar[s];
                if (c < 0 || c >= simCount)
                {
                    continue;
                }
                CharacterViewRig rig = Pool.GetRig(s);
                if (rig == null || !rig.IsActive)
                {
                    continue;
                }

                if (IsOnScreen(cam, rig.transform.position))
                {
                    if (now >= _nextOnScreenTime[s])
                    {
                        _nextOnScreenTime[s] = now + OnScreenRefreshInterval;
                        SyncSingleRig(s, c, rig, true);
                        onScreenUpdated++;
                    }
                }
            }

            int offScreenUpdated = 0;
            int checkedCount = 0;
            while (checkedCount < CharacterViewPool.Capacity && offScreenUpdated < MaxOffScreenPerFrame)
            {
                int s = _offscreenCursor;
                _offscreenCursor++;
                if (_offscreenCursor >= CharacterViewPool.Capacity)
                {
                    _offscreenCursor = 0;
                }
                checkedCount++;

                int c = _poolSlotToChar[s];
                if (c < 0 || c >= simCount)
                {
                    continue;
                }
                CharacterViewRig rig = Pool.GetRig(s);
                if (rig == null || !rig.IsActive)
                {
                    continue;
                }

                if (!IsOnScreen(cam, rig.transform.position) && now >= _nextOffScreenTime[s])
                {
                    _nextOffScreenTime[s] = now + OffScreenRefreshInterval;
                    SyncSingleRig(s, c, rig, true);
                    offScreenUpdated++;
                }
            }

            _lastOnScreenUpdated = onScreenUpdated;
            _lastOffScreenUpdated = offScreenUpdated;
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

            bool needsFullSync = false;
            for (int i = 0; i < copied; i++)
            {
                PresentationEventKind kind = _eventScratch[i].Kind;
                if (kind == PresentationEventKind.LoadCompleted || kind == PresentationEventKind.DefeatJumpCompleted)
                {
                    needsFullSync = true;
                }
            }

            if (needsFullSync)
            {
                ForceFullSync();
            }
        }

        private void SyncSingleRig(int poolSlot, int charIdx, CharacterViewRig rig, bool allowPathEnqueue)
        {
            ref readonly CharacterRecord ch = ref Bridge.GetCharacter(charIdx);
            if (ch.CharacterId < 0)
            {
                return;
            }

            LifeState life = (LifeState)ch.Life;
            bool isPartyControlled = rig.Role == CharacterRole.Player || rig.Role == CharacterRole.Companion;

            switch (life)
            {
                case LifeState.Dead:
                    rig.IsBound = false;
                    rig.IsDying = false;
                    if (rig.IsHidden) rig.SetHidden(false);
                    if (!rig.IsUnconscious) rig.SetPostureVisual(false, true);
                    break;

                case LifeState.Dying:
                    rig.IsBound = false;
                    rig.IsDying = true;
                    if (rig.IsHidden) rig.SetHidden(false);
                    if (!rig.IsUnconscious) rig.SetPostureVisual(false, true);
                    break;

                case LifeState.Captured:
                    rig.IsBound = true;
                    rig.IsDying = false;
                    rig.IsUnconscious = false;
                    if (rig.IsHidden) rig.SetHidden(false);
                    rig.SetPostureVisual(false, false);
                    break;

                case LifeState.Missing:
                    if (!rig.IsHidden) rig.SetHidden(true);
                    break;

                default: // Alive
                    if (rig.IsBound) rig.IsBound = false;
                    if (rig.IsHidden) rig.SetHidden(false);
                    // Preserve active PartyController downed/crouch visuals for player/companions when live.
                    if (!isPartyControlled)
                    {
                        if (rig.IsDying || rig.IsUnconscious)
                        {
                            rig.IsDying = false;
                            rig.SetPostureVisual(false, false);
                        }
                    }
                    break;
            }

            // One-way sim position sync strictly for non-party, living, non-bound civilians when cell changes.
            if (allowPathEnqueue &&
                rig.Role == CharacterRole.Civilian &&
                life == LifeState.Alive &&
                !rig.IsConversing &&
                rig.NavAgent != null &&
                rig.NavAgent.isActiveAndEnabled &&
                rig.NavAgent.isOnNavMesh)
            {
                bool changed = !_hasSyncedCell[poolSlot] || _lastCellX[poolSlot] != ch.CellX || _lastCellZ[poolSlot] != ch.CellZ;
                if (changed)
                {
                    _hasSyncedCell[poolSlot] = true;
                    _lastCellX[poolSlot] = ch.CellX;
                    _lastCellZ[poolSlot] = ch.CellZ;

                    Vector3 targetPos = CellToWorld(ch.CellX, ch.CellZ);
                    Vector3 diff = targetPos - rig.transform.position;
                    diff.y = 0f;
                    if (diff.sqrMagnitude >= 2.25f)
                    {
                        if (PathBudget != null)
                        {
                            PathBudget.Enqueue(rig.NavAgent, targetPos);
                        }
                    }
                }
            }

            GreyboxMaterialPalette palette = Palette != null ? Palette : (Pool != null ? Pool.Palette : Bridge.MaterialPalette);
            rig.ApplyPaletteMaterial(palette);
        }

        private static bool IsOnScreen(Camera cam, Vector3 worldPos)
        {
            if (cam == null)
            {
                return true;
            }
            Vector3 vp = cam.WorldToViewportPoint(worldPos);
            return vp.z > 0f && vp.x >= -0.05f && vp.x <= 1.05f && vp.y >= -0.05f && vp.y <= 1.05f;
        }

        private static Vector3 CellToWorld(ushort cellX, ushort cellZ)
        {
            float tx = Mathf.Clamp01((cellX + 0.5f) / 64f);
            float tz = Mathf.Clamp01((cellZ + 0.5f) / 64f);
            float wx = Mathf.Lerp(ActivePlayableMinX, ActivePlayableMaxX, tx);
            float wz = Mathf.Lerp(ActivePlayableMinZ, ActivePlayableMaxZ, tz);
            return new Vector3(wx, 0f, wz);
        }

        private static Vector3 ComputeFallbackPosition(int charIdx)
        {
            int col = charIdx % 8;
            int row = (charIdx / 8) % 8;
            float tx = (col + 0.5f) / 8f;
            float tz = (row + 0.5f) / 8f;
            float x = Mathf.Lerp(ActivePlayableMinX, ActivePlayableMaxX, tx);
            float z = Mathf.Lerp(ActivePlayableMinZ, ActivePlayableMaxZ, tz);
            return new Vector3(x, 0f, z);
        }
    }
}
