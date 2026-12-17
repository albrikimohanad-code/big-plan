using System.Collections.Generic;
using UnityEngine;

namespace WorldFoundation
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(LineRenderer))]
    public sealed class FactionTerritoryAuthoring : MonoBehaviour
    {
        [Header("Faction Identity")]
        public string TerritoryName = "Territory Zone";
        public FactionKind IntendedFaction = FactionKind.Commune;
        public int FactionId; // Bound faction ID from Kernel

        [Header("Territory Node Identity & Sovereignty")]
        public int TerritoryId; // Bound Territory ID from Kernel (TerritoryNodeRecord.Id)
        public int ColorIndex;
        public SovereigntyKind Sovereignty = SovereigntyKind.Sovereign;
        public int ParentTerritoryId = -1;
        public int SuzerainFactionId = -1;
        public uint VisibilityMask = 0xFFFFFFFFu;
        public bool IsRevealed = true; // Set to false if Clandestine and observer lacks visibility
        public double TributeRate;

        [Header("Natural Ecosystem & Agricultural Identity")]
        public WaterBodyKind WaterKind = WaterBodyKind.None;
        public WaterPurity Purity = WaterPurity.FreshPotable;
        public FoodCommodityKind CropKind = FoodCommodityKind.None;
        public CropGrowthStage GrowthStage = CropGrowthStage.Fallow;

        // Distinct AAA Territory Palettes
        public static readonly Color OccupiedVassalFillColor = new Color(0.48f, 0.49f, 0.52f);
        public static readonly Color OccupiedVassalOutlineColor = new Color(0.90f, 0.22f, 0.20f);
        public static readonly Color ConfederatedFillColor = new Color(0.20f, 0.55f, 0.95f);
        public static readonly Color ConfederatedOutlineColor = new Color(0.35f, 0.75f, 1.0f);
        public static readonly Color ClandestineFillColor = new Color(0.68f, 0.22f, 0.90f);
        public static readonly Color ClandestineOutlineColor = new Color(0.85f, 0.40f, 1.0f);

        // Ecosystem & Agriculture AAA Palettes
        public static readonly Color FreshPondFillColor = new Color(0.18f, 0.65f, 0.92f, 0.55f);
        public static readonly Color FreshPondOutlineColor = new Color(0.40f, 0.85f, 1.0f, 0.90f);
        public static readonly Color MurkyPondFillColor = new Color(0.35f, 0.42f, 0.25f, 0.75f);
        public static readonly Color MurkyPondOutlineColor = new Color(0.65f, 0.55f, 0.20f, 0.90f);

        public static readonly Color CropFallowColor = new Color(0.45f, 0.32f, 0.20f, 0.45f);
        public static readonly Color CropSeedlingColor = new Color(0.40f, 0.60f, 0.25f, 0.50f);
        public static readonly Color CropVegetativeColor = new Color(0.20f, 0.75f, 0.30f, 0.60f);
        public static readonly Color CropGoldenRipeColor = new Color(0.95f, 0.80f, 0.15f, 0.75f);
        public static readonly Color CropWitheredColor = new Color(0.55f, 0.50f, 0.40f, 0.50f);

        [Header("Boundary Markers (Minimum 3 required)")]
        [Tooltip("Points defining the territory polygon. Move these in Hierarchy / Scene to reshape.")]
        public List<Transform> BoundaryMarkers = new List<Transform>();

        [Header("Internal Territory Focal Sites")]
        public Transform CouncilHall;
        public Transform FactionMarket;
        public Transform FactionWarehouse;

        [Header("Visual Settings")]
        public Color CustomColor = Color.clear;
        [Range(0.05f, 0.8f)] public float FillAlpha = 0.24f;
        [Range(0.2f, 1.0f)] public float OutlineAlpha = 0.88f;
        [Range(0.1f, 1.0f)] public float OutlineWidth = 0.32f;

        [Header("Runtime State")]
        public bool Visible = true;

        [System.NonSerialized] public MeshFilter FillFilter;
        [System.NonSerialized] public MeshRenderer FillRenderer;
        [System.NonSerialized] public LineRenderer OutlineRenderer;
        [System.NonSerialized] public Mesh FillMesh;
        [System.NonSerialized] public Material FillMaterial;
        [System.NonSerialized] public Material OutlineMaterial;

        readonly List<Vector3> cachedMarkerPositions = new List<Vector3>();
        readonly List<Vector3> linePoints = new List<Vector3>();
        readonly List<Vector2> poly2D = new List<Vector2>();
        readonly List<int> triIndices = new List<int>();

        public bool HasValidPolygon => BoundaryMarkers != null && GetActiveMarkerCount() >= 3;

        public int GetActiveMarkerCount()
        {
            if (BoundaryMarkers == null) return 0;
            int count = 0;
            for (int i = 0; i < BoundaryMarkers.Count; i++)
            {
                if (BoundaryMarkers[i] != null && BoundaryMarkers[i].gameObject.activeInHierarchy)
                    count++;
            }
            return count;
        }

        public static readonly List<FactionTerritoryAuthoring> ActiveTerritoryZones = new List<FactionTerritoryAuthoring>();

        void OnEnable()
        {
            if (!ActiveTerritoryZones.Contains(this))
                ActiveTerritoryZones.Add(this);
            EnsureComponents();
            SyncChildMarkers();
            RebuildGeometry(GetActiveColor(), Visible);
        }

        void OnDisable()
        {
            ActiveTerritoryZones.Remove(this);
        }

        void OnDestroy()
        {
            if (FillMesh != null) DestroyImmediate(FillMesh);
            if (FillMaterial != null) DestroyImmediate(FillMaterial);
            if (OutlineMaterial != null) DestroyImmediate(OutlineMaterial);
        }

        void Update()
        {
            if (MarkersChanged())
            {
                RebuildGeometry(GetActiveColor(), Visible);
            }
        }

        bool MarkersChanged()
        {
            int activeCount = GetActiveMarkerCount();
            if (activeCount != cachedMarkerPositions.Count) return true;

            int idx = 0;
            for (int i = 0; i < BoundaryMarkers.Count; i++)
            {
                var m = BoundaryMarkers[i];
                if (m == null || !m.gameObject.activeInHierarchy) continue;
                if ((m.position - cachedMarkerPositions[idx]).sqrMagnitude > 0.005f)
                    return true;
                idx++;
            }
            return false;
        }

        public void EnsureComponents()
        {
            if (FillFilter == null)
            {
                FillFilter = GetComponent<MeshFilter>();
                if (FillFilter == null) FillFilter = gameObject.AddComponent<MeshFilter>();
            }

            if (FillRenderer == null)
            {
                FillRenderer = GetComponent<MeshRenderer>();
                if (FillRenderer == null) FillRenderer = gameObject.AddComponent<MeshRenderer>();
            }
            if (FillRenderer != null)
            {
                FillRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                FillRenderer.receiveShadows = false;
            }

            if (OutlineRenderer == null)
            {
                OutlineRenderer = GetComponent<LineRenderer>();
                if (OutlineRenderer == null) OutlineRenderer = gameObject.AddComponent<LineRenderer>();
            }
            if (OutlineRenderer != null)
            {
                OutlineRenderer.useWorldSpace = true;
                OutlineRenderer.loop = true;
                OutlineRenderer.startWidth = OutlineWidth;
                OutlineRenderer.endWidth = OutlineWidth;
                OutlineRenderer.numCornerVertices = 4;
                OutlineRenderer.numCapVertices = 4;
                OutlineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                OutlineRenderer.receiveShadows = false;
            }

            if (FillMesh == null)
            {
                FillMesh = new Mesh { name = $"{name}_FillMesh" };
            }
            if (FillFilter != null)
            {
                FillFilter.sharedMesh = FillMesh;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("UI/Default");

            if (FillMaterial == null && shader != null)
            {
                FillMaterial = new Material(shader) { name = $"{name}_FillMat" };
                SetupTransparentMaterial(FillMaterial);
            }
            if (FillRenderer != null && FillMaterial != null)
            {
                FillRenderer.sharedMaterial = FillMaterial;
            }

            if (OutlineMaterial == null && shader != null)
            {
                OutlineMaterial = new Material(shader) { name = $"{name}_OutlineMat" };
                SetupTransparentMaterial(OutlineMaterial);
            }
            if (OutlineRenderer != null && OutlineMaterial != null)
            {
                OutlineRenderer.sharedMaterial = OutlineMaterial;
            }

            // Purge any legacy colliders or banners to prevent physics feedback loops
            var legacyCol = GetComponent<Collider>();
            if (legacyCol != null) DestroyImmediate(legacyCol);

            var existingBanner = transform.Find("OverheadBanner");
            if (existingBanner != null) DestroyImmediate(existingBanner.gameObject);
        }

        static void SetupTransparentMaterial(Material mat)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0); // Alpha
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0); // Two-sided
            mat.renderQueue = 3000;
        }

        public void SyncChildMarkers()
        {
            if (BoundaryMarkers == null) BoundaryMarkers = new List<Transform>();

            // If empty, look for child transforms
            if (BoundaryMarkers.Count == 0)
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    var child = transform.GetChild(i);
                    if (child.name.StartsWith("Marker"))
                    {
                        BoundaryMarkers.Add(child);
                    }
                }
            }

            // Clean null references
            BoundaryMarkers.RemoveAll(m => m == null);
        }

        public void CreateDefaultMarkers(Vector3 center, float radius = 15f, int count = 4)
        {
            SyncChildMarkers();
            if (BoundaryMarkers.Count >= 3) return;

            // Clear existing invalid child markers
            for (int i = BoundaryMarkers.Count - 1; i >= 0; i--)
            {
                if (BoundaryMarkers[i] != null) DestroyImmediate(BoundaryMarkers[i].gameObject);
            }
            BoundaryMarkers.Clear();

            count = Mathf.Max(3, count);
            float angleStep = (Mathf.PI * 2f) / count;

            for (int i = 0; i < count; i++)
            {
                float angle = i * angleStep;
                float x = center.x + Mathf.Cos(angle) * radius;
                float z = center.z + Mathf.Sin(angle) * radius;
                float y = GetTerrainHeight(x, z);

                var markerGo = new GameObject($"Marker_{i + 1}");
                markerGo.transform.SetParent(transform, true);
                markerGo.transform.position = new Vector3(x, y, z);
                BoundaryMarkers.Add(markerGo.transform);
            }

            RebuildGeometry(GetActiveColor(), Visible);
        }

        public void CreateBedMarkers(Vector3 center, float halfWidth = 0.5f, float halfLength = 1.0f)
        {
            SyncChildMarkers();
            for (int i = BoundaryMarkers.Count - 1; i >= 0; i--)
            {
                if (BoundaryMarkers[i] != null) DestroyImmediate(BoundaryMarkers[i].gameObject);
            }
            BoundaryMarkers.Clear();

            // 4 corners of the 1.0m x 2.0m bed rectangle on terrain
            float[] dx = { -halfWidth, halfWidth, halfWidth, -halfWidth };
            float[] dz = { -halfLength, -halfLength, halfLength, halfLength };

            for (int i = 0; i < 4; i++)
            {
                float x = center.x + dx[i];
                float z = center.z + dz[i];
                float y = GetTerrainHeight(x, z);

                var markerGo = new GameObject($"Marker_{i + 1}");
                markerGo.transform.SetParent(transform, true);
                markerGo.transform.position = new Vector3(x, y, z);
                BoundaryMarkers.Add(markerGo.transform);
            }

            RebuildGeometry(GetActiveColor(), Visible);
        }

        public void CreatePondMarkers(Vector3 center, float radius, int sides = 8)
        {
            SyncChildMarkers();
            for (int i = BoundaryMarkers.Count - 1; i >= 0; i--)
            {
                if (BoundaryMarkers[i] != null) DestroyImmediate(BoundaryMarkers[i].gameObject);
            }
            BoundaryMarkers.Clear();

            sides = Mathf.Max(6, sides);
            float angleStep = (Mathf.PI * 2f) / sides;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * angleStep;
                float x = center.x + Mathf.Cos(angle) * radius;
                float z = center.z + Mathf.Sin(angle) * radius;
                float y = GetTerrainHeight(x, z) + 0.02f;

                var markerGo = new GameObject($"PondMarker_{i + 1}");
                markerGo.transform.SetParent(transform, true);
                markerGo.transform.position = new Vector3(x, y, z);
                BoundaryMarkers.Add(markerGo.transform);
            }

            RebuildGeometry(GetActiveColor(), Visible);
        }

        public void CreateCropPlotMarkers(Vector3 origin, float width, float length)
        {
            SyncChildMarkers();
            for (int i = BoundaryMarkers.Count - 1; i >= 0; i--)
            {
                if (BoundaryMarkers[i] != null) DestroyImmediate(BoundaryMarkers[i].gameObject);
            }
            BoundaryMarkers.Clear();

            float halfW = width * 0.5f;
            float halfL = length * 0.5f;
            float[] dx = { -halfW, halfW, halfW, -halfW };
            float[] dz = { -halfL, -halfL, halfL, halfL };

            for (int i = 0; i < 4; i++)
            {
                float x = origin.x + dx[i];
                float z = origin.z + dz[i];
                float y = GetTerrainHeight(x, z) + 0.03f;

                var markerGo = new GameObject($"CropMarker_{i + 1}");
                markerGo.transform.SetParent(transform, true);
                markerGo.transform.position = new Vector3(x, y, z);
                BoundaryMarkers.Add(markerGo.transform);
            }

            RebuildGeometry(GetActiveColor(), Visible);
        }

        public void EnsureInternalFocalStructures(Vector3 councilPos, Vector3 marketPos, Vector3 warehousePos, FactionKind kind)
        {
            if (CouncilHall == null)
            {
                var existing = transform.Find("CouncilHall");
                if (existing != null) CouncilHall = existing;
                else
                {
                    var go = new GameObject("CouncilHall");
                    go.transform.SetParent(transform, true);
                    CouncilHall = go.transform;
                }
            }
            councilPos.y = GetTerrainHeight(councilPos.x, councilPos.z) + 0.1f;
            CouncilHall.position = councilPos;

            if (FactionMarket == null)
            {
                var existing = transform.Find("FactionMarket");
                if (existing != null) FactionMarket = existing;
                else
                {
                    var go = new GameObject("FactionMarket");
                    go.transform.SetParent(transform, true);
                    FactionMarket = go.transform;
                }
            }
            marketPos.y = GetTerrainHeight(marketPos.x, marketPos.z) + 0.1f;
            FactionMarket.position = marketPos;

            if (FactionWarehouse == null)
            {
                var existing = transform.Find("FactionWarehouse");
                if (existing != null) FactionWarehouse = existing;
                else
                {
                    var go = new GameObject("FactionWarehouse");
                    go.transform.SetParent(transform, true);
                    FactionWarehouse = go.transform;
                }
            }
            warehousePos.y = GetTerrainHeight(warehousePos.x, warehousePos.z) + 0.1f;
            FactionWarehouse.position = warehousePos;
        }

        public void SetupEncompassingMarkers(Vector3 center, List<Vector3> internalPoints, float minRadius = 14f, int count = 6)
        {
            SyncChildMarkers();
            count = Mathf.Max(4, count);

            float[] sectorRadii = new float[count];
            for (int i = 0; i < count; i++) sectorRadii[i] = minRadius;

            float angleStep = (Mathf.PI * 2f) / count;
            if (internalPoints != null)
            {
                for (int p = 0; p < internalPoints.Count; p++)
                {
                    Vector3 pt = internalPoints[p];
                    float dx = pt.x - center.x;
                    float dz = pt.z - center.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz) + 4.5f;
                    float angle = Mathf.Atan2(dz, dx);
                    if (angle < 0) angle += Mathf.PI * 2f;

                    int sector = Mathf.FloorToInt(angle / angleStep) % count;
                    sectorRadii[sector] = Mathf.Max(sectorRadii[sector], dist);
                    int prev = (sector - 1 + count) % count;
                    int next = (sector + 1) % count;
                    sectorRadii[prev] = Mathf.Max(sectorRadii[prev], dist * 0.88f);
                    sectorRadii[next] = Mathf.Max(sectorRadii[next], dist * 0.88f);
                }
            }

            if (BoundaryMarkers.Count != count)
            {
                for (int i = BoundaryMarkers.Count - 1; i >= 0; i--)
                {
                    if (BoundaryMarkers[i] != null) DestroyImmediate(BoundaryMarkers[i].gameObject);
                }
                BoundaryMarkers.Clear();

                for (int i = 0; i < count; i++)
                {
                    float angle = i * angleStep;
                    float r = sectorRadii[i];
                    float x = center.x + Mathf.Cos(angle) * r;
                    float z = center.z + Mathf.Sin(angle) * r;
                    float y = GetTerrainHeight(x, z);

                    var markerGo = new GameObject($"Marker_{i + 1}");
                    markerGo.transform.SetParent(transform, true);
                    markerGo.transform.position = new Vector3(x, y, z);
                    BoundaryMarkers.Add(markerGo.transform);
                }
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    var m = BoundaryMarkers[i];
                    if (m == null) continue;
                    float angle = i * angleStep;
                    float r = sectorRadii[i];
                    float x = center.x + Mathf.Cos(angle) * r;
                    float z = center.z + Mathf.Sin(angle) * r;
                    float y = GetTerrainHeight(x, z);
                    m.position = new Vector3(x, y, z);
                }
            }

            RebuildGeometry(GetActiveColor(), Visible);
        }

        public void AddMarkerAt(Vector3 worldPos)
        {
            SyncChildMarkers();
            int nextIdx = BoundaryMarkers.Count + 1;
            var markerGo = new GameObject($"Marker_{nextIdx}");
            markerGo.transform.SetParent(transform, true);
            worldPos.y = GetTerrainHeight(worldPos.x, worldPos.z);
            markerGo.transform.position = worldPos;
            BoundaryMarkers.Add(markerGo.transform);
            RebuildGeometry(GetActiveColor(), Visible);
        }

        public void RemoveLastMarker()
        {
            SyncChildMarkers();
            if (BoundaryMarkers.Count <= 3) return; // Keep minimum 3
            int lastIdx = BoundaryMarkers.Count - 1;
            var last = BoundaryMarkers[lastIdx];
            BoundaryMarkers.RemoveAt(lastIdx);
            if (last != null) DestroyImmediate(last.gameObject);
            RebuildGeometry(GetActiveColor(), Visible);
        }

        public void SnapMarkersToGround()
        {
            if (BoundaryMarkers == null) return;
            foreach (var m in BoundaryMarkers)
            {
                if (m == null) continue;
                Vector3 p = m.position;
                p.y = GetTerrainHeight(p.x, p.z);
                m.position = p;
            }
            RebuildGeometry(GetActiveColor(), Visible);
        }

        public Color GetActiveColor()
        {
            if (WaterKind != WaterBodyKind.None)
            {
                return (Purity == WaterPurity.FreshPotable || Purity == WaterPurity.PurifiedBottled)
                    ? FreshPondFillColor : MurkyPondFillColor;
            }
            if (CropKind != FoodCommodityKind.None)
            {
                switch (GrowthStage)
                {
                    case CropGrowthStage.Fallow: return CropFallowColor;
                    case CropGrowthStage.Seedling: return CropSeedlingColor;
                    case CropGrowthStage.Vegetative: return CropVegetativeColor;
                    case CropGrowthStage.GoldenRipe: return CropGoldenRipeColor;
                    case CropGrowthStage.Withered: return CropWitheredColor;
                    default: return CropVegetativeColor;
                }
            }
            if (Sovereignty == SovereigntyKind.OccupiedVassal)
            {
                return OccupiedVassalFillColor;
            }
            if (Sovereignty == SovereigntyKind.Clandestine)
            {
                return ClandestineFillColor;
            }
            if (Sovereignty == SovereigntyKind.Confederated)
            {
                if (CustomColor.a > 0.05f) return CustomColor;
                return ConfederatedFillColor;
            }
            if (CustomColor.a > 0.05f) return CustomColor;
            if (IntendedFaction != FactionKind.None) return GetPaletteColor(IntendedFaction);
            return GetColorForIndex(ColorIndex);
        }

        public Color GetActiveOutlineColor(Color baseColor)
        {
            if (WaterKind != WaterBodyKind.None)
            {
                return (Purity == WaterPurity.FreshPotable || Purity == WaterPurity.PurifiedBottled)
                    ? FreshPondOutlineColor : MurkyPondOutlineColor;
            }
            if (CropKind != FoodCommodityKind.None)
            {
                return new Color(baseColor.r * 1.2f, baseColor.g * 1.2f, baseColor.b * 1.2f, 0.90f);
            }
            if (Sovereignty == SovereigntyKind.OccupiedVassal)
            {
                // Enclosing corrupt gang crimson border around the grey occupied territory!
                return OccupiedVassalOutlineColor;
            }
            if (Sovereignty == SovereigntyKind.Clandestine)
            {
                return ClandestineOutlineColor;
            }
            if (Sovereignty == SovereigntyKind.Confederated)
            {
                return ConfederatedOutlineColor;
            }
            return new Color(baseColor.r, baseColor.g, baseColor.b, OutlineAlpha);
        }

        public static Color GetPaletteColor(FactionKind kind)
        {
            switch (kind)
            {
                case FactionKind.SyndicateGang: return new Color(0.92f, 0.22f, 0.20f); // Crimson Red
                case FactionKind.Commune: return new Color(0.15f, 0.85f, 0.35f);       // Emerald Green
                case FactionKind.MerchantGuild: return new Color(0.95f, 0.78f, 0.12f); // Gold Amber
                case FactionKind.DefenseLeague: return new Color(0.20f, 0.58f, 0.98f); // Royal Blue
                case FactionKind.RebelParty: return new Color(0.68f, 0.26f, 0.90f);    // Purple Violet
                case FactionKind.OutcastClan: return new Color(0.12f, 0.85f, 0.85f);   // Turquoise Cyan
                case FactionKind.UnifierLeague: return new Color(0.20f, 0.58f, 0.98f); // Royal Unifier Blue
                default: return new Color(0.15f, 0.85f, 0.35f);
            }
        }

        public static Color GetColorForIndex(int colorIndex)
        {
            switch ((colorIndex % 12 + 12) % 12)
            {
                case 0: return new Color(0.20f, 0.70f, 0.95f); // Sky Blue
                case 1: return new Color(0.20f, 0.85f, 0.40f); // Emerald Green
                case 2: return new Color(0.95f, 0.75f, 0.15f); // Amber Gold
                case 3: return new Color(0.95f, 0.30f, 0.25f); // Crimson
                case 4: return new Color(0.70f, 0.35f, 0.90f); // Violet Purple
                case 5: return new Color(0.15f, 0.85f, 0.85f); // Turquoise
                case 6: return new Color(0.95f, 0.55f, 0.15f); // Orange Rust
                case 7: return new Color(0.85f, 0.25f, 0.65f); // Magenta Rose
                case 8: return new Color(0.55f, 0.80f, 0.20f); // Lime
                case 9: return new Color(0.40f, 0.50f, 0.95f); // Indigo
                case 10: return new Color(0.85f, 0.65f, 0.45f); // Sand Ochre
                case 11: return new Color(0.35f, 0.80f, 0.70f); // Seafoam
                default: return new Color(0.50f, 0.50f, 0.50f);
            }
        }

        public void SetVisibility(bool isVisible)
        {
            // Absolute cognitive & visual masking invariant: Clandestine cells must be completely disabled if not revealed!
            if (Sovereignty == SovereigntyKind.Clandestine && !IsRevealed)
            {
                Visible = false;
                if (FillRenderer != null) FillRenderer.enabled = false;
                if (OutlineRenderer != null) OutlineRenderer.enabled = false;
                return;
            }

            Visible = isVisible;
            if (FillRenderer != null) FillRenderer.enabled = isVisible && HasValidPolygon;
            if (OutlineRenderer != null) OutlineRenderer.enabled = isVisible && HasValidPolygon;
        }

        public void RebuildGeometry(Color baseColor, bool isVisible)
        {
            EnsureComponents();
            cachedMarkerPositions.Clear();

            if (BoundaryMarkers == null)
            {
                SetVisibility(false);
                return;
            }

            for (int i = 0; i < BoundaryMarkers.Count; i++)
            {
                var m = BoundaryMarkers[i];
                if (m != null && m.gameObject.activeInHierarchy)
                    cachedMarkerPositions.Add(m.position);
            }

            int count = cachedMarkerPositions.Count;
            if (count < 3)
            {
                SetVisibility(false);
                return;
            }

            SetVisibility(isVisible);

            // Compute Centroid & Bounds
            Vector3 sum = Vector3.zero;
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            poly2D.Clear();
            for (int i = 0; i < count; i++)
            {
                Vector3 p = cachedMarkerPositions[i];
                sum += p;
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
                poly2D.Add(new Vector2(p.x, p.z));
            }

            Vector3 centroid = sum / count;
            float centroidY = GetTerrainHeight(centroid.x, centroid.z);
            centroid.y = centroidY;

            // 1. Build Outline hugging the terrain
            BuildTerrainOutline(baseColor);

            // 2. Build Fill Mesh clinging flat to the ground (zero vertical walls)
            BuildTerrainFillMesh(centroid, baseColor);
        }

        void BuildTerrainOutline(Color baseColor)
        {
            if (OutlineRenderer == null) return;

            linePoints.Clear();
            int count = cachedMarkerPositions.Count;

            for (int i = 0; i < count; i++)
            {
                Vector3 p1 = cachedMarkerPositions[i];
                Vector3 p2 = cachedMarkerPositions[(i + 1) % count];

                float dist = Vector2.Distance(new Vector2(p1.x, p1.z), new Vector2(p2.x, p2.z));
                int subdivisions = Mathf.Max(1, Mathf.CeilToInt(dist / 1.2f));

                for (int s = 0; s < subdivisions; s++)
                {
                    float t = (float)s / subdivisions;
                    float x = Mathf.Lerp(p1.x, p2.x, t);
                    float z = Mathf.Lerp(p1.z, p2.z, t);
                    float y = GetTerrainHeight(x, z) + 0.045f; // Clinging flat to terrain
                    linePoints.Add(new Vector3(x, y, z));
                }
            }

            OutlineRenderer.positionCount = linePoints.Count;
            OutlineRenderer.SetPositions(linePoints.ToArray());
            OutlineRenderer.startWidth = OutlineWidth;
            OutlineRenderer.endWidth = OutlineWidth;

            Color outlineCol = GetActiveOutlineColor(baseColor);
            if (OutlineMaterial != null)
            {
                OutlineMaterial.color = outlineCol;
                if (OutlineMaterial.HasProperty("_BaseColor")) OutlineMaterial.SetColor("_BaseColor", outlineCol);
            }
        }

        void BuildTerrainFillMesh(Vector3 centroid, Color baseColor)
        {
            if (FillMesh == null) return;
            FillMesh.Clear();

            int count = cachedMarkerPositions.Count;
            triIndices.Clear();

            // Ear-clipping triangulation
            bool triangulated = EarClipping.Triangulate(poly2D, triIndices);
            if (!triangulated || triIndices.Count < 3)
            {
                // Fallback: Triangle fan from centroid
                int vertCount = 1 + count;
                var fanVerts = new Vector3[vertCount];
                var fanColors = new Color[vertCount];
                var fanUvs = new Vector2[vertCount];

                Color fillColor = new Color(baseColor.r, baseColor.g, baseColor.b, FillAlpha);

                // Vertex 0: Centroid
                fanVerts[0] = transform.InverseTransformPoint(centroid + Vector3.up * 0.035f);
                fanColors[0] = fillColor;
                fanUvs[0] = new Vector2(0.5f, 0.5f);

                for (int i = 0; i < count; i++)
                {
                    Vector3 worldPos = cachedMarkerPositions[i];
                    worldPos.y = GetTerrainHeight(worldPos.x, worldPos.z) + 0.035f;
                    fanVerts[i + 1] = transform.InverseTransformPoint(worldPos);
                    fanColors[i + 1] = fillColor;
                    fanUvs[i + 1] = new Vector2((worldPos.x - centroid.x) * 0.05f + 0.5f, (worldPos.z - centroid.z) * 0.05f + 0.5f);
                }

                var fanTris = new int[count * 3];
                int t = 0;
                for (int i = 0; i < count; i++)
                {
                    fanTris[t++] = 0;
                    fanTris[t++] = i + 1;
                    fanTris[t++] = ((i + 1) % count) + 1;
                }

                FillMesh.vertices = fanVerts;
                FillMesh.colors = fanColors;
                FillMesh.uv = fanUvs;
                FillMesh.triangles = fanTris;
            }
            else
            {
                // Full ear-clipped polygon mesh
                var verts = new Vector3[count];
                var colors = new Color[count];
                var uvs = new Vector2[count];

                Color fillColor = new Color(baseColor.r, baseColor.g, baseColor.b, FillAlpha);

                for (int i = 0; i < count; i++)
                {
                    Vector3 worldPos = cachedMarkerPositions[i];
                    worldPos.y = GetTerrainHeight(worldPos.x, worldPos.z) + 0.035f;
                    verts[i] = transform.InverseTransformPoint(worldPos);
                    colors[i] = fillColor;
                    uvs[i] = new Vector2((worldPos.x - centroid.x) * 0.05f + 0.5f, (worldPos.z - centroid.z) * 0.05f + 0.5f);
                }

                FillMesh.vertices = verts;
                FillMesh.colors = colors;
                FillMesh.uv = uvs;
                FillMesh.triangles = triIndices.ToArray();
            }

            FillMesh.RecalculateNormals();
            FillMesh.RecalculateBounds();

            Color fillMatColor = new Color(baseColor.r, baseColor.g, baseColor.b, FillAlpha);
            if (FillMaterial != null)
            {
                FillMaterial.color = fillMatColor;
                if (FillMaterial.HasProperty("_BaseColor")) FillMaterial.SetColor("_BaseColor", fillMatColor);
            }
        }

        public bool ContainsPoint(Vector3 worldPoint)
        {
            if (BoundaryMarkers == null || BoundaryMarkers.Count < 3) return false;
            float x = worldPoint.x;
            float z = worldPoint.z;
            bool inside = false;
            int j = BoundaryMarkers.Count - 1;
            for (int i = 0; i < BoundaryMarkers.Count; i++)
            {
                var mi = BoundaryMarkers[i];
                var mj = BoundaryMarkers[j];
                if (mi == null || mj == null || !mi.gameObject.activeInHierarchy || !mj.gameObject.activeInHierarchy)
                {
                    j = i;
                    continue;
                }
                Vector3 pi = mi.position;
                Vector3 pj = mj.position;
                if (((pi.z > z) != (pj.z > z)) &&
                    (x < (pj.x - pi.x) * (z - pi.z) / (pj.z - pi.z + 1e-9f) + pi.x))
                {
                    inside = !inside;
                }
                j = i;
            }
            return inside;
        }

        public bool NeedsRebuild(Color targetColor, bool isVisible)
        {
            bool effectiveVisible = isVisible;
            if (Sovereignty == SovereigntyKind.Clandestine && !IsRevealed) effectiveVisible = false;

            if (Visible != effectiveVisible) return true;
            if (MarkersChanged()) return true;
            if (FillMaterial == null || OutlineMaterial == null) return true;
            if (Mathf.Abs(FillMaterial.color.r - targetColor.r) > 0.01f ||
                Mathf.Abs(FillMaterial.color.g - targetColor.g) > 0.01f ||
                Mathf.Abs(FillMaterial.color.b - targetColor.b) > 0.01f) return true;
            return false;
        }

        public static float GetTerrainHeight(float worldX, float worldZ)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                return terrain.SampleHeight(new Vector3(worldX, 0, worldZ)) + terrain.transform.position.y;
            }

            var hits = Physics.RaycastAll(new Vector3(worldX, 300f, worldZ), Vector3.down, 500f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = 0f;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider != null && !h.collider.isTrigger &&
                    h.collider.GetComponentInParent<FactionTerritoryAuthoring>() == null &&
                    h.collider.GetComponentInParent<SurvivorView>() == null)
                {
                    if (!found || h.point.y > bestY)
                    {
                        bestY = h.point.y;
                        found = true;
                    }
                }
            }
            if (found) return bestY;

            return 0f;
        }
    }

    public static class EarClipping
    {
        public static bool Triangulate(List<Vector2> poly, List<int> outIndices)
        {
            outIndices.Clear();
            int n = poly.Count;
            if (n < 3) return false;

            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % n];
                area += (b.x - a.x) * (b.y + a.y);
            }

            int[] V = new int[n];
            if (area < 0f)
            {
                for (int i = 0; i < n; i++) V[i] = i;
            }
            else
            {
                for (int i = 0; i < n; i++) V[i] = (n - 1) - i;
            }

            int count = n;
            int guard = 3 * count;

            for (int v = count - 1; count > 2;)
            {
                if (guard-- <= 0)
                {
                    // Fallback to fan
                    for (int i = 1; i < count - 1; i++)
                    {
                        outIndices.Add(V[0]);
                        outIndices.Add(V[i]);
                        outIndices.Add(V[i + 1]);
                    }
                    return true;
                }

                int u = v; if (count <= u) u = 0;
                v = u + 1; if (count <= v) v = 0;
                int w = v + 1; if (count <= w) w = 0;

                if (IsEar(poly, u, v, w, count, V))
                {
                    outIndices.Add(V[u]);
                    outIndices.Add(V[v]);
                    outIndices.Add(V[w]);
                    for (int s = v, t = v + 1; t < count; s++, t++) V[s] = V[t];
                    count--;
                    guard = 3 * count;
                }
            }
            return true;
        }

        static bool IsEar(List<Vector2> poly, int u, int v, int w, int count, int[] V)
        {
            Vector2 A = poly[V[u]];
            Vector2 B = poly[V[v]];
            Vector2 C = poly[V[w]];

            if (Cross2D(B - A, C - B) <= 1e-6f) return false;

            for (int p = 0; p < count; p++)
            {
                if (p == u || p == v || p == w) continue;
                Vector2 P = poly[V[p]];
                if (PointInTriangle(P, A, B, C)) return false;
            }
            return true;
        }

        static float Cross2D(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float c1 = Cross2D(b - a, p - a);
            float c2 = Cross2D(c - b, p - b);
            float c3 = Cross2D(a - c, p - c);
            return (c1 >= -1e-5f && c2 >= -1e-5f && c3 >= -1e-5f) || (c1 <= 1e-5f && c2 <= 1e-5f && c3 <= 1e-5f);
        }
    }
}
