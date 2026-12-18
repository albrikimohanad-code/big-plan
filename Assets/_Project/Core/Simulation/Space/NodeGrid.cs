using System;

namespace Core.Simulation
{
    public sealed class NodeGrid
    {
        private const int MaxZones = 64;
        private const ushort Unreachable = ushort.MaxValue;
        private const float DefaultWalkMps = 1.4f;

        private readonly int _w;
        private readonly int _h;
        private readonly byte[] _walk;
        private readonly byte[] _zone;
        private int _zoneCount;
        private ushort[] _zoneMeters;

        private NodeGrid(int w, int h, byte[] walk, byte[] zone)
        {
            _w = w;
            _h = h;
            _walk = walk;
            _zone = zone;
            _zoneCount = 0;
            _zoneMeters = Array.Empty<ushort>();
        }

        public int Width => _w;
        public int Height => _h;
        public int ZoneCount => _zoneCount;

        public static NodeGrid FromBytes(int w, int h, byte[] walk, byte[] zone)
        {
            if (w <= 0 || h <= 0 || w > 256 || h > 256)
            {
                throw new ArgumentOutOfRangeException(nameof(w), "NodeGrid dimensions must be in 1..256.");
            }
            int size = w * h;
            if (walk == null || walk.Length != size)
            {
                throw new ArgumentException("walk buffer length must equal w * h.", nameof(walk));
            }
            if (zone == null || zone.Length != size)
            {
                throw new ArgumentException("zone buffer length must equal w * h.", nameof(zone));
            }

            byte[] walkCopy = new byte[size];
            byte[] zoneCopy = new byte[size];
            Buffer.BlockCopy(walk, 0, walkCopy, 0, size);
            Buffer.BlockCopy(zone, 0, zoneCopy, 0, size);

            NodeGrid grid = new NodeGrid(w, h, walkCopy, zoneCopy);
            grid.BuildZoneTable();
            return grid;
        }

