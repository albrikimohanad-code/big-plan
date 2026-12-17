using System;
using UnityEngine;
using Unity.Collections;
using Unity.Jobs;

namespace WorldFoundation
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VisionConeView : MonoBehaviour
    {
        public SurvivorView BoundSurvivor;
        [Range(10f, 160f)] public float FOV = 80f;
        [Min(1f)] public float MaxDistance = 16f;
        [Min(0.5f)] public float NearDistance = 6f;
        [Range(8, 128)] public int RayCount = 64;
        public GuardAlertState AlertState = GuardAlertState.Green;
        public bool IsHighlighted;
        public LayerMask RaycastLayers;

        NativeArray<RaycastCommand> commands;
        NativeArray<RaycastHit> results;
        JobHandle jobHandle;
        bool hasPendingJob;

        Mesh coneMesh;
        MeshFilter meshFilter;
        MeshRenderer meshRenderer;
        MaterialPropertyBlock propBlock;

        Vector3[] vertices;
        int[] triangles;
        Color32[] colors;

        void Awake()
        {
            if (BoundSurvivor == null) BoundSurvivor = GetComponentInParent<SurvivorView>();

            vertices = new Vector3[RayCount + 1];
            colors = new Color32[RayCount + 1];
            int triCount = (RayCount - 1) * 3;
            triangles = new int[triCount];

            for (int i = 0; i < RayCount - 1; i++)
            {
                triangles[i * 3 + 0] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }

            commands = new NativeArray<RaycastCommand>(RayCount, Allocator.Persistent);
            results = new NativeArray<RaycastHit>(RayCount, Allocator.Persistent);

            coneMesh = new Mesh { name = "VisionConeMesh" };
            coneMesh.MarkDynamic();

            meshFilter = GetComponent<MeshFilter>();
            meshRenderer = GetComponent<MeshRenderer>();
            meshFilter.sharedMesh = coneMesh;
            propBlock = new MaterialPropertyBlock();

            if (meshRenderer.sharedMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent") ?? Shader.Find("Standard");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = new Color(0.2f, 0.9f, 0.3f, 0.35f);
                    meshRenderer.sharedMaterial = mat;
                }
            }

            if (RaycastLayers.value == 0)
            {
                RaycastLayers = LayerMask.GetMask("Default", "Obstacles", "DynamicBuildings");
                if (RaycastLayers.value == 0) RaycastLayers = ~0;
            }
        }

        void OnDisable()
        {
            if (hasPendingJob)
            {
                jobHandle.Complete();
                hasPendingJob = false;
            }
        }

        void OnDestroy()
        {
            if (hasPendingJob)
            {
                jobHandle.Complete();
                hasPendingJob = false;
            }
            if (commands.IsCreated) commands.Dispose();
            if (results.IsCreated) results.Dispose();
            if (coneMesh != null) Destroy(coneMesh);
        }

        void Update()
        {
            if (BoundSurvivor != null && BoundSurvivor.State != null)
            {
                var s = BoundSurvivor.State;
                AlertState = s.AlertState;
                if (!s.Alive || s.Action == SurvivalAction.Sleeping || s.IsUnconscious)
                {
                    if (meshRenderer != null && meshRenderer.enabled) meshRenderer.enabled = false;
                    return;
                }
            }

            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null && k.tabKey.wasPressedThisFrame)
            {
                IsHighlighted = !IsHighlighted;
            }

            bool isGuard = BoundSurvivor != null && BoundSurvivor.Profile?.Traits != null && BoundSurvivor.Profile.Traits.IsNightGuard;
            bool isPatrolling = BoundSurvivor != null && BoundSurvivor.State != null && BoundSurvivor.State.Action == SurvivalAction.Patrolling;
            bool isAlerted = AlertState != GuardAlertState.Green;
            bool shouldRender = isGuard || isPatrolling || isAlerted || IsHighlighted;

            if (meshRenderer != null && meshRenderer.enabled != shouldRender)
            {
                meshRenderer.enabled = shouldRender;
            }

            if (!shouldRender)
            {
                return;
            }

            if (hasPendingJob)
            {
                jobHandle.Complete();
                hasPendingJob = false;
            }

            Vector3 origin = transform.position + Vector3.up * 0.35f;
            float halfFov = FOV * 0.5f;
            var qp = new QueryParameters(layerMask: RaycastLayers.value);

            for (int i = 0; i < RayCount; i++)
            {
                float angle = -halfFov + (FOV / (RayCount - 1)) * i;
                Vector3 worldDir = Quaternion.Euler(0, angle, 0) * transform.forward;
                commands[i] = new RaycastCommand(origin, worldDir, qp, MaxDistance);
            }

            jobHandle = RaycastCommand.ScheduleBatch(commands, results, 16);
            hasPendingJob = true;
        }

        void LateUpdate()
        {
            if (!hasPendingJob) return;

            jobHandle.Complete();
            hasPendingJob = false;

            vertices[0] = new Vector3(0, 0.1f, 0);
            colors[0] = GetAlertColor(AlertState, true);

            float halfFov = FOV * 0.5f;
            for (int i = 0; i < RayCount; i++)
            {
                float angle = -halfFov + (FOV / (RayCount - 1)) * i;
                Vector3 localDir = Quaternion.Euler(0, angle, 0) * Vector3.forward;

                float dist = MaxDistance;
                if (results[i].collider != null && results[i].distance > 0)
                {
                    dist = results[i].distance;
                }

                vertices[i + 1] = localDir * dist + Vector3.up * 0.1f;
                colors[i + 1] = GetAlertColor(AlertState, dist <= NearDistance);
            }

            coneMesh.SetVertices(vertices);
            coneMesh.SetColors(colors);
            coneMesh.SetTriangles(triangles, 0, false);
            coneMesh.RecalculateBounds();

            Color baseTint = GetAlertColor(AlertState, false);
            if (IsHighlighted) baseTint.a = Mathf.Min(0.75f, baseTint.a * 1.6f);
            propBlock.SetColor("_BaseColor", baseTint);
            propBlock.SetColor("_Color", baseTint);
            meshRenderer.SetPropertyBlock(propBlock);
        }

        public static Color32 GetAlertColor(GuardAlertState state, bool isNear)
        {
            if (state == GuardAlertState.Red)
                return isNear ? new Color32(255, 30, 30, 190) : new Color32(230, 50, 50, 110);
            if (state == GuardAlertState.Yellow)
                return isNear ? new Color32(255, 200, 20, 180) : new Color32(220, 180, 30, 95);
            return isNear ? new Color32(30, 240, 70, 160) : new Color32(40, 210, 80, 75);
        }
    }
}
