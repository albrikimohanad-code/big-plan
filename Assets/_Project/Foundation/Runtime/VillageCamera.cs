using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace WorldFoundation
{
    [RequireComponent(typeof(Camera))]
    public sealed class VillageCamera : MonoBehaviour
    {
        [Min(1)] public float PanMetersPerSecond = 35, ZoomSpeed = 8;
        [Min(2)] public float MinDistance = 3.5f, MaxDistance = 90;
        [Min(2)] public float PlayerFollowDistance = 6.5f;
        public float PlayerFocusHeight = 1.15f;
        public Color OverviewBackground = new Color(.035f, .06f, .085f);
        public VillageEnvironment Environment { get; private set; }
        public Transform TrackingTarget { get; private set; }

        public float CurrentYaw => currentYaw;
        public float TargetYaw => targetYaw;
        public float CurrentDistance => distance;

        Vector3 focus;
        float distance = 45f, targetDistance = 45f;
        float currentYaw, targetYaw;
        Camera cameraView;

        void Awake()
        {
            cameraView = GetComponent<Camera>();
        }

        public void Bind(VillageEnvironment environment)
        {
            if (cameraView == null) cameraView = GetComponent<Camera>();
            Environment = environment;
            cameraView.cullingMask = environment == null ? 0 : ~0;
            if (environment == null)
            {
                cameraView.backgroundColor = OverviewBackground;
                RenderSettings.fog = false;
                return;
            }
            focus = environment.CameraTarget != null ? environment.CameraTarget.position : environment.transform.TransformPoint(environment.PlayableBounds.center);
            distance = Mathf.Clamp(environment.CameraDistance, MinDistance, MaxDistance);
            targetDistance = distance;
            currentYaw = environment.CameraAngles.y;
            targetYaw = currentYaw;
            cameraView.fieldOfView = environment.CameraFieldOfView;
            cameraView.orthographic = false;
            Apply();
        }

        public void SetTrackingTarget(Transform target)
        {
            TrackingTarget = target;
            if (target != null)
            {
                if (MinDistance > PlayerFollowDistance) MinDistance = 2.5f;
                focus = target.position + Vector3.up * PlayerFocusHeight;
                targetDistance = Mathf.Clamp(PlayerFollowDistance, MinDistance, MaxDistance);
                distance = targetDistance;
                Apply();
            }
            else if (Environment != null)
            {
                focus = Environment.CameraTarget != null ? Environment.CameraTarget.position : Environment.transform.TransformPoint(Environment.PlayableBounds.center);
                targetDistance = Mathf.Clamp(35f, MinDistance, MaxDistance);
                distance = targetDistance;
                Apply();
            }
        }

        public void RotateLeft(float degrees = 45f)
        {
            targetYaw -= degrees;
        }

        public void RotateRight(float degrees = 45f)
        {
            targetYaw += degrees;
        }

        public void SetZoom(float dist)
        {
            targetDistance = Mathf.Clamp(dist, MinDistance, MaxDistance);
            distance = targetDistance;
        }

        public void SetFocus(Vector3 pos)
        {
            focus = pos;
        }

        void LateUpdate()
        {
            if (Environment == null) return;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.qKey.wasPressedThisFrame) targetYaw -= 45f;
                if (k.eKey.wasPressedThisFrame && !SurvivorView.HasActiveInteractionPrompt) targetYaw += 45f;
            }
            currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, 10f * Time.unscaledDeltaTime);

            if (TrackingTarget != null)
            {
                focus = Vector3.Lerp(focus, TrackingTarget.position + Vector3.up * PlayerFocusHeight, 10f * Time.unscaledDeltaTime);
            }
            else
            {
                Vector2 move = Vector2.zero;
                if (k != null)
                {
                    move.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                    move.y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                }
                var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                var right = Vector3.Cross(Vector3.up, forward);
                move = Vector2.ClampMagnitude(move, 1);
                focus += (right * move.x + forward * move.y) * PanMetersPerSecond * Time.unscaledDeltaTime;
            }

            var mouse = Mouse.current;
            if (mouse != null && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    targetDistance = Mathf.Clamp(targetDistance - (scroll / 120f) * ZoomSpeed, MinDistance, MaxDistance);
                }
            }
            distance = Mathf.Lerp(distance, targetDistance, 12f * Time.unscaledDeltaTime);

            var local = Environment.transform.InverseTransformPoint(focus);
            var b = Environment.PlayableBounds;
            local.x = Mathf.Clamp(local.x, b.min.x, b.max.x);
            local.z = Mathf.Clamp(local.z, b.min.z, b.max.z);
            focus = Environment.transform.TransformPoint(local);

            Apply();
        }

        void Apply()
        {
            Vector3 angles = Environment.CameraAngles;
            angles.y = currentYaw;
            transform.rotation = Quaternion.Euler(angles);
            transform.position = focus - transform.forward * distance;
        }
    }
}