        public void BuildZoneTable()
        {
            int size = _w * _h;
            int maxZoneId = -1;

            for (int i = 0; i < size; i++)
            {
                if (_walk[i] != 0 && _zone[i] < MaxZones && _zone[i] > maxZoneId)
                {
                    maxZoneId = _zone[i];
                }
            }

            _zoneCount = maxZoneId + 1;
            if (_zoneCount <= 0)
            {
                _zoneMeters = Array.Empty<ushort>();
                return;
            }

            int zc = _zoneCount;
            _zoneMeters = new ushort[zc * zc];
            for (int i = 0; i < _zoneMeters.Length; i++)
            {
                _zoneMeters[i] = Unreachable;
            }
            for (int z = 0; z < zc; z++)
            {
                _zoneMeters[z * zc + z] = 0;
            }

            // Pick a canonical walkable representative (portal/centroid) cell per zone.
            long[] sumX = new long[zc];
            long[] sumZ = new long[zc];
            int[] cnt = new int[zc];

            for (int y = 0; y < _h; y++)
            {
                int row = y * _w;
                for (int x = 0; x < _w; x++)
                {
                    int idx = row + x;
                    if (_walk[idx] == 0) continue;
                    int z = _zone[idx];
                    if (z >= zc) continue;
                    sumX[z] += x;
                    sumZ[z] += y;
                    cnt[z]++;
                }
            }

            int[] repCell = new int[zc];
            long[] bestDistSq = new long[zc];
            for (int z = 0; z < zc; z++)
            {
                repCell[z] = -1;
                bestDistSq[z] = long.MaxValue;
            }

            for (int y = 0; y < _h; y++)
            {
                int row = y * _w;
                for (int x = 0; x < _w; x++)
                {
                    int idx = row + x;
                    if (_walk[idx] == 0) continue;
                    int z = _zone[idx];
                    if (z >= zc || cnt[z] == 0) continue;

                    long cx = sumX[z] / cnt[z];
                    long cy = sumZ[z] / cnt[z];
                    long dx = x - cx;
                    long dy = y - cy;
                    long dSq = dx * dx + dy * dy;
                    if (dSq < bestDistSq[z])
                    {
                        bestDistSq[z] = dSq;
                        repCell[z] = idx;
                    }
                }
            }

            // Run 4-connected BFS from each zone representative cell on the full walkable grid.
            int[] dist = new int[size];
            int[] queue = new int[size];
            int[] minToZone = new int[zc];

            int[] rawDist = new int[zc * zc];
            for (int i = 0; i < rawDist.Length; i++)
            {
                rawDist[i] = int.MaxValue;
            }

            for (int za = 0; za < zc; za++)
            {
                int start = repCell[za];
                if (start < 0)
                {
                    continue;
                }

                for (int i = 0; i < size; i++)
                {
                    dist[i] = -1;
                }
                for (int z = 0; z < zc; z++)
                {
                    minToZone[z] = int.MaxValue;
                }

                int head = 0;
                int tail = 0;
                dist[start] = 0;
                queue[tail++] = start;

                while (head < tail)
                {
                    int cur = queue[head++];
                    int curD = dist[cur];
                    int x = cur % _w;
                    int y = cur / _w;

                    int zCur = _zone[cur];
                    if (zCur < zc && curD < minToZone[zCur])
                    {
                        minToZone[zCur] = curD;
                    }

                    // 4-connected neighbors
                    if (x > 0)
                    {
                        int nb = cur - 1;
                        if (_walk[nb] != 0 && dist[nb] < 0) { dist[nb] = curD + 1; queue[tail++] = nb; }
                    }
                    if (x + 1 < _w)
                    {
                        int nb = cur + 1;
                        if (_walk[nb] != 0 && dist[nb] < 0) { dist[nb] = curD + 1; queue[tail++] = nb; }
                    }
                    if (y > 0)
                    {
                        int nb = cur - _w;
                        if (_walk[nb] != 0 && dist[nb] < 0) { dist[nb] = curD + 1; queue[tail++] = nb; }
                    }
                    if (y + 1 < _h)
                    {
                        int nb = cur + _w;
                        if (_walk[nb] != 0 && dist[nb] < 0) { dist[nb] = curD + 1; queue[tail++] = nb; }
                    }
                }

                for (int zb = 0; zb < zc; zb++)
                {
                    if (za == zb)
                    {
                        rawDist[za * zc + zb] = 0;
                        continue;
                    }

                    int rB = repCell[zb];
                    if (rB >= 0 && dist[rB] >= 0)
                    {
                        rawDist[za * zc + zb] = dist[rB];
                    }
                    else if (minToZone[zb] < int.MaxValue)
                    {
                        rawDist[za * zc + zb] = minToZone[zb];
                    }
                }
            }

            // Symmetrize into _zoneMeters so TravelMinutes(a,b) == TravelMinutes(b,a).
            for (int za = 0; za < zc; za++)
            {
                for (int zb = za + 1; zb < zc; zb++)
                {
                    int ab = rawDist[za * zc + zb];
                    int ba = rawDist[zb * zc + za];
                    int best;
                    if (ab == int.MaxValue && ba == int.MaxValue)
                    {
                        continue;
                    }
                    if (ab == int.MaxValue) best = ba;
                    else if (ba == int.MaxValue) best = ab;
                    else best = (ab + ba + 1) / 2;

                    ushort val = best >= Unreachable ? (ushort)(Unreachable - 1) : (ushort)best;
                    _zoneMeters[za * zc + zb] = val;
                    _zoneMeters[zb * zc + za] = val;
                }
            }
        }

        public int TravelMinutes(int cellA, int cellB, float walkMps)
        {
            int size = _w * _h;
            if (cellA < 0 || cellB < 0 || cellA >= size || cellB >= size)
            {
                return -1;
            }
            if (cellA == cellB)
            {
                return 0;
            }
            if (_walk[cellA] == 0 || _walk[cellB] == 0)
            {
                return -1;
            }

            float mps = walkMps > 0f ? walkMps : DefaultWalkMps;
            float metersPerMin = mps * 60f;

            byte za = _zone[cellA];
            byte zb = _zone[cellB];

            float distMeters;
            if (za == zb)
            {
                int ax = cellA % _w;
                int ay = cellA / _w;
                int bx = cellB % _w;
                int by = cellB / _w;
                int dx = ax > bx ? ax - bx : bx - ax;
                int dy = ay > by ? ay - by : by - ay;
                int minD = dx < dy ? dx : dy;
                int maxD = dx > dy ? dx : dy;
                // Octile distance (1 m cells)
                distMeters = (maxD - minD) + minD * 1.41421356f;
            }
            else
            {
                if (za >= _zoneCount || zb >= _zoneCount)
                {
                    return -1;
                }
                ushort tableDist = _zoneMeters[za * _zoneCount + zb];
                if (tableDist == Unreachable)
                {
                    return -1;
                }
                distMeters = tableDist;
            }

            int mins = (int)MathF.Ceiling(distMeters / metersPerMin);
            return mins < 1 ? 1 : mins;
        }
    }
}
