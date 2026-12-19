using UnityEngine;

namespace Core.Presentation
{
    public enum VisionDetectionResult : byte
    {
        None = 0,
        Far = 1,
        Near = 2
    }

    /// <summary>
    /// Dual-depth vision cone sensor with reusable preallocated Mesh (zero GC per frame).
    /// Near cone (6m, 42 deg): instant detection even crouched/shadowed.
    /// Far cone (14m, 35 deg): crouch-safe; shrinks -40% (* 0.6f) inside active ShadowVolume / extinguished lantern.
    /// </summary>
    public sealed class VisionConeSensor : MonoBehaviour
    {
        public const float DefaultNearRange = 6.0f;
        public const float DefaultNearHalfAngle = 42.0f;
        public const float DefaultFarRange = 14.0f;
        public const float DefaultFarHalfAngle = 35.0f;
        public const float ShadowRangeMultiplier = 0.6f;

        private const int NearSegments = 12;
        private const int FarSegments = 18;
        private const float ConeHeightOffset = 0.08f;
        private const float EyeHeightOffset = 1.45f;
        private const float ConeRaycastHeight = 0.85f; // Hits both walls and 1.1m low cover blocks.
        private const float StationaryRefreshInterval = 0.25f;

        public float NearRange = DefaultNearRange;
        public float NearHalfAngle = DefaultNearHalfAngle;
        public float FarRange = DefaultFarRange;
        public float FarHalfAngle = DefaultFarHalfAngle;
        public LayerMask ObstacleMask = ~0;

        public MeshFilter ConeMeshFilter;
        public MeshRenderer ConeMeshRenderer;
        public Material NearMaterial;
        public Material FarMaterial;

        private Mesh _coneMesh;
        private Vector3[] _vertices;
        private int[] _nearTriangles;
        private int[] _farTriangles;
        private readonly RaycastHit[] _rayHits = new RaycastHit[8];
        private Material[] _sharedMatPair;
        private bool _meshReady;
        private bool _conesVisible = true;
        private Vector3 _lastConePos;
        private Quaternion _lastConeRot;
        private float _lastConeNear;
        private float _lastConeFar;
        private float _coneRefreshTimer;

        public bool ConesVisible
        {
            get => _conesVisible;
            set
            {
                _conesVisible = value;
                if (ConeMeshRenderer != null)
                {
                    ConeMeshRenderer.enabled = value;
                }
            }
        }

        private void Awake()
        {
            EnsureMesh();
        }

        private void LateUpdate()
        {
            if (!_meshReady || !_conesVisible || ConeMeshRenderer == null || !ConeMeshRenderer.enabled)
            {
                return;
            }

            _coneRefreshTimer += Time.unscaledDeltaTime;
            Vector3 pos = transform.position;
            Quaternion rot = transform.rotation;
            bool moved = (pos - _lastConePos).sqrMagnitude > 0.0004f
                || Quaternion.Angle(rot, _lastConeRot) > 0.4f
                || Mathf.Abs(NearRange - _lastConeNear) > 0.01f
                || Mathf.Abs(FarRange - _lastConeFar) > 0.01f;

            if (moved || _coneRefreshTimer >= StationaryRefreshInterval)
            {
                RebuildConeVertices(NearRange, FarRange);
            }
        }

        private void OnDestroy()
        {
            if (ConeMeshRenderer != null)
            {
                ConeMeshRenderer.enabled = false;
            }
            if (ConeMeshFilter != null && ConeMeshFilter.sharedMesh == _coneMesh)
            {
                ConeMeshFilter.sharedMesh = null;
            }
            if (_coneMesh != null)
            {
                Destroy(_coneMesh);
                _coneMesh = null;
            }
        }

        private void EnsureMatPair()
        {
            if (_sharedMatPair == null || _sharedMatPair.Length != 2)
            {
                _sharedMatPair = (Material[])System.Array.CreateInstance(typeof(Material), 2);
            }
        }

        public void SetMaterials(Material nearMat, Material farMat)
        {
            NearMaterial = nearMat;
            FarMaterial = farMat;
            if (ConeMeshRenderer != null)
            {
                EnsureMatPair();
                _sharedMatPair[0] = NearMaterial;
                _sharedMatPair[1] = FarMaterial;
                ConeMeshRenderer.sharedMaterials = _sharedMatPair;
            }
        }

