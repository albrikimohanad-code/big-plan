using Core.Data;
using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    /// <summary>
    /// Prewarms exactly 96 primitive greybox rigs at Awake() into a fixed int[96] free stack.
    /// Zero runtime Instantiate/Destroy after Awake(). Shared materials only (SRP Batcher ON).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class CharacterViewPool : MonoBehaviour
    {
        public const int Capacity = 96;

        [SerializeField] private GreyboxMaterialPalette _palette;
        [SerializeField] private Transform _poolRoot;

        [SerializeField] private CharacterViewRig[] _rigs = new CharacterViewRig[Capacity];
        [SerializeField] private int[] _freeStack = new int[Capacity];
        [SerializeField] private int _freeTop;
        [SerializeField] private int _activeCount;
        [SerializeField] private bool _prewarmed;

        // Cached shared primitive meshes so we never call GameObject.CreatePrimitive per slot.
        private Mesh _capsuleMesh;
        private Mesh _cubeMesh;
        private Mesh _quadMesh;

        public int ActiveCount => _activeCount;
        public int FreeCount => _freeTop;
        public bool IsPrewarmed => _prewarmed;
        public GreyboxMaterialPalette Palette => _palette;

        public void SetPalette(GreyboxMaterialPalette palette)
        {
            _palette = palette;
            ReapplyPaletteToAll();
        }

        public void ReapplyPaletteToAll()
        {
            if (_palette == null || _rigs == null) return;
            for (int i = 0; i < Capacity; i++)
            {
                CharacterViewRig r = _rigs[i];
                if (r != null)
                {
                    r.ApplyPaletteMaterial(_palette);
                }
            }
        }

        private void Awake()
        {
            if (_palette == null && SimBridge.Instance != null)
            {
                _palette = SimBridge.Instance.MaterialPalette;
            }

            PrewarmIfNeeded();
            ReapplyPaletteToAll();
        }

        public void PrewarmIfNeeded()
        {
            if (_prewarmed && _rigs != null && _rigs.Length == Capacity && _rigs[0] != null)
            {
                return;
            }

            if (_rigs == null || _rigs.Length != Capacity)
            {
                _rigs = new CharacterViewRig[Capacity];
            }
            if (_freeStack == null || _freeStack.Length != Capacity)
            {
                _freeStack = new int[Capacity];
            }

            if (_poolRoot == null)
            {
                _poolRoot = transform;
            }

            CachePrimitiveMeshes();

            _freeTop = 0;
            _activeCount = 0;

            for (int i = Capacity - 1; i >= 0; i--)
            {
                CharacterViewRig rig = BuildRig(i);
                rig.PoolIndex = i;
                rig.ResetForPool();
                _rigs[i] = rig;
                _freeStack[_freeTop++] = i;
            }

            _prewarmed = true;
        }

        private void CachePrimitiveMeshes()
        {
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            _capsuleMesh = cap.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediateOrRuntime(cap);

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediateOrRuntime(cube);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _quadMesh = quad.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediateOrRuntime(quad);
        }

        private CharacterViewRig BuildRig(int index)
        {
            GameObject rootGo = new GameObject("PooledRig_" + index.ToString("00"));
            rootGo.transform.SetParent(_poolRoot, false);
            rootGo.isStatic = false; // SRP Batcher ON, Static Batching OFF.

            CharacterViewRig rig = rootGo.AddComponent<CharacterViewRig>();

            CapsuleCollider col = rootGo.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.38f;
            rig.BodyCollider = col;

            NavMeshAgent agent = rootGo.AddComponent<NavMeshAgent>();
            agent.radius = 0.38f;
            agent.height = 1.8f;
            agent.speed = 3.6f;
            agent.angularSpeed = 540f;
            agent.acceleration = 16f;
            agent.stoppingDistance = 0.25f;
            agent.enabled = false;
            rig.NavAgent = agent;

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(rootGo.transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            bodyGo.isStatic = false;
            MeshFilter bodyMf = bodyGo.AddComponent<MeshFilter>();
            bodyMf.sharedMesh = _capsuleMesh;
            MeshRenderer bodyMr = bodyGo.AddComponent<MeshRenderer>();
            bodyMr.sharedMaterial = _palette != null ? _palette.Civilian : null;
            bodyMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rig.BodyRoot = bodyGo.transform;
            rig.BodyRenderer = bodyMr;

            GameObject visorGo = new GameObject("Visor");
            visorGo.transform.SetParent(bodyGo.transform, false);
            visorGo.transform.localPosition = new Vector3(0f, 0.42f, 0.36f);
            visorGo.transform.localScale = new Vector3(0.46f, 0.16f, 0.22f);
            visorGo.isStatic = false;
            MeshFilter visorMf = visorGo.AddComponent<MeshFilter>();
            visorMf.sharedMesh = _cubeMesh;
            MeshRenderer visorMr = visorGo.AddComponent<MeshRenderer>();
            visorMr.sharedMaterial = _palette != null ? _palette.GuardLockdown : null;
            visorMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rig.VisorRenderer = visorMr;

            GameObject quadGo = new GameObject("StateQuad");
            quadGo.transform.SetParent(rootGo.transform, false);
            quadGo.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            quadGo.transform.localScale = new Vector3(0.32f, 0.32f, 0.32f);
            quadGo.isStatic = false;
            MeshFilter quadMf = quadGo.AddComponent<MeshFilter>();
            quadMf.sharedMesh = _quadMesh;
            MeshRenderer quadMr = quadGo.AddComponent<MeshRenderer>();
            quadMr.sharedMaterial = _palette != null ? _palette.GuardSuspicious : null;
            quadMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quadMr.receiveShadows = false;
            quadMr.enabled = false;
            rig.StateQuadRenderer = quadMr;

            return rig;
        }

        public CharacterViewRig Acquire(
            CharacterRole role,
            int charIdx,
            int entityId,
            Vector3 worldPos,
            Quaternion worldRot,
            bool isArmored = false,
            bool enableNavAgent = true)
        {
            PrewarmIfNeeded();

            if (_freeTop <= 0)
            {
                return null;
            }

            int idx = _freeStack[--_freeTop];
            CharacterViewRig rig = _rigs[idx];
            rig.IsActive = true;
            rig.Role = role;
            rig.CharIdx = charIdx;
            rig.EntityId = entityId;
            rig.IsArmored = isArmored;
            rig.IsUnconscious = false;
            rig.IsBound = false;
            rig.IsHidden = false;
            rig.IsDying = false;
            rig.IsCrouched = false;
            rig.IsConversing = false;
            rig.AlertState = GuardAlertState.Unaware;

            rig.transform.SetPositionAndRotation(worldPos, worldRot);
            rig.SetPostureVisual(false, false);
            rig.SetHidden(false);
            rig.gameObject.SetActive(true);

            if (rig.NavAgent != null)
            {
                rig.NavAgent.enabled = enableNavAgent;
                if (enableNavAgent && rig.NavAgent.isOnNavMesh)
                {
                    rig.NavAgent.Warp(worldPos);
                }
            }

            rig.ApplyPaletteMaterial(_palette);
            _activeCount++;
            return rig;
        }

        public void Release(CharacterViewRig rig)
        {
            if (rig == null || !rig.IsActive)
            {
                return;
            }

            int idx = rig.PoolIndex;
            if (idx < 0 || idx >= Capacity || _rigs[idx] != rig)
            {
                return;
            }

            rig.ResetForPool();
            _freeStack[_freeTop++] = idx;
            _activeCount--;
        }

        public CharacterViewRig GetRig(int poolIndex)
        {
            if (poolIndex < 0 || poolIndex >= Capacity)
            {
                return null;
            }
            return _rigs[poolIndex];
        }

        public CharacterViewRig FindByCharIdx(int charIdx)
        {
            for (int i = 0; i < Capacity; i++)
            {
                CharacterViewRig r = _rigs[i];
                if (r != null && r.IsActive && r.CharIdx == charIdx)
                {
                    return r;
                }
            }
            return null;
        }

        public CharacterViewRig FindByEntityId(int entityId)
        {
            for (int i = 0; i < Capacity; i++)
            {
                CharacterViewRig r = _rigs[i];
                if (r != null && r.IsActive && r.EntityId == entityId)
                {
                    return r;
                }
            }
            return null;
        }

        public int CountCiviliansNear(Vector3 worldPos, float radius)
        {
            float rSq = radius * radius;
            int count = 0;
            for (int i = 0; i < Capacity; i++)
            {
                CharacterViewRig r = _rigs[i];
                if (r != null && r.IsActive && r.Role == CharacterRole.Civilian && !r.IsUnconscious && !r.IsHidden)
                {
                    if ((r.transform.position - worldPos).sqrMagnitude <= rSq)
                    {
                        count++;
                    }
                }
            }
            return count;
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
    }
}
