using UnityEngine;
using UnityEngine.InputSystem;

namespace WorldFoundation
{
    /// <summary>
    /// Smooth, responsive isometric player controller.
    /// Provides WASD/Arrow locomotion, sprint, terrain elevation snapping,
    /// and camera binding with zero garbage allocation.
    /// </summary>
    [RequireComponent(typeof(ModularCharacterView))]
    public class PlayerCharacterController : MonoBehaviour
    {
        [Header("Locomotion")]
        public float WalkSpeed = 4.0f;
        public float SprintSpeed = 7.0f;
        public float TurnSpeed = 14.0f;

        [Header("State")]
        public bool IsMoving;
        public bool IsSprinting;
        public float CurrentSpeed;

        [Header("Components")]
        public ModularCharacterView CharacterView;
        public Animator CharacterAnimator;
        public Transform VisualRoot;

        Terrain activeTerrain;
        VillageCamera boundCamera;
        float walkCycleTimer;

        void Awake()
        {
            CharacterView = GetComponent<ModularCharacterView>();
            CharacterAnimator = GetComponentInChildren<Animator>();
            if (VisualRoot == null)
            {
                VisualRoot = transform.Find("ModelRoot") ?? transform.Find("Visual") ?? transform;
            }
            gameObject.tag = "Player";
        }

        void Start()
        {
            activeTerrain = Terrain.activeTerrain ?? Object.FindAnyObjectByType<Terrain>();
            boundCamera = Object.FindAnyObjectByType<VillageCamera>();
            if (boundCamera != null)
            {
                boundCamera.SetTrackingTarget(transform);
            }
        }

        void Update()
        {
            var k = Keyboard.current;
            float h = 0f;
            float v = 0f;
            bool isShift = false;
            if (k != null)
            {
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) h += 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) h -= 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v -= 1f;
                isShift = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            }

            Vector3 inputDir = new Vector3(h, 0f, v).normalized;

            IsMoving = inputDir.sqrMagnitude > 0.01f;
            IsSprinting = IsMoving && isShift;

            float speedMultiplier = CharacterView != null ? CharacterView.DNA.GetLocomotionSpeedMultiplier() : 1.0f;
            float targetSpeed = IsMoving ? (IsSprinting ? SprintSpeed : WalkSpeed) * speedMultiplier : 0f;
            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, targetSpeed, 20f * Time.deltaTime);

            if (IsMoving)
            {
                // Move in world coordinates (isometric plane)
                Vector3 moveDelta = inputDir * (CurrentSpeed * Time.deltaTime);
                Vector3 newPos = transform.position + moveDelta;

                // Snap height to terrain smoothly
                if (activeTerrain != null)
                {
                    float groundY = activeTerrain.SampleHeight(newPos);
                    newPos.y = groundY;
                }

                transform.position = newPos;

                // Smooth rotation
                Quaternion targetRot = Quaternion.LookRotation(inputDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, TurnSpeed * Time.deltaTime);
            }

            // Procedural natural harmonic cross-gait locomotion (opposing leg/arm swing)
            if (CharacterView != null)
            {
                CharacterView.UpdateProceduralGait(CurrentSpeed, IsMoving, Time.deltaTime);
            }

            // Sync with animator if an AnimatorController is bound (Pure T-Pose mode runs controller-less)
            if (CharacterAnimator != null && CharacterAnimator.runtimeAnimatorController != null)
            {
                CharacterAnimator.SetFloat("Speed", CurrentSpeed);
                CharacterAnimator.SetBool("IsMoving", IsMoving);
            }
        }
    }
}
