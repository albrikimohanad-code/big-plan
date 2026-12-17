using System.Collections.Generic;
using UnityEngine;

namespace WorldFoundation
{
    /// <summary>
    /// Autonomous Village NPC controller.
    /// Wanders between key village landmarks (Well, Market, Warehouse, Dwellings)
    /// with natural pacing, terrain elevation snapping, and zero garbage collection.
    /// </summary>
    [RequireComponent(typeof(ModularCharacterView))]
    public class VillageNPCController : MonoBehaviour
    {
        [Header("Locomotion")]
        public float WalkSpeed = 1.6f;
        public float TurnSpeed = 8.0f;
        public float ArrivalDistance = 1.2f;

        [Header("AI State")]
        public string NPCName = "Villager_Alden";
        public bool IsWalking;
        public Vector3 CurrentTarget;
        public int CurrentWaypointIndex;

        [Header("Waypoints")]
        public List<Vector3> PatrolWaypoints = new List<Vector3>();

        [Header("Components")]
        public ModularCharacterView CharacterView;
        public Animator CharacterAnimator;
        public Transform VisualRoot;

        Terrain activeTerrain;
        float waitTimer;
        float walkCycleTimer;

        void Awake()
        {
            CharacterView = GetComponent<ModularCharacterView>();
            CharacterAnimator = GetComponentInChildren<Animator>();
            if (VisualRoot == null)
            {
                VisualRoot = transform.Find("ModelRoot") ?? transform.Find("Visual") ?? transform;
            }
        }

        void Start()
        {
            activeTerrain = Terrain.activeTerrain ?? Object.FindAnyObjectByType<Terrain>();

            // Setup default village waypoints if none configured
            if (PatrolWaypoints == null || PatrolWaypoints.Count == 0)
            {
                PatrolWaypoints = new List<Vector3>
                {
                    new Vector3(0f, 0f, 1.5f),     // Well Plaza
                    new Vector3(8f, 0f, -5f),      // Market Bazaar
                    new Vector3(-10f, 0f, 7f),     // Communal Granary
                    new Vector3(-18f, 0f, 2f),     // Residential Avenue
                    new Vector3(-4f, 0f, -2f)      // Central Path
                };
            }

            PickNextWaypoint();
        }

        void Update()
        {
            if (waitTimer > 0f)
            {
                waitTimer -= Time.deltaTime;
                IsWalking = false;

                if (CharacterView != null)
                {
                    CharacterView.UpdateProceduralGait(0f, false, Time.deltaTime);
                }
                return;
            }

            // Move towards current waypoint
            Vector3 diff = CurrentTarget - transform.position;
            diff.y = 0f;
            float dist = diff.magnitude;

            if (dist <= ArrivalDistance)
            {
                // Arrived at destination: wait 3 to 6 seconds
                waitTimer = Random.Range(3.0f, 6.0f);
                PickNextWaypoint();
                return;
            }

            IsWalking = true;
            Vector3 moveDir = diff.normalized;
            float speedMultiplier = CharacterView != null ? CharacterView.DNA.GetLocomotionSpeedMultiplier() : 1.0f;
            Vector3 newPos = transform.position + moveDir * (WalkSpeed * speedMultiplier * Time.deltaTime);

            if (activeTerrain != null)
            {
                newPos.y = activeTerrain.SampleHeight(newPos);
            }

            transform.position = newPos;

            // Smooth rotation towards destination
            Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, TurnSpeed * Time.deltaTime);

            // Procedural natural harmonic cross-gait locomotion (opposing leg/arm swing)
            if (CharacterView != null)
            {
                CharacterView.UpdateProceduralGait(WalkSpeed, true, Time.deltaTime);
            }

            if (CharacterAnimator != null && CharacterAnimator.runtimeAnimatorController != null)
            {
                CharacterAnimator.SetFloat("Speed", WalkSpeed);
                CharacterAnimator.SetBool("IsMoving", true);
            }
        }

        void PickNextWaypoint()
        {
            if (PatrolWaypoints == null || PatrolWaypoints.Count == 0) return;
            CurrentWaypointIndex = (CurrentWaypointIndex + 1) % PatrolWaypoints.Count;
            CurrentTarget = PatrolWaypoints[CurrentWaypointIndex];
        }
    }
}