        public void EnsureMesh()
        {
            if (_meshReady && _coneMesh != null) return;

            if (ConeMeshFilter == null || ConeMeshRenderer == null)
            {
                Transform child = transform.Find("VisionCone");
                if (child == null)
                {
                    GameObject go = new GameObject("VisionCone");
                    go.transform.SetParent(transform, false);
                    child = go.transform;
                }

                ConeMeshFilter = child.GetComponent<MeshFilter>();
                if (ConeMeshFilter == null) ConeMeshFilter = child.gameObject.AddComponent<MeshFilter>();

                ConeMeshRenderer = child.GetComponent<MeshRenderer>();
                if (ConeMeshRenderer == null) ConeMeshRenderer = child.gameObject.AddComponent<MeshRenderer>();

                ConeMeshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ConeMeshRenderer.receiveShadows = false;
            }

            int nearVertCount = NearSegments + 2;
            int farVertCount = FarSegments + 2;
            int totalVerts = nearVertCount + farVertCount;

            _vertices = new Vector3[totalVerts];
            _nearTriangles = new int[NearSegments * 3];
            _farTriangles = new int[FarSegments * 3];

            for (int i = 0; i < NearSegments; i++)
            {
                int t = i * 3;
                _nearTriangles[t] = 0;
                _nearTriangles[t + 1] = i + 1;
                _nearTriangles[t + 2] = i + 2;
            }

            int farOffset = nearVertCount;
            for (int i = 0; i < FarSegments; i++)
            {
                int t = i * 3;
                _farTriangles[t] = farOffset;
                _farTriangles[t + 1] = farOffset + i + 1;
                _farTriangles[t + 2] = farOffset + i + 2;
            }

            _coneMesh = new Mesh
            {
                name = "VisionConeDynamic"
            };
            _coneMesh.MarkDynamic();
            _coneMesh.subMeshCount = 2;

            RebuildConeVertices(NearRange, FarRange);

            _coneMesh.vertices = _vertices;
            _coneMesh.SetTriangles(_nearTriangles, 0, false);
            _coneMesh.SetTriangles(_farTriangles, 1, false);
            _coneMesh.RecalculateBounds();

            ConeMeshFilter.sharedMesh = _coneMesh;
            if (NearMaterial != null && FarMaterial != null)
            {
                EnsureMatPair();
                _sharedMatPair[0] = NearMaterial;
                _sharedMatPair[1] = FarMaterial;
                ConeMeshRenderer.sharedMaterials = _sharedMatPair;
            }
            ConeMeshRenderer.enabled = _conesVisible;
            _meshReady = true;
        }

        public void RebuildConeVertices(float activeNearRange, float activeFarRange)
        {
            if (_vertices == null) return;

            _lastConePos = transform.position;
            _lastConeRot = transform.rotation;
            _lastConeNear = activeNearRange;
            _lastConeFar = activeFarRange;
            _coneRefreshTimer = 0f;

            Vector3 rayOrigin = _lastConePos + Vector3.up * ConeRaycastHeight;

            _vertices[0] = new Vector3(0f, ConeHeightOffset, 0f);
            float nearStep = (NearHalfAngle * 2f) / NearSegments;
            for (int i = 0; i <= NearSegments; i++)
            {
                float angleRad = (-NearHalfAngle + nearStep * i) * Mathf.Deg2Rad;
                Vector3 localDir = new Vector3(Mathf.Sin(angleRad), 0f, Mathf.Cos(angleRad));
                float hitDist = CastConeRayDistance(rayOrigin, _lastConeRot * localDir, activeNearRange);
                _vertices[1 + i] = new Vector3(
                    localDir.x * hitDist,
                    ConeHeightOffset,
                    localDir.z * hitDist);
            }

            int farOffset = NearSegments + 2;
            _vertices[farOffset] = new Vector3(0f, ConeHeightOffset - 0.015f, 0f);
            float farStep = (FarHalfAngle * 2f) / FarSegments;
            for (int i = 0; i <= FarSegments; i++)
            {
                float angleRad = (-FarHalfAngle + farStep * i) * Mathf.Deg2Rad;
                Vector3 localDir = new Vector3(Mathf.Sin(angleRad), 0f, Mathf.Cos(angleRad));
                float hitDist = CastConeRayDistance(rayOrigin, _lastConeRot * localDir, activeFarRange);
                _vertices[farOffset + 1 + i] = new Vector3(
                    localDir.x * hitDist,
                    ConeHeightOffset - 0.015f,
                    localDir.z * hitDist);
            }

            if (_coneMesh != null)
            {
                _coneMesh.vertices = _vertices;
                _coneMesh.RecalculateBounds();
            }
        }

