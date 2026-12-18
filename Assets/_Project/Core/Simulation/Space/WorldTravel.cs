namespace Core.Simulation
{
    public sealed class WorldTravel
    {
        private readonly int _maxNodes;
        private readonly int[] _dist;
        private readonly bool[] _visited;

        public WorldTravel(int maxNodes)
        {
            if (maxNodes < 1)
            {
                maxNodes = 1;
            }
            _maxNodes = maxNodes;
            _dist = new int[maxNodes];
            _visited = new bool[maxNodes];
        }

        public int TravelMinutes(SimWorld w, int nodeA, int nodeB)
        {
            if (w == null)
            {
                return -1;
            }
            int n = w.NodeCount;
            if (n > _maxNodes || nodeA < 0 || nodeB < 0 || nodeA >= n || nodeB >= n)
            {
                return -1;
            }
            if (nodeA == nodeB)
            {
                return 0;
            }

            const int inf = int.MaxValue / 2;
            for (int i = 0; i < n; i++)
            {
                _dist[i] = inf;
                _visited[i] = false;
            }
            _dist[nodeA] = 0;

            int linkCount = w.LinkCount;

            for (int iter = 0; iter < n; iter++)
            {
                int u = -1;
                int best = inf;
                for (int i = 0; i < n; i++)
                {
                    if (!_visited[i] && _dist[i] < best)
                    {
                        best = _dist[i];
                        u = i;
                    }
                }

                if (u < 0 || u == nodeB)
                {
                    break;
                }

                _visited[u] = true;

                for (int l = 0; l < linkCount; l++)
                {
                    ref WorldLink link = ref w.Links[l];
                    int v;
                    if (link.A == u) v = link.B;
                    else if (link.B == u) v = link.A;
                    else continue;

                    if (v < 0 || v >= n || _visited[v])
                    {
                        continue;
                    }

                    int cand = best + link.TravelMinutes;
                    if (cand < _dist[v])
                    {
                        _dist[v] = cand;
                    }
                }
            }

            return _dist[nodeB] >= inf ? -1 : _dist[nodeB];
        }
    }
}
