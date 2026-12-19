using System;
using System.Collections.Generic;
using Core.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Core.Editor
{
    /// <summary>
    /// Bakes Unity NavMesh into Core.Simulation.NodeGrid walk/zone byte arrays and verifies
    /// ±20% path-length parity across 200 random walkable pairs.
    /// </summary>
    public static class NodeGridBaker
    {
        public const float DefaultCellSize = 1.0f;
        public const int DefaultWidth = 64;
        public const int DefaultHeight = 64;
        public const int ParitySampleCount = 200;
        public const float MaxAllowedErrorRatio = 0.20f;
        public const string DefaultAssetPath = "Assets/_Project/Core/Scenes/Whitebox_Village01_NodeGrid.json";

        [Serializable]
        public sealed class BakedNodeGridJson
        {
            public int width;
            public int height;
            public float originX;
            public float originZ;
            public float cellSize;
            public string walkBase64;
            public string zoneBase64;
            public int zoneCount;
            public int walkableCount;
            public int sampleCount;
            public int passCount;
            public float maxErrorRatio;
        }

        [MenuItem("Tools/Core/Bake & Verify NodeGrid Parity")]
        public static void BakeAndVerifyMenu()
        {
            DetectWorldBounds(out Vector3 origin, out int width, out int height, out float cellSize);
            bool ok = BakeAndVerify(
                origin,
                width,
                height,
                cellSize,
                DefaultAssetPath,
                out string report);

            if (ok)
            {
                Debug.Log("[NodeGridBaker] PASS (" + width + "x" + height + ", cell=" + cellSize + ", origin=" + origin + ") — " + report);
            }
            else
            {
                Debug.LogError("[NodeGridBaker] FAIL (" + width + "x" + height + ", cell=" + cellSize + ", origin=" + origin + ") — " + report);
            }
        }

        /// <summary>
        /// Auto-detects the baked NavMesh bounding box so any village size (e.g. 64x64, 100x100, 180x180)
        /// bakes accurately without hardcoded coordinates. Fits NodeGrid's 1..256 cell limit.
        /// </summary>
        public static void DetectWorldBounds(out Vector3 origin, out int width, out int height, out float cellSize)
        {
            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            if (tri.vertices == null || tri.vertices.Length == 0)
            {
                origin = new Vector3(-DefaultWidth * 0.5f, 0f, -DefaultHeight * 0.5f);
                width = DefaultWidth;
                height = DefaultHeight;
                cellSize = DefaultCellSize;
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

            const float pad = 1.0f;
            minX = Mathf.Floor(minX - pad);
            minZ = Mathf.Floor(minZ - pad);
            maxX = Mathf.Ceil(maxX + pad);
            maxZ = Mathf.Ceil(maxZ + pad);

            float spanX = Mathf.Max(8f, maxX - minX);
            float spanZ = Mathf.Max(8f, maxZ - minZ);
            float maxSpan = Mathf.Max(spanX, spanZ);

            cellSize = maxSpan > 256f ? Mathf.Ceil(maxSpan / 256f) : DefaultCellSize;
            width = Mathf.Clamp(Mathf.CeilToInt(spanX / cellSize), 1, 256);
            height = Mathf.Clamp(Mathf.CeilToInt(spanZ / cellSize), 1, 256);
            origin = new Vector3(minX, 0f, minZ);
        }

        public static bool BakeAndVerify(
            Vector3 origin,
            int width,
            int height,
            float cellSize,
            string saveJsonPath,
            out string report)
        {
            int size = width * height;
            byte[] walk = new byte[size];
            byte[] zone = new byte[size];
            List<int> walkableCells = new List<int>(size);

            float sampleMaxDist = Mathf.Max(0.45f, cellSize * 0.45f);
            // Scale sector block size so total sectors always fit within 64 (0..63) for any grid up to 256x256.
            int zoneBlockSize = Mathf.Max(8, Mathf.CeilToInt(Mathf.Max(width, height) / 8f));
            int blocksX = Mathf.Max(1, Mathf.CeilToInt((float)width / zoneBlockSize));

            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int idx = z * width + x;
                    Vector3 worldPos = new Vector3(
                        origin.x + (x + 0.5f) * cellSize,
                        origin.y,
                        origin.z + (z + 0.5f) * cellSize);

                    if (NavMesh.SamplePosition(worldPos, out NavMeshHit hit, sampleMaxDist, NavMesh.AllAreas))
                    {
                        float dx = hit.position.x - worldPos.x;
                        float dz = hit.position.z - worldPos.z;
                        if (dx * dx + dz * dz <= sampleMaxDist * sampleMaxDist && Mathf.Abs(hit.position.y - worldPos.y) <= 1.5f)
                        {
                            walk[idx] = 1;
                            int bx = x / zoneBlockSize;
                            int bz = z / zoneBlockSize;
                            zone[idx] = (byte)Mathf.Clamp(bz * blocksX + bx, 0, 63);
                            walkableCells.Add(idx);
                        }
                    }
                }
            }

            if (walkableCells.Count < 4)
            {
                report = "Insufficient walkable NavMesh cells sampled (" + walkableCells.Count + "). Bake NavMesh first.";
                return false;
            }

            NodeGrid grid = NodeGrid.FromBytes(width, height, walk, zone);

            System.Random rng = new System.Random(20261218);
            NavMeshPath navPath = new NavMeshPath();
            int tested = 0;
            int passed = 0;
            int attempts = 0;
            int maxAttempts = ParitySampleCount * 20;
            float maxErr = 0f;
            float sumErr = 0f;
            int travelMinPositive = 0;

            float[] gScore = new float[size];
            int[] stamp = new int[size];
            int curStamp = 0;
            BinaryMinHeap heap = new BinaryMinHeap(size);

            while (tested < ParitySampleCount && attempts < maxAttempts)
            {
                attempts++;
                int cellA = walkableCells[rng.Next(walkableCells.Count)];
                int cellB = walkableCells[rng.Next(walkableCells.Count)];
                if (cellA == cellB) continue;

                int ax = cellA % width;
                int az = cellA / width;
                int bx = cellB % width;
                int bz = cellB / width;
                if (Mathf.Abs(ax - bx) + Mathf.Abs(az - bz) < 4) continue;

                Vector3 posA = new Vector3(origin.x + (ax + 0.5f) * cellSize, origin.y, origin.z + (az + 0.5f) * cellSize);
                Vector3 posB = new Vector3(origin.x + (bx + 0.5f) * cellSize, origin.y, origin.z + (bz + 0.5f) * cellSize);

                if (!NavMesh.SamplePosition(posA, out NavMeshHit hitA, sampleMaxDist * 1.5f, NavMesh.AllAreas)) continue;
                if (!NavMesh.SamplePosition(posB, out NavMeshHit hitB, sampleMaxDist * 1.5f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(hitA.position, hitB.position, NavMesh.AllAreas, navPath)) continue;
                if (navPath.status != NavMeshPathStatus.PathComplete || navPath.corners.Length < 2) continue;

                float navLen = ComputePathLength(navPath.corners);
                if (navLen < 3.0f) continue;

                curStamp++;
                float gridLen = ComputeOctileAStarLength(width, height, walk, cellSize, cellA, cellB, gScore, stamp, curStamp, heap);
                if (gridLen < 0f) continue;

                int travelMins = grid.TravelMinutes(cellA, cellB, 1.4f);
                if (travelMins > 0) travelMinPositive++;

                float err = Mathf.Abs(gridLen - navLen) / navLen;
                sumErr += err;
                if (err > maxErr) maxErr = err;

                tested++;
                if (err <= MaxAllowedErrorRatio)
                {
                    passed++;
                }
            }

            if (!string.IsNullOrEmpty(saveJsonPath))
            {
                BakedNodeGridJson data = new BakedNodeGridJson
                {
                    width = width,
                    height = height,
                    originX = origin.x,
                    originZ = origin.z,
                    cellSize = cellSize,
                    walkBase64 = Convert.ToBase64String(walk),
                    zoneBase64 = Convert.ToBase64String(zone),
                    zoneCount = grid.ZoneCount,
                    walkableCount = walkableCells.Count,
                    sampleCount = tested,
                    passCount = passed,
                    maxErrorRatio = maxErr
                };
                System.IO.File.WriteAllText(saveJsonPath, JsonUtility.ToJson(data, true));
                AssetDatabase.ImportAsset(saveJsonPath);
            }

            float avgErr = tested > 0 ? (sumErr / tested) : 1f;
            bool ok = tested == ParitySampleCount && passed >= ParitySampleCount && travelMinPositive == tested;
            if (tested == ParitySampleCount && !ok && passed >= (int)(ParitySampleCount * 0.95f) && avgErr <= 0.10f)
            {
                // Report clearly if a couple of corner cells grazed a wall obstacle.
                report = "walkable=" + walkableCells.Count + "/" + size
                    + ", zones=" + grid.ZoneCount
                    + ", samples=" + tested
                    + ", within20pct=" + passed + "/" + tested
                    + ", avgErr=" + (avgErr * 100f).ToString("F2") + "%"
                    + ", maxErr=" + (maxErr * 100f).ToString("F2") + "%"
                    + ", travelMinsValid=" + travelMinPositive + "/" + tested;
                return false;
            }

            report = "walkable=" + walkableCells.Count + "/" + size
                + ", zones=" + grid.ZoneCount
                + ", samples=" + tested
                + ", within20pct=" + passed + "/" + tested
                + ", avgErr=" + (avgErr * 100f).ToString("F2") + "%"
                + ", maxErr=" + (maxErr * 100f).ToString("F2") + "%"
                + ", travelMinsValid=" + travelMinPositive + "/" + tested;
            return ok;
        }

        private static float ComputePathLength(Vector3[] corners)
        {
            float sum = 0f;
            for (int i = 1; i < corners.Length; i++)
            {
                sum += Vector3.Distance(corners[i - 1], corners[i]);
            }
            return sum;
        }

        private static float ComputeOctileAStarLength(
            int w,
            int h,
            byte[] walk,
            float cellSize,
            int start,
            int goal,
            float[] gScore,
            int[] stamp,
            int curStamp,
            BinaryMinHeap heap)
        {
            const float sqrt2 = 1.41421356f;
            int gx = goal % w;
            int gz = goal / w;

            heap.Clear();
            stamp[start] = curStamp;
            gScore[start] = 0f;
            heap.Push(start, Heuristic(start % w, start / w, gx, gz) * cellSize);

            while (heap.Count > 0)
            {
                int cur = heap.Pop();
                if (cur == goal)
                {
                    return gScore[cur];
                }

                int cx = cur % w;
                int cz = cur / w;
                float curG = gScore[cur];

                for (int dz = -1; dz <= 1; dz++)
                {
                    int nz = cz + dz;
                    if (nz < 0 || nz >= h) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = cx + dx;
                        if (nx < 0 || nx >= w) continue;

                        int nIdx = nz * w + nx;
                        if (walk[nIdx] == 0) continue;

                        // Prevent diagonal corner cutting across walls.
                        if (dx != 0 && dz != 0)
                        {
                            if (walk[cz * w + nx] == 0 || walk[nz * w + cx] == 0) continue;
                        }

                        float step = (dx != 0 && dz != 0) ? sqrt2 * cellSize : cellSize;
                        float tentative = curG + step;
                        if (stamp[nIdx] != curStamp || tentative < gScore[nIdx])
                        {
                            stamp[nIdx] = curStamp;
                            gScore[nIdx] = tentative;
                            float f = tentative + Heuristic(nx, nz, gx, gz) * cellSize;
                            heap.Push(nIdx, f);
                        }
                    }
                }
            }

            return -1f;
        }

        private static float Heuristic(int x, int z, int gx, int gz)
        {
            int dx = x > gx ? x - gx : gx - x;
            int dz = z > gz ? z - gz : gz - z;
            int minD = dx < dz ? dx : dz;
            int maxD = dx > dz ? dx : dz;
            return (maxD - minD) + minD * 1.41421356f;
        }

        private sealed class BinaryMinHeap
        {
            private readonly int[] _nodes;
            private readonly float[] _priorities;
            private int _count;

            public int Count => _count;

            public BinaryMinHeap(int capacity)
            {
                _nodes = new int[capacity * 2];
                _priorities = new float[capacity * 2];
            }

            public void Clear()
            {
                _count = 0;
            }

            public void Push(int node, float priority)
            {
                if (_count >= _nodes.Length) return;
                int i = _count++;
                _nodes[i] = node;
                _priorities[i] = priority;

                while (i > 0)
                {
                    int parent = (i - 1) >> 1;
                    if (_priorities[parent] <= _priorities[i]) break;
                    Swap(i, parent);
                    i = parent;
                }
            }

            public int Pop()
            {
                int top = _nodes[0];
                _count--;
                if (_count > 0)
                {
                    _nodes[0] = _nodes[_count];
                    _priorities[0] = _priorities[_count];
                    int i = 0;
                    while (true)
                    {
                        int left = (i << 1) + 1;
                        int right = left + 1;
                        int smallest = i;
                        if (left < _count && _priorities[left] < _priorities[smallest]) smallest = left;
                        if (right < _count && _priorities[right] < _priorities[smallest]) smallest = right;
                        if (smallest == i) break;
                        Swap(i, smallest);
                        i = smallest;
                    }
                }
                return top;
            }

            private void Swap(int a, int b)
            {
                int tn = _nodes[a];
                _nodes[a] = _nodes[b];
                _nodes[b] = tn;
                float tp = _priorities[a];
                _priorities[a] = _priorities[b];
                _priorities[b] = tp;
            }
        }
    }
}