        private float CastConeRayDistance(Vector3 originWorld, Vector3 dirWorld, float maxRange)
        {
            if (maxRange <= 0.01f) return 0f;

            int hits = Physics.RaycastNonAlloc(originWorld, dirWorld, _rayHits, maxRange, ObstacleMask, QueryTriggerInteraction.Ignore);
            float best = maxRange;
            for (int i = 0; i < hits; i++)
            {
                RaycastHit h = _rayHits[i];
                Collider col = h.collider;
                if (col == null) continue;
                Transform ht = col.transform;
                if (ht == transform || ht.IsChildOf(transform)) continue;
                if (col.GetComponentInParent<CharacterViewRig>() != null) continue;
                if (h.distance < best) best = h.distance;
            }
            return best;
        }

        /// <summary>
        /// Zero-GC sight test against a single target position.
        /// Far cone shrinks by 40% (* 0.6f) if target is inside an active ShadowVolume or extinguished LanternNode.
        /// </summary>
        public VisionDetectionResult EvaluateTarget(Vector3 targetWorldPos, bool targetCrouched)
        {
            bool inShadow = StealthRegistry.IsPointInShadow(targetWorldPos);
            return EvaluateTarget(targetWorldPos, targetCrouched, inShadow);
        }

        public VisionDetectionResult EvaluateTarget(Vector3 targetWorldPos, bool targetCrouched, bool targetInShadow)
        {
            Vector3 eyePos = transform.position + Vector3.up * EyeHeightOffset;
            Vector3 targetEye = targetWorldPos + Vector3.up * (targetCrouched ? 0.85f : 1.35f);
            Vector3 flatToTarget = targetWorldPos - transform.position;
            flatToTarget.y = 0f;
            float distSq = flatToTarget.sqrMagnitude;
            if (distSq < 0.0001f)
            {
                return VisionDetectionResult.Near;
            }

            float maxFar = targetInShadow ? (FarRange * ShadowRangeMultiplier) : FarRange;
            if (distSq > maxFar * maxFar)
            {
                return VisionDetectionResult.None;
            }

            float dist = Mathf.Sqrt(distSq);
            Vector3 flatFwd = transform.forward;
            flatFwd.y = 0f;
            if (flatFwd.sqrMagnitude < 0.0001f) flatFwd = Vector3.forward;
            flatFwd.Normalize();

            Vector3 dirFlat = flatToTarget / dist;
            float cosAngle = Vector3.Dot(flatFwd, dirFlat);

            bool inNear = dist <= NearRange && cosAngle >= Mathf.Cos(NearHalfAngle * Mathf.Deg2Rad);
            bool inFar = !inNear && !targetCrouched && dist <= maxFar && cosAngle >= Mathf.Cos(FarHalfAngle * Mathf.Deg2Rad);

            if (!inNear && !inFar)
            {
                return VisionDetectionResult.None;
            }

            if (!HasLineOfSight(eyePos, targetEye))
            {
                return VisionDetectionResult.None;
            }

            return inNear ? VisionDetectionResult.Near : VisionDetectionResult.Far;
        }

        public bool HasLineOfSight(Vector3 fromWorld, Vector3 toWorld)
        {
            Vector3 delta = toWorld - fromWorld;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;

            Vector3 dir = delta / dist;
            int hits = Physics.RaycastNonAlloc(fromWorld, dir, _rayHits, dist, ObstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider col = _rayHits[i].collider;
                if (col == null) continue;
                Transform ht = col.transform;
                if (ht == transform || ht.IsChildOf(transform)) continue;
                // Ignore dynamic character capsules; block only world geometry/walls.
                if (col.GetComponentInParent<CharacterViewRig>() != null) continue;
                return false;
            }

            return true;
        }
    }
}
