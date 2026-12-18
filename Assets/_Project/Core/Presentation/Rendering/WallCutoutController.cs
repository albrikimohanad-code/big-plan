using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Updates global shader vectors for GreyboxWallCutout.shader in LateUpdate.
    /// Zero GC allocations and SRP-Batcher safe (no MaterialPropertyBlock or material instancing).
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class WallCutoutController : MonoBehaviour
    {
        private static readonly int CutoutPlayerPosId = Shader.PropertyToID("_CutoutPlayerPos");
        private static readonly int CutoutCamPosId = Shader.PropertyToID("_CutoutCamPos");

        [SerializeField] private Camera _targetCamera;
        [SerializeField] private Transform _playerTarget;
        [SerializeField] private Vector3 _playerAimOffset = new Vector3(0f, 1.1f, 0f);
        [SerializeField] private bool _cutoutEnabled = true;
        [SerializeField] private float _radiusOverride = 0f;

        public Transform PlayerTarget => _playerTarget;
        public Camera TargetCamera => _targetCamera;
        public bool CutoutEnabled
        {
            get => _cutoutEnabled;
            set => _cutoutEnabled = value;
        }

        public void SetPlayerTarget(Transform target)
        {
            _playerTarget = target;
        }

        public void SetTargetCamera(Camera cam)
        {
            _targetCamera = cam;
        }

        public void SetRadiusOverride(float radius)
        {
            _radiusOverride = radius < 0f ? 0f : radius;
        }

        private void Awake()
        {
            if (_targetCamera == null)
            {
                _targetCamera = Camera.main;
            }
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector(CutoutPlayerPosId, Vector4.zero);
            Shader.SetGlobalVector(CutoutCamPosId, Vector4.zero);
        }

        private void LateUpdate()
        {
            if (!_cutoutEnabled || _playerTarget == null || _targetCamera == null)
            {
                Shader.SetGlobalVector(CutoutPlayerPosId, Vector4.zero);
                return;
            }

            Vector3 p = _playerTarget.position + _playerAimOffset;
            Vector3 c = _targetCamera.transform.position;

            Shader.SetGlobalVector(CutoutPlayerPosId, new Vector4(p.x, p.y, p.z, 1f));
            Shader.SetGlobalVector(CutoutCamPosId, new Vector4(c.x, c.y, c.z, _radiusOverride));
        }
    }
}
