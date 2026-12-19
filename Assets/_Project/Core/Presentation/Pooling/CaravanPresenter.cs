using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Pure read-only pooled caravan cube renderer (zero GC, reuses shared assets).
    /// Lerps up to 4 trade caravan cubes along the straight lane between TradeGate (18) and MarketSell (8)
    /// strictly from Core.Simulation CaravanRecord DepartTick..ArriveTick Progress01.
    /// </summary>
    public sealed class CaravanPresenter : MonoBehaviour
    {
        public const int MaxVisibleCaravans = 4;

        public SimBridge Bridge;
        private readonly GameObject[] _cubes = new GameObject[MaxVisibleCaravans];
        private readonly Renderer[] _cubeRenderers = new Renderer[MaxVisibleCaravans];
        private readonly Material[] _goodMats = new UnityEngine.Material[EconomyRules.GoodCount];
        private GameObject _borderGateArch;
        private Renderer _borderGateRenderer;
        private Vector3 _gatePos;
        private Vector3 _marketPos;
        private bool _anchorsResolved;
        private int _activeVisibleCount;
        private Material _sharedMat;
        private Material _alertMat;

        public int ActiveVisibleCount => _activeVisibleCount;

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;
        }

        private void EnsureAnchors()
        {
            if (_anchorsResolved) return;
            _gatePos = new Vector3(40f, 0.55f, -15f);
            _marketPos = new Vector3(16f, 0.55f, -2f);
            bool foundGate = false;
            bool foundMkt = false;

            for (int i = 0; i < ActivityRegistry.ZoneCount; i++)
            {
                ActivityZone z = ActivityRegistry.Zones[i];
                if (z == null) continue;
                if (z.SimZoneId == SimZones.ZoneTradeGate)
                {
                    _gatePos = z.transform.position + new Vector3(0f, 0.55f, 0f);
                    foundGate = true;
                    Renderer r = z.GetComponent<Renderer>();
                    if (r != null && _sharedMat == null) _sharedMat = r.sharedMaterial;
                }
                else if (z.Kind == ActivityKind.MarketSell && !foundMkt)
                {
                    _marketPos = z.transform.position + new Vector3(0f, 0.55f, 0f);
                    foundMkt = true;
                }
                else if (z.SimZoneId == SimZones.ZoneBakery) AssignGoodMat(GoodId.Bread, z);
                else if (z.SimZoneId == SimZones.ZoneMine) AssignGoodMat(GoodId.Ore, z);
                else if (z.SimZoneId == SimZones.ZoneSmithy) AssignGoodMat(GoodId.Tools, z);
                else if (z.SimZoneId == SimZones.ZoneClinic) AssignGoodMat(GoodId.Remedy, z);
                else if (z.Kind == ActivityKind.Work && z.SimZoneId < 0) AssignGoodMat(GoodId.Grain, z);
                else if (z.Kind == ActivityKind.RestInn && z.SimZoneId < 0) AssignGoodMat(GoodId.Meal, z);
            }

            if (Bridge != null && Bridge.MaterialPalette != null)
            {
                _alertMat = Bridge.MaterialPalette.GuardAlert != null ? Bridge.MaterialPalette.GuardAlert : Bridge.MaterialPalette.PreviewRed;
            }
            if (_sharedMat == null && Bridge != null && Bridge.MaterialPalette != null)
            {
                _sharedMat = Bridge.MaterialPalette.LanternOn != null
                    ? Bridge.MaterialPalette.LanternOn
                    : Bridge.MaterialPalette.PreviewYellow;
            }

            if (_borderGateArch == null && foundGate)
            {
                _borderGateArch = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _borderGateArch.name = "BorderGate_ExternalThreat";
                Collider col = _borderGateArch.GetComponent<Collider>();
                if (col != null) Destroy(col);
                _borderGateArch.transform.position = _gatePos + new Vector3(2.8f, 1.55f, 0f);
                _borderGateArch.transform.localScale = new Vector3(0.7f, 3.8f, 5.2f);
                _borderGateRenderer = _borderGateArch.GetComponent<Renderer>();
                if (_borderGateRenderer != null && _sharedMat != null) _borderGateRenderer.sharedMaterial = _sharedMat;
            }

            _anchorsResolved = foundGate || foundMkt;
        }

        private void AssignGoodMat(GoodId gid, ActivityZone z)
        {
            Renderer r = z.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null)
            {
                _goodMats[(int)gid] = r.sharedMaterial;
            }
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized || Bridge.World == null) return;
            EnsureAnchors();

            SimWorld w = Bridge.World;
            if (w.Caravans == null || w.CaravanCount <= 0) return;

            int activeNode = Bridge.ActiveNodeIndex;
            long now = w.Clock.Tick;
            int shown = 0;
            bool anyAmbush = false;

            for (int i = 0; i < w.CaravanCount; i++)
            {
                if (w.Caravans[i].State == (byte)CaravanState.Ambushed) anyAmbush = true;
            }

            if (_borderGateRenderer != null)
            {
                bool threat = anyAmbush || (w.NodeCount > 3 && w.Nodes[3].VacuumMinutes > 0);
                Material gateMat = (threat && _alertMat != null) ? _alertMat : _sharedMat;
                if (gateMat != null && _borderGateRenderer.sharedMaterial != gateMat)
                {
                    _borderGateRenderer.sharedMaterial = gateMat;
                }
            }

            for (int i = 0; i < w.CaravanCount && shown < MaxVisibleCaravans; i++)
            {
                ref readonly CaravanRecord c = ref w.Caravans[i];
                if (c.State != (byte)CaravanState.InTransit) continue;
                if (c.OriginNode != activeNode && c.DestNode != activeNode) continue;

                long dur = c.ArriveTick - c.DepartTick;
                float t = dur > 0 ? Mathf.Clamp01((float)(now - c.DepartTick) / dur) : 1f;
                Vector3 pos = (c.OriginNode == activeNode)
                    ? Vector3.Lerp(_marketPos, _gatePos, t)
                    : Vector3.Lerp(_gatePos, _marketPos, t);
                pos += new Vector3(0f, 0f, (shown - 0.5f) * 1.4f);

                EnsureCube(shown);
                GameObject cube = _cubes[shown];
                if (!cube.activeSelf) cube.SetActive(true);
                cube.transform.position = pos;
                Material gMat = (c.GoodId < _goodMats.Length && _goodMats[c.GoodId] != null) ? _goodMats[c.GoodId] : _sharedMat;
                if (_cubeRenderers[shown] != null && gMat != null && _cubeRenderers[shown].sharedMaterial != gMat)
                {
                    _cubeRenderers[shown].sharedMaterial = gMat;
                }
                shown++;
            }

            for (int i = shown; i < MaxVisibleCaravans; i++)
            {
                if (_cubes[i] != null && _cubes[i].activeSelf)
                {
                    _cubes[i].SetActive(false);
                }
            }
            _activeVisibleCount = shown;
        }

        private void EnsureCube(int idx)
        {
            if (_cubes[idx] != null) return;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "CaravanWagon_" + idx;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.localScale = new Vector3(2.0f, 0.9f, 1.2f);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && _sharedMat != null) r.sharedMaterial = _sharedMat;
            _cubeRenderers[idx] = r;
            _cubes[idx] = go;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < MaxVisibleCaravans; i++)
            {
                if (_cubes[i] != null) Destroy(_cubes[i]);
            }
            if (_borderGateArch != null) Destroy(_borderGateArch);
        }
    }
}
