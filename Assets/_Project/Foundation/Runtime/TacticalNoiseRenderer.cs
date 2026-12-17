using System;
using UnityEngine;

namespace WorldFoundation
{
    public sealed class TacticalNoiseRenderer : MonoBehaviour
    {
        public const int MaxRings = 16;
        public const int CircleSegments = 32;

        struct ActiveRing
        {
            public Vector3 Center;
            public float MaxRadius;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        readonly ActiveRing[] rings = new ActiveRing[MaxRings];
        LineRenderer[] linePool;
        readonly Vector3[] pointBuffer = new Vector3[CircleSegments + 1];
        static readonly Vector2[] unitCircle = PrecalculateUnitCircle();

        public WorldFoundationRunner Runner;
        public VillageSceneRouter Router;
        int lastProcessedNoiseHead = -1;

        static Vector2[] PrecalculateUnitCircle()
        {
            var pts = new Vector2[CircleSegments + 1];
            for (int i = 0; i <= CircleSegments; i++)
            {
                float angle = (i % CircleSegments) * (Mathf.PI * 2f / CircleSegments);
                pts[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return pts;
        }

        void Awake()
        {
            if (Runner == null) Runner = FindAnyObjectByType<WorldFoundationRunner>();
            if (Router == null) Router = FindAnyObjectByType<VillageSceneRouter>();
            InitLinePool();
        }

        void InitLinePool()
        {
            if (linePool != null) return;
            linePool = new LineRenderer[MaxRings];
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent") ?? Shader.Find("Standard");

            for (int i = 0; i < MaxRings; i++)
            {
                var go = new GameObject($"AcousticRing_{i}", typeof(LineRenderer));
                go.transform.SetParent(transform, false);
                var lr = go.GetComponent<LineRenderer>();
                lr.positionCount = CircleSegments + 1;
                lr.useWorldSpace = true;
                lr.startWidth = 0.12f;
                lr.endWidth = 0.12f;
                lr.loop = true;
                if (shader != null)
                {
                    var mat = new Material(shader);
                    lr.material = mat;
                }
                go.SetActive(false);
                linePool[i] = lr;
            }
        }

        public void EmitVisualPing(Vector3 center, float radius, float duration = 1.2f)
        {
            for (int i = 0; i < MaxRings; i++)
            {
                if (!rings[i].Active)
                {
                    rings[i].Center = center;
                    rings[i].MaxRadius = Mathf.Max(0.5f, radius);
                    rings[i].Duration = Mathf.Max(0.1f, duration);
                    rings[i].Elapsed = 0f;
                    rings[i].Active = true;
                    if (linePool != null && linePool[i] != null) linePool[i].gameObject.SetActive(true);
                    return;
                }
            }
        }

        void Update()
        {
            PollSimulationNoise();

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < MaxRings; i++)
            {
                if (!rings[i].Active) continue;

                rings[i].Elapsed += dt;
                float t = rings[i].Elapsed / rings[i].Duration;

                if (t >= 1f)
                {
                    rings[i].Active = false;
                    if (linePool != null && linePool[i] != null) linePool[i].gameObject.SetActive(false);
                    continue;
                }

                float currentRadius = rings[i].MaxRadius * (1f - Mathf.Exp(-3.5f * t));
                float alpha = Mathf.Clamp01(1f - t);
                Color ringColor = new Color(0.25f, 0.85f, 1f, alpha * 0.75f);

                if (linePool != null && linePool[i] != null)
                {
                    var lr = linePool[i];
                    lr.startColor = ringColor;
                    lr.endColor = ringColor;

                    Vector3 center = rings[i].Center;
                    for (int p = 0; p <= CircleSegments; p++)
                    {
                        pointBuffer[p] = new Vector3(
                            center.x + unitCircle[p].x * currentRadius,
                            center.y + 0.12f,
                            center.z + unitCircle[p].y * currentRadius
                        );
                    }
                    lr.SetPositions(pointBuffer);
                }
            }
        }

        void PollSimulationNoise()
        {
            if (Runner?.Survival == null || Router == null || Router.CurrentVillage < 0) return;
            if (Router.CurrentVillage >= Runner.World.Villages.Count) return;

            string vId = Runner.World.Villages[Router.CurrentVillage].Definition.Id;
            var hab = Runner.Survival.FindHabitat(vId);
            if (hab == null || hab.NoiseEvents == null) return;

            int head = hab.NoiseEventHead;
            if (lastProcessedNoiseHead == -1)
            {
                lastProcessedNoiseHead = head;
                return;
            }

            if (head != lastProcessedNoiseHead)
            {
                int count = hab.NoiseEvents.Length;
                int current = lastProcessedNoiseHead;
                while (current != head)
                {
                    var evt = hab.NoiseEvents[current];
                    if (evt.Radius > 0)
                    {
                        EmitVisualPing(new Vector3((float)evt.X, 0.1f, (float)evt.Z), (float)evt.Radius, 1.2f);
                    }
                    current = (current + 1) % count;
                }
                lastProcessedNoiseHead = head;
            }
        }
    }
}
