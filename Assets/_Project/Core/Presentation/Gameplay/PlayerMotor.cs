using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    /// <summary>
    /// Moves the currently controlled party avatar using dt = bridge.EffectiveDt(Time.unscaledDeltaTime).
    /// Camera rotation and tactical panning always use Time.unscaledDeltaTime so UI/camera stay 60 FPS during 0% freeze.
    /// Zero per-frame GC allocations.
    /// </summary>
    public sealed class PlayerMotor : MonoBehaviour
    {
        public const float BaseMoveSpeed = 5.0f;
        public const float CrouchSpeedMul = 0.58f;
        public const float DragSpeedMul = 0.55f;
        public const float CameraYawSpeed = 95.0f;
        public const float TacticalPanSpeed = 16.0f;
        public const float StandingEyeHeight = 1.6f;
        public const float CrouchEyeHeight = 1.0f;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public InputRouter Input;
        public Transform ControlledTarget;
        public Camera FollowCamera;

        [Header("Camera Follow Rig")]
        public Vector3 CameraOffset = new Vector3(0f, 11.5f, -9.5f);
        public float CameraYawDegrees;
        public float CameraSmoothSpeed = 12f;

        private bool _isCrouched;
        private bool _isCoverSnapped;
        private bool _isDragging;
        private bool _isCrowdBlended;
        private bool _isInShadow;
        private Vector3 _tacticalPanOffset;
        private CharacterController _cachedController;
        private NavMeshAgent _cachedAgent;
        private Transform _lastTarget;
        private Vector3 _lastMoveVelocity;
        private bool _crouchToggleState;

        public bool IsCrouched
        {
            get { return _isCrouched; }
        }

        public bool IsCoverSnapped
        {
            get { return _isCoverSnapped; }
        }

        public bool IsDragging
        {
            get { return _isDragging; }
            set { _isDragging = value; }
        }

        public bool IsCrowdBlended
        {
            get { return _isCrowdBlended; }
            set { _isCrowdBlended = value; }
        }

        public bool IsInShadow
        {
            get { return _isInShadow; }
        }

        public Vector3 Velocity
        {
            get { return _lastMoveVelocity; }
        }

        public Vector3 ActivePosition
        {
            get { return ControlledTarget != null ? ControlledTarget.position : transform.position; }
        }

        public Vector3 ActiveForward
        {
            get { return ControlledTarget != null ? ControlledTarget.forward : transform.forward; }
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Input == null) Input = GetComponent<InputRouter>();
            if (Input == null) Input = GetComponentInParent<InputRouter>();

            if (FollowCamera == null) FollowCamera = Camera.main;
            if (ControlledTarget == null) ControlledTarget = transform;

            RefreshCachedTargetComponents();
        }

        public void SetControlledTarget(Transform target)
        {
            ControlledTarget = target;
            _tacticalPanOffset = Vector3.zero;
            RefreshCachedTargetComponents();
        }

        public void ResetTacticalPan()
        {
            _tacticalPanOffset = Vector3.zero;
        }

        public void SetCrouch(bool crouched)
        {
            _crouchToggleState = crouched;
            _isCrouched = crouched;
        }

        private void RefreshCachedTargetComponents()
        {
            if (_lastTarget == ControlledTarget) return;
            _lastTarget = ControlledTarget;
            _cachedController = ControlledTarget != null ? ControlledTarget.GetComponent<CharacterController>() : null;
            _cachedAgent = ControlledTarget != null ? ControlledTarget.GetComponent<NavMeshAgent>() : null;
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (ControlledTarget == null) return;
            if (_lastTarget != ControlledTarget) RefreshCachedTargetComponents();

            float unscaledDt = Time.unscaledDeltaTime;
            float simDt = Bridge != null ? Bridge.EffectiveDt(unscaledDt) : unscaledDt;

            InputMode mode = Input != null ? Input.Mode : InputMode.GameplayDirect;

            if (mode == InputMode.GameplayDirect && Input != null)
            {
                float yawInput = Input.CamYaw;
                if (Mathf.Abs(yawInput) > 0.01f)
                {
                    CameraYawDegrees += yawInput * CameraYawSpeed * unscaledDt;
                }

                if (Input.CrouchPressed)
                {
                    _crouchToggleState = !_crouchToggleState;
                }
                _isCrouched = _crouchToggleState || Input.CrouchHeld;

                bool inCoverVolume = StealthRegistry.IsPointInCover(ControlledTarget.position);
                _isCoverSnapped = Input.CoverSnapHeld && inCoverVolume;
                if (_isCoverSnapped)
                {
                    _isCrouched = true;
                }

                _isInShadow = StealthRegistry.IsPointInShadow(ControlledTarget.position);

                Vector2 moveInput = Input.Move;
                if (moveInput.sqrMagnitude > 0.0001f && simDt > 0f)
                {
                    Vector2 clamped = moveInput.sqrMagnitude > 1f ? moveInput.normalized : moveInput;
                    Quaternion yawRot = Quaternion.Euler(0f, CameraYawDegrees, 0f);
                    Vector3 worldDir = yawRot * new Vector3(clamped.x, 0f, clamped.y);
                    worldDir.y = 0f;

                    float speed = BaseMoveSpeed;
                    if (_isDragging)
                    {
                        speed *= DragSpeedMul;
                    }
                    else if (_isCrouched)
                    {
                        speed *= CrouchSpeedMul;
                    }

                    Vector3 delta = worldDir * (speed * simDt);
                    ApplyMotion(delta);

                    if (worldDir.sqrMagnitude > 0.001f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(worldDir, Vector3.up);
                        ControlledTarget.rotation = Quaternion.Slerp(ControlledTarget.rotation, targetRot, Mathf.Clamp01(14f * simDt));
                    }

                    _lastMoveVelocity = worldDir * speed;
                }
                else
                {
                    _lastMoveVelocity = Vector3.zero;
                }

                // Smoothly decay tactical pan offset back to 0 when returning to GameplayDirect.
                _tacticalPanOffset = Vector3.Lerp(_tacticalPanOffset, Vector3.zero, Mathf.Clamp01(10f * unscaledDt));
            }
            else if (mode == InputMode.TacticalPlanning && Input != null)
            {
                _lastMoveVelocity = Vector3.zero;
                Vector2 pan = Input.CameraPan;
                if (pan.sqrMagnitude > 0.0001f)
                {
                    Vector2 clamped = pan.sqrMagnitude > 1f ? pan.normalized : pan;
                    Quaternion yawRot = Quaternion.Euler(0f, CameraYawDegrees, 0f);
                    Vector3 panDir = yawRot * new Vector3(clamped.x, 0f, clamped.y);
                    _tacticalPanOffset += panDir * (TacticalPanSpeed * unscaledDt);
                    _tacticalPanOffset.x = Mathf.Clamp(_tacticalPanOffset.x, -45f, 45f);
                    _tacticalPanOffset.z = Mathf.Clamp(_tacticalPanOffset.z, -45f, 45f);
                }
            }
            else
            {
                _lastMoveVelocity = Vector3.zero;
            }

            // Apply crouch visual squash without touching physics scale aggressively.
            Vector3 scale = ControlledTarget.localScale;
            float targetY = _isCrouched ? 0.72f : 1.0f;
            if (Mathf.Abs(scale.y - targetY) > 0.005f)
            {
                float nextY = Mathf.Lerp(scale.y, targetY, Mathf.Clamp01(14f * unscaledDt));
                ControlledTarget.localScale = new Vector3(scale.x, nextY, scale.z);
            }
        }

        private void LateUpdate()
        {
            if (FollowCamera == null || ControlledTarget == null) return;

            float unscaledDt = Time.unscaledDeltaTime;
            Quaternion yawRot = Quaternion.Euler(0f, CameraYawDegrees, 0f);
            Vector3 focus = ControlledTarget.position + _tacticalPanOffset;
            Vector3 desiredPos = focus + yawRot * CameraOffset;

            float blend = 1f - Mathf.Exp(-CameraSmoothSpeed * unscaledDt);
            FollowCamera.transform.position = Vector3.Lerp(FollowCamera.transform.position, desiredPos, blend);
            FollowCamera.transform.LookAt(focus + Vector3.up * 0.8f);
        }

        private void ApplyMotion(Vector3 worldDelta)
        {
            if (_cachedController != null && _cachedController.enabled)
            {
                _cachedController.Move(worldDelta);
            }
            else if (_cachedAgent != null && _cachedAgent.isActiveAndEnabled && _cachedAgent.isOnNavMesh)
            {
                _cachedAgent.Move(worldDelta);
            }
            else
            {
                ControlledTarget.position += worldDelta;
            }
        }
    }
}
