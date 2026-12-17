using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldFoundation
{
    public sealed class FactionTerritoryView : MonoBehaviour
    {
        public WorldFoundationRunner Runner;
        public VillageSceneRouter Router;
        public SocialJournalHud Hud;

        [Header("Global Territory Visibility")]
        public bool TerritoriesVisible = true;

        Button toggleButton;
        Text toggleButtonText;
        Image toggleButtonImage;

        readonly List<FactionTerritoryAuthoring> activeZones = new List<FactionTerritoryAuthoring>();
        readonly List<Vector3> pointBuffer = new List<Vector3>();

        readonly GameObject[] faunaVisualPool = new GameObject[32];
        Transform faunaPoolRoot;
        MaterialPropertyBlock faunaPropertyBlock;
        static Material sharedFaunaMaterial;

        static readonly Color FaunaRabbitColor = new Color(0.52f, 0.90f, 0.33f, 1.0f); // #85E655
        static readonly Color FaunaDeerColor = new Color(0.90f, 0.79f, 0.22f, 1.0f);   // #E6CA38
        static readonly Color FaunaBoarColor = new Color(0.90f, 0.23f, 0.18f, 1.0f);   // #E63B2E
        static readonly Color FaunaDeadColor = new Color(0.16f, 0.16f, 0.16f, 1.0f);   // #282828

        void Awake()
        {
            if (Runner == null)
            {
                Runner = GetComponent<WorldFoundationRunner>();
                if (Runner == null) Runner = Object.FindAnyObjectByType<WorldFoundationRunner>();
            }
            if (Router == null)
            {
                Router = GetComponent<VillageSceneRouter>();
                if (Router == null) Router = Object.FindAnyObjectByType<VillageSceneRouter>();
            }
            if (Hud == null)
            {
                Hud = GetComponent<SocialJournalHud>();
                if (Hud == null) Hud = Object.FindAnyObjectByType<SocialJournalHud>();
            }
        }

        void Start()
        {
            EnsureToggleButton();
            PurgeStaleDynamicZones();
            EnsureFaunaVisualPool();
        }

        void OnDestroy()
        {
            PurgeAllDynamicZones();
        }

        public void PurgeAllDynamicZones()
        {
            for (int i = 0; i < faunaVisualPool.Length; i++)
            {
                if (faunaVisualPool[i] != null)
                {
                    DestroyImmediate(faunaVisualPool[i]);
                    faunaVisualPool[i] = null;
                }
            }
            if (faunaPoolRoot != null)
            {
                DestroyImmediate(faunaPoolRoot.gameObject);
                faunaPoolRoot = null;
            }
            var existingZones = FactionTerritoryAuthoring.ActiveTerritoryZones.ToArray();
            foreach (var z in existingZones)
            {
                if (z != null && (z.name.StartsWith("WaterSourceZone_") || z.name.StartsWith("AgriPlotZone_") || z.name.StartsWith("Territory_") || z.name.StartsWith("DynamicZone_")))
                {
                    DestroyImmediate(z.gameObject);
                }
            }
            activeZones.Clear();
        }

        void PurgeStaleDynamicZones()
        {
            var existingZones = FactionTerritoryAuthoring.ActiveTerritoryZones.ToArray();
            foreach (var z in existingZones)
            {
                if (z != null && (z.name.StartsWith("TerritoryZone_") || z.name.StartsWith("TerritoryNode_") || z.name.StartsWith("WaterSourceZone_") || z.name.StartsWith("AgriPlotZone_")))
                {
                    Destroy(z.gameObject);
                }
            }
        }

        public void ToggleTerritoriesVisibility()
        {
            TerritoriesVisible = !TerritoriesVisible;
            ApplyVisibilityToAll();
            UpdateToggleButtonVisuals();
        }

        void ApplyVisibilityToAll()
        {
            for (int i = 0; i < activeZones.Count; i++)
            {
                if (activeZones[i] != null)
                {
                    activeZones[i].SetVisibility(TerritoriesVisible);
                }
            }
        }

        void EnsureToggleButton()
        {
            if (toggleButton != null) return;

            // Search for existing button in the scene
            var existing = GameObject.Find("ToggleTerritoryZonesButton");
            if (existing != null)
            {
                toggleButton = existing.GetComponent<Button>();
                toggleButtonText = existing.GetComponentInChildren<Text>();
                toggleButtonImage = existing.GetComponent<Image>();
            }
            else
            {
                // Find main canvas
                var canvas = Object.FindAnyObjectByType<Canvas>();
                if (canvas == null) return;

                var btnGo = new GameObject("ToggleTerritoryZonesButton", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(canvas.transform, false);

                var rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-20f, -20f);
                rt.sizeDelta = new Vector2(175f, 36f);

                toggleButtonImage = btnGo.GetComponent<Image>();
                toggleButtonImage.color = new Color(0.10f, 0.15f, 0.22f, 0.94f);

                toggleButton = btnGo.GetComponent<Button>();

                var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
                textGo.transform.SetParent(btnGo.transform, false);

                var textRt = textGo.GetComponent<RectTransform>();
                textRt.anchorMin = Vector2.zero;
                textRt.anchorMax = Vector2.one;
                textRt.offsetMin = Vector2.zero;
                textRt.offsetMax = Vector2.zero;

                toggleButtonText = textGo.GetComponent<Text>();
                toggleButtonText.font = CharacterSelectionModal.GetDefaultFont();
                toggleButtonText.fontSize = 13;
                toggleButtonText.fontStyle = FontStyle.Bold;
                toggleButtonText.alignment = TextAnchor.MiddleCenter;
            }

            if (toggleButton != null)
            {
                toggleButton.onClick.RemoveListener(ToggleTerritoriesVisibility);
                toggleButton.onClick.AddListener(ToggleTerritoriesVisibility);
                UpdateToggleButtonVisuals();
            }
        }

        void UpdateToggleButtonVisuals()
        {
            if (toggleButtonText != null)
            {
                if (TerritoriesVisible)
                {
                    toggleButtonText.text = "TERRITORIES: ON [T]";
                    toggleButtonText.color = new Color(0.35f, 0.95f, 0.55f);
                }
                else
                {
                    toggleButtonText.text = "TERRITORIES: OFF [T]";
                    toggleButtonText.color = new Color(0.65f, 0.65f, 0.70f);
                }
            }

            if (toggleButtonImage != null)
            {
                toggleButtonImage.color = TerritoriesVisible ? new Color(0.12f, 0.20f, 0.28f, 0.95f) : new Color(0.18f, 0.12f, 0.12f, 0.90f);
            }
        }

        void Update()
        {
            EnsureToggleButton();

            // Keyboard shortcut [T] to toggle zones
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.tKey.wasPressedThisFrame)
            {
                ToggleTerritoriesVisibility();
            }

            if (Runner?.Survival == null || Router == null || Router.CurrentVillage < 0)
            {
                return;
            }

            string villageId = Runner.World.Villages[Router.CurrentVillage].Definition.Id;
            var social = Runner.Survival.SocialState(villageId);
            if (social == null || social.Factions == null) return;

            // Collect authored territory zones in the current village via static registry (Zero-allocation / no FindObjects)
            activeZones.Clear();
            activeZones.AddRange(FactionTerritoryAuthoring.ActiveTerritoryZones);

            var hab = Runner.Survival.FindHabitat(villageId);
            var placements = Runner.Survival.VillagePlacements(villageId);

            // Match active factions to zones
            for (int fi = 0; fi < social.Factions.Length; fi++)
            {
                var f = social.Factions[fi];
                if (f.Id <= 0 || f.MemberCount < 1) continue;

                var zone = FindZoneForFaction(f);
                if (zone == null)
                {
                    // Create authored territory zone in the Hierarchy
                    zone = CreateAuthoredZoneInHierarchy(f);
                    activeZones.Add(zone);
                }

                zone.FactionId = f.Id;
                zone.IntendedFaction = f.Kind;
                zone.TerritoryName = SurvivalSimulation.FactionDisplayName(f.Kind, f.Id, f.Leader >= 0 ? Runner.Survival.Profiles[f.Leader].DisplayName : "");

                // Ensure internal focal structures (Council Hall, Private Market, Guarded Warehouse)
                Vector3 councilPos = new Vector3((float)f.CouncilX, 0f, (float)f.CouncilZ);
                Vector3 marketPos = new Vector3((float)f.MarketX, 0f, (float)f.MarketZ);
                Vector3 warehousePos = new Vector3((float)f.WarehouseX, 0f, (float)f.WarehouseZ);
                zone.EnsureInternalFocalStructures(councilPos, marketPos, warehousePos, f.Kind);

                // Collect points that must be encompassed: member homes, current positions, council, market, warehouse
                pointBuffer.Clear();
                pointBuffer.Add(councilPos);
                pointBuffer.Add(marketPos);
                pointBuffer.Add(warehousePos);

                if (hab != null)
                {
                    for (int p = 0; p < hab.Residents.Length; p++)
                    {
                        if (p < social.Agents.Length && social.Agents[p].FactionId == f.Id)
                        {
                            var res = hab.Residents[p];
                            if (res.Alive && !res.Departed)
                            {
                                pointBuffer.Add(new Vector3((float)res.X, (float)res.Y, (float)res.Z));
                                if (placements != null && p < placements.Length)
                                {
                                    var plc = placements[p];
                                    float hx = (float)(plc.ShelterX != 0 ? plc.ShelterX : plc.HomeX);
                                    float hz = (float)(plc.ShelterZ != 0 ? plc.ShelterZ : plc.HomeZ);
                                    pointBuffer.Add(new Vector3(hx, 0f, hz));
                                }
                            }
                        }
                    }
                }

                // If zone boundary markers need default radial placement around members
                if (zone.BoundaryMarkers == null || zone.BoundaryMarkers.Count < 3)
                {
                    zone.SetupEncompassingMarkers(new Vector3((float)f.CenterX, 0f, (float)f.CenterZ), pointBuffer, (float)f.Radius, 6);
                }

                // Non-overlapping visual boundary enforcement against higher-influence factions
                for (int ofi = 0; ofi < social.Factions.Length; ofi++)
                {
                    if (ofi == fi) continue;
                    var of = social.Factions[ofi];
                    if (of.Id <= 0 || of.MemberCount < 1) continue;

                    // If this faction has lower influence than 'of', this faction yields
                    if (f.Influence < of.Influence && zone.BoundaryMarkers != null)
                    {
                        Vector2 domCenter = new Vector2((float)of.CenterX, (float)of.CenterZ);
                        float minSep = (float)of.Radius + 2.5f;
                        for (int mIdx = 0; mIdx < zone.BoundaryMarkers.Count; mIdx++)
                        {
                            var m = zone.BoundaryMarkers[mIdx];
                            if (m == null) continue;
                            Vector2 m2D = new Vector2(m.position.x, m.position.z);
                            float dist = Vector2.Distance(m2D, domCenter);
                            if (dist < minSep)
                            {
                                Vector2 pushDir = (m2D - domCenter).normalized;
                                if (pushDir == Vector2.zero) pushDir = (m2D - new Vector2((float)f.CenterX, (float)f.CenterZ)).normalized;
                                Vector2 clamped = domCenter + pushDir * minSep;
                                float elev = FactionTerritoryAuthoring.GetTerrainHeight(clamped.x, clamped.y);
                                m.position = new Vector3(clamped.x, elev, clamped.y);
                            }
                        }
                    }
                }

                Color color = FactionTerritoryAuthoring.GetPaletteColor(f.Kind);
                zone.CustomColor = color;
                if (zone.NeedsRebuild(color, TerritoriesVisible))
                {
                    zone.RebuildGeometry(color, TerritoriesVisible);
                }
            }

            // Synchronize micro, nested, vassal, and clandestine territory nodes
            SynchronizeTerritoryNodes(social, villageId);

            var grid = Runner.Survival.GetNavigationGrid(Router.CurrentVillage);
            SynchronizeWaterSources(hab, social);
            SynchronizeAgriculturalPlots(hab, social, grid);
            SynchronizeFaunaVisuals(hab);

            // Clean up any stale zones whose faction dissolved or has 0 members, or whose territory node is inactive
            for (int i = activeZones.Count - 1; i >= 0; i--)
            {
                var z = activeZones[i];
                if (z == null) continue;
                if (z.FactionId > 0 && z.TerritoryId <= 0)
                {
                    bool stillActive = false;
                    for (int fi = 0; fi < social.Factions.Length; fi++)
                    {
                        if (social.Factions[fi].Id == z.FactionId && social.Factions[fi].MemberCount >= 1)
                        {
                            stillActive = true;
                            break;
                        }
                    }
                    if (!stillActive)
                    {
                        activeZones.RemoveAt(i);
                        Destroy(z.gameObject);
                    }
                }
                else if (z.TerritoryId > 0 && z.WaterKind == WaterBodyKind.None && z.CropKind == FoodCommodityKind.None)
                {
                    bool stillActive = false;
                    if (social.Territories != null)
                    {
                        for (int ti = 0; ti < social.TerritoryCount; ti++)
                        {
                            if (social.Territories[ti].Id == z.TerritoryId && social.Territories[ti].Active)
                            {
                                stillActive = true;
                                break;
                            }
                        }
                    }
                    if (!stillActive)
                    {
                        activeZones.RemoveAt(i);
                        Destroy(z.gameObject);
                    }
                }
                else if (z.WaterKind != WaterBodyKind.None)
                {
                    bool stillActive = false;
                    if (hab != null && hab.WaterSources != null)
                    {
                        for (int wi = 0; wi < hab.WaterSourceCount; wi++)
                        {
                            if (hab.WaterSources[wi].Active && hab.WaterSources[wi].SiteId == z.TerritoryId)
                            {
                                stillActive = true;
                                break;
                            }
                        }
                    }
                    if (!stillActive)
                    {
                        activeZones.RemoveAt(i);
                        Destroy(z.gameObject);
                    }
                }
                else if (z.CropKind != FoodCommodityKind.None)
                {
                    bool stillActive = false;
                    if (hab != null && hab.AgriculturalPlots != null)
                    {
                        for (int pi = 0; pi < hab.AgriculturalPlotCount; pi++)
                        {
                            if (hab.AgriculturalPlots[pi].Active && hab.AgriculturalPlots[pi].PlotId == (ushort)z.TerritoryId)
                            {
                                stillActive = true;
                                break;
                            }
                        }
                    }
                    if (!stillActive)
                    {
                        activeZones.RemoveAt(i);
                        Destroy(z.gameObject);
                    }
                }
            }
        }

        uint GetCurrentObserverMask(SocialHabitatState social)
        {
            if (Hud != null && Hud.SelectedProfile >= 0 && Hud.SelectedProfile < social.Agents.Length)
            {
                int p = Hud.SelectedProfile;
                int factionId = social.Agents[p].FactionId;
                if (factionId > 0 && factionId < 32)
                {
                    return 1u << factionId;
                }
            }
            return 1u | (1u << 4) | (1u << 5);
        }

        Color GetFactionOrAllianceColor(SocialHabitatState social, int factionId)
        {
            if (social.Factions != null)
            {
                for (int fi = 0; fi < social.Factions.Length; fi++)
                {
                    if (social.Factions[fi].Id == factionId)
                    {
                        return FactionTerritoryAuthoring.GetPaletteColor(social.Factions[fi].Kind);
                    }
                }
            }
            return FactionTerritoryAuthoring.ConfederatedFillColor;
        }

        FactionTerritoryAuthoring FindZoneForTerritory(int territoryId)
        {
            for (int i = 0; i < activeZones.Count; i++)
            {
                var z = activeZones[i];
                if (z != null && z.TerritoryId == territoryId) return z;
            }
            return null;
        }

        FactionTerritoryAuthoring CreateTerritoryZoneInHierarchy(TerritoryNodeRecord t)
        {
            string sovName = t.Sovereignty.ToString();
            var go = new GameObject($"TerritoryNode_{sovName}_{t.Id}");

            if (go.GetComponent<MeshFilter>() == null) go.AddComponent<MeshFilter>();
            if (go.GetComponent<MeshRenderer>() == null) go.AddComponent<MeshRenderer>();
            if (go.GetComponent<LineRenderer>() == null) go.AddComponent<LineRenderer>();

            var authoring = go.AddComponent<FactionTerritoryAuthoring>();
            authoring.TerritoryId = t.Id;
            authoring.Sovereignty = t.Sovereignty;
            authoring.ParentTerritoryId = t.ParentTerritoryId;
            authoring.SuzerainFactionId = t.SuzerainFactionId;
            authoring.VisibilityMask = t.VisibilityMask;
            authoring.ColorIndex = t.ColorIndex;
            authoring.TributeRate = t.TributeRate;

            float cx = (float)t.CenterX;
            float cz = (float)t.CenterZ;
            float cy = FactionTerritoryAuthoring.GetTerrainHeight(cx, cz);
            go.transform.position = new Vector3(cx, cy, cz);

            float r = (float)t.Radius;
            if (r <= 1.2f)
            {
                authoring.CreateBedMarkers(new Vector3(cx, cy, cz), 0.5f, 1.0f);
            }
            else
            {
                authoring.CreateDefaultMarkers(new Vector3(cx, cy, cz), r, 6);
            }

            return authoring;
        }

        void SynchronizeTerritoryNodes(SocialHabitatState social, string villageId)
        {
            if (social.Territories == null || social.TerritoryCount <= 0) return;

            uint observerMask = GetCurrentObserverMask(social);

            for (int ti = 0; ti < social.TerritoryCount; ti++)
            {
                var t = social.Territories[ti];
                if (!t.Active || t.Id <= 0) continue;

                bool isRevealed = (t.Sovereignty != SovereigntyKind.Clandestine) || ((t.VisibilityMask & observerMask) != 0);

                var zone = FindZoneForTerritory(t.Id);
                if (zone == null)
                {
                    zone = CreateTerritoryZoneInHierarchy(t);
                    activeZones.Add(zone);
                }

                zone.TerritoryId = t.Id;
                zone.Sovereignty = t.Sovereignty;
                zone.ParentTerritoryId = t.ParentTerritoryId;
                zone.SuzerainFactionId = t.SuzerainFactionId;
                zone.VisibilityMask = t.VisibilityMask;
                zone.IsRevealed = isRevealed;
                zone.TributeRate = t.TributeRate;
                zone.ColorIndex = t.ColorIndex;

                Color color;
                if (t.Sovereignty == SovereigntyKind.OccupiedVassal)
                {
                    color = FactionTerritoryAuthoring.OccupiedVassalFillColor;
                    zone.TerritoryName = $"Occupied Vassal #{t.Id} ({t.OriginOwnerProfile ?? "Resident"})";
                }
                else if (t.Sovereignty == SovereigntyKind.Confederated)
                {
                    color = GetFactionOrAllianceColor(social, t.SuzerainFactionId);
                    zone.TerritoryName = $"Confederated #{t.Id} ({t.OriginOwnerProfile ?? "Resident"})";
                }
                else if (t.Sovereignty == SovereigntyKind.Clandestine)
                {
                    color = FactionTerritoryAuthoring.ClandestineFillColor;
                    zone.TerritoryName = $"Clandestine Cell #{t.Id} ({t.OriginOwnerProfile ?? "Rebel"})";
                }
                else
                {
                    color = FactionTerritoryAuthoring.GetColorForIndex(t.ColorIndex);
                    zone.TerritoryName = $"Territory #{t.Id} ({t.OriginOwnerProfile ?? "Resident"})";
                }

                zone.CustomColor = color;

                Vector3 center = new Vector3((float)t.CenterX, 0f, (float)t.CenterZ);
                if (zone.BoundaryMarkers == null || zone.BoundaryMarkers.Count < 3)
                {
                    float r = (float)t.Radius;
                    if (r <= 1.2f)
                    {
                        zone.CreateBedMarkers(center, 0.5f, 1.0f);
                    }
                    else
                    {
                        zone.CreateDefaultMarkers(center, r, 6);
                    }
                }

                bool effectiveVisible = TerritoriesVisible && isRevealed;
                zone.SetVisibility(effectiveVisible);

                if (zone.NeedsRebuild(color, effectiveVisible))
                {
                    zone.RebuildGeometry(color, effectiveVisible);
                }
            }
        }

        FactionTerritoryAuthoring FindZoneForFaction(FactionState f)
        {
            for (int i = 0; i < activeZones.Count; i++)
            {
                var z = activeZones[i];
                if (z != null && z.FactionId == f.Id) return z;
            }

            for (int i = 0; i < activeZones.Count; i++)
            {
                var z = activeZones[i];
                if (z != null && z.FactionId <= 0 && z.IntendedFaction == f.Kind) return z;
            }

            return null;
        }

        FactionTerritoryAuthoring CreateAuthoredZoneInHierarchy(FactionState f)
        {
            string kindName = f.Kind.ToString();
            var go = new GameObject($"TerritoryZone_{kindName}_{f.Id}");

            if (go.GetComponent<MeshFilter>() == null) go.AddComponent<MeshFilter>();
            if (go.GetComponent<MeshRenderer>() == null) go.AddComponent<MeshRenderer>();
            if (go.GetComponent<LineRenderer>() == null) go.AddComponent<LineRenderer>();

            var authoring = go.AddComponent<FactionTerritoryAuthoring>();
            authoring.FactionId = f.Id;
            authoring.IntendedFaction = f.Kind;
            authoring.TerritoryName = SurvivalSimulation.FactionDisplayName(f.Kind, f.Id, f.Leader >= 0 ? Runner.Survival.Profiles[f.Leader].DisplayName : "");

            float cx = (float)f.CenterX;
            float cz = (float)f.CenterZ;
            float cy = FactionTerritoryAuthoring.GetTerrainHeight(cx, cz);
            go.transform.position = new Vector3(cx, cy, cz);

            float r = Mathf.Max(12f, (float)f.Radius);
            authoring.CreateDefaultMarkers(new Vector3(cx, cy, cz), r, 4);

            return authoring;
        }

        void EnsureFaunaVisualPool()
        {
            if (faunaPropertyBlock == null)
            {
                faunaPropertyBlock = new MaterialPropertyBlock();
            }

            if (sharedFaunaMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") 
                          ?? Shader.Find("Sprites/Default") 
                          ?? Shader.Find("Standard");
                sharedFaunaMaterial = new Material(shader);
                sharedFaunaMaterial.name = "SharedFaunaMaterial";
            }

            if (faunaPoolRoot == null)
            {
                var existing = GameObject.Find("FaunaVisualPoolRoot");
                if (existing != null)
                {
                    faunaPoolRoot = existing.transform;
                }
                else
                {
                    var rootGo = new GameObject("FaunaVisualPoolRoot");
                    faunaPoolRoot = rootGo.transform;
                }
            }

            for (int i = 0; i < faunaVisualPool.Length; i++)
            {
                if (faunaVisualPool[i] == null)
                {
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.name = $"FaunaCube_{i}";
                    cube.transform.SetParent(faunaPoolRoot, false);

                    var col = cube.GetComponent<Collider>();
                    if (col != null)
                    {
                        col.enabled = false;
                        if (Application.isPlaying) Destroy(col);
                        else DestroyImmediate(col);
                    }

                    var rend = cube.GetComponent<Renderer>();
                    if (rend != null)
                    {
                        rend.sharedMaterial = sharedFaunaMaterial;
                    }

                    cube.SetActive(false);
                    faunaVisualPool[i] = cube;
                }
            }
        }

        void SynchronizeFaunaVisuals(HabitatState hab)
        {
            EnsureFaunaVisualPool();

            if (hab == null || hab.Fauna == null || hab.FaunaCount <= 0)
            {
                for (int i = 0; i < faunaVisualPool.Length; i++)
                {
                    if (faunaVisualPool[i] != null && faunaVisualPool[i].activeSelf)
                    {
                        faunaVisualPool[i].SetActive(false);
                    }
                }
                return;
            }

            float timeSec = Application.isPlaying ? Time.time : 0f;

            for (int i = 0; i < faunaVisualPool.Length; i++)
            {
                var cube = faunaVisualPool[i];
                if (cube == null) continue;

                if (i >= hab.FaunaCount || !hab.Fauna[i].Active)
                {
                    if (cube.activeSelf) cube.SetActive(false);
                    continue;
                }

                var f = hab.Fauna[i];
                if (!cube.activeSelf) cube.SetActive(true);

                Vector3 scale;
                Color baseColor;
                float yOffset;

                switch (f.Kind)
                {
                    case FaunaKind.RabbitSmall:
                        scale = new Vector3(0.4f, 0.4f, 0.4f);
                        baseColor = FaunaRabbitColor;
                        yOffset = 0.2f;
                        break;
                    case FaunaKind.DeerMedium:
                        scale = new Vector3(0.8f, 1.2f, 0.9f);
                        baseColor = FaunaDeerColor;
                        yOffset = 0.6f;
                        break;
                    case FaunaKind.BoarLarge:
                        scale = new Vector3(1.6f, 1.8f, 1.5f);
                        baseColor = FaunaBoarColor;
                        yOffset = 0.9f;
                        break;
                    default:
                        scale = new Vector3(0.6f, 0.6f, 0.6f);
                        baseColor = FaunaRabbitColor;
                        yOffset = 0.3f;
                        break;
                }

                cube.transform.localScale = scale;

                float x = (float)f.X;
                float z = (float)f.Z;
                float y = (float)f.Y;
                if (y <= 0.05f)
                {
                    y = FactionTerritoryAuthoring.GetTerrainHeight(x, z) + yOffset;
                }

                cube.transform.position = new Vector3(x, y, z);

                if (f.IsDead)
                {
                    cube.transform.rotation = Quaternion.Euler(0f, f.Heading, 90f);
                    baseColor = FaunaDeadColor;
                }
                else
                {
                    cube.transform.rotation = Quaternion.Euler(0f, f.Heading, 0f);
                    float pulse = 1.0f + 0.22f * Mathf.Sin(timeSec * 3.5f + i);
                    baseColor = new Color(
                        Mathf.Clamp01(baseColor.r * pulse),
                        Mathf.Clamp01(baseColor.g * pulse),
                        Mathf.Clamp01(baseColor.b * pulse),
                        1.0f
                    );
                }

                var rend = cube.GetComponent<Renderer>();
                if (rend != null)
                {
                    faunaPropertyBlock.SetColor("_Color", baseColor);
                    faunaPropertyBlock.SetColor("_BaseColor", baseColor);
                    rend.SetPropertyBlock(faunaPropertyBlock);
                }
            }
        }

        FactionTerritoryAuthoring FindZoneForWaterSource(int siteId)
        {
            for (int i = 0; i < activeZones.Count; i++)
            {
                var z = activeZones[i];
                if (z != null && z.WaterKind != WaterBodyKind.None && z.TerritoryId == siteId) return z;
            }
            return null;
        }

        FactionTerritoryAuthoring CreateWaterSourceZoneInHierarchy(WaterSourceSiteRecord w)
        {
            string bodyName = w.BodyKind.ToString();
            var go = new GameObject($"WaterSourceZone_{bodyName}_{w.SiteId}");

            if (go.GetComponent<MeshFilter>() == null) go.AddComponent<MeshFilter>();
            if (go.GetComponent<MeshRenderer>() == null) go.AddComponent<MeshRenderer>();
            if (go.GetComponent<LineRenderer>() == null) go.AddComponent<LineRenderer>();

            var authoring = go.AddComponent<FactionTerritoryAuthoring>();
            authoring.TerritoryId = w.SiteId;
            authoring.WaterKind = w.BodyKind;
            authoring.Purity = w.NaturalPurity;
            authoring.FillAlpha = 0.55f;
            authoring.OutlineAlpha = 0.90f;

            float cx = (float)w.CenterX;
            float cz = (float)w.CenterZ;
            float cy = FactionTerritoryAuthoring.GetTerrainHeight(cx, cz);
            go.transform.position = new Vector3(cx, cy, cz);

            authoring.CreatePondMarkers(new Vector3(cx, cy, cz), Mathf.Max(2f, (float)w.Radius), 8);
            return authoring;
        }

        void SynchronizeWaterSources(HabitatState hab, SocialHabitatState social)
        {
            if (hab == null || hab.WaterSources == null || hab.WaterSourceCount <= 0) return;

            for (int wi = 0; wi < hab.WaterSourceCount; wi++)
            {
                var w = hab.WaterSources[wi];
                if (!w.Active || w.SiteId <= 0) continue;

                var zone = FindZoneForWaterSource(w.SiteId);
                if (zone == null)
                {
                    zone = CreateWaterSourceZoneInHierarchy(w);
                    activeZones.Add(zone);
                }

                zone.TerritoryId = w.SiteId;
                zone.WaterKind = w.BodyKind;
                zone.Purity = w.NaturalPurity;

                string ownerName = "Public Commons";
                if (w.ControllingOwner >= 0 && Runner?.Survival?.Profiles != null && w.ControllingOwner < Runner.Survival.Profiles.Count)
                {
                    ownerName = Runner.Survival.Profiles[w.ControllingOwner].DisplayName;
                }
                else if (w.BodyKind == WaterBodyKind.River)
                {
                    ownerName = "Protected River Commons";
                }
                zone.TerritoryName = $"{w.BodyKind} #{w.SiteId} ({w.NaturalPurity}, {ownerName})";

                Color color = (w.NaturalPurity == WaterPurity.FreshPotable || w.NaturalPurity == WaterPurity.PurifiedBottled)
                    ? FactionTerritoryAuthoring.FreshPondFillColor
                    : FactionTerritoryAuthoring.MurkyPondFillColor;
                zone.CustomColor = color;

                Vector3 center = new Vector3((float)w.CenterX, 0f, (float)w.CenterZ);
                if (zone.BoundaryMarkers == null || zone.BoundaryMarkers.Count < 3)
                {
                    zone.CreatePondMarkers(center, Mathf.Max(2f, (float)w.Radius), 8);
                }

                bool effectiveVisible = TerritoriesVisible;
                zone.SetVisibility(effectiveVisible);

                if (zone.NeedsRebuild(color, effectiveVisible))
                {
                    zone.RebuildGeometry(color, effectiveVisible);
                }
            }
        }

        FactionTerritoryAuthoring FindZoneForAgriculturalPlot(ushort plotId)
        {
            for (int i = 0; i < activeZones.Count; i++)
            {
                var z = activeZones[i];
                if (z != null && z.CropKind != FoodCommodityKind.None && z.TerritoryId == plotId) return z;
            }
            return null;
        }

        FactionTerritoryAuthoring CreateAgriculturalPlotZoneInHierarchy(AgriculturalPlotRecord p)
        {
            string cropName = p.CropType.ToString();
            var go = new GameObject($"AgriPlotZone_{cropName}_{p.PlotId}");

            if (go.GetComponent<MeshFilter>() == null) go.AddComponent<MeshFilter>();
            if (go.GetComponent<MeshRenderer>() == null) go.AddComponent<MeshRenderer>();
            if (go.GetComponent<LineRenderer>() == null) go.AddComponent<LineRenderer>();

            var authoring = go.AddComponent<FactionTerritoryAuthoring>();
            authoring.TerritoryId = p.PlotId;
            authoring.CropKind = p.CropType;
            authoring.GrowthStage = p.Stage;
            authoring.FillAlpha = 0.50f;
            authoring.OutlineAlpha = 0.85f;

            return authoring;
        }

        void SynchronizeAgriculturalPlots(HabitatState hab, SocialHabitatState social, NavigationGrid grid)
        {
            if (hab == null || hab.AgriculturalPlots == null || hab.AgriculturalPlotCount <= 0) return;

            for (int pi = 0; pi < hab.AgriculturalPlotCount; pi++)
            {
                var p = hab.AgriculturalPlots[pi];
                if (!p.Active || p.PlotId == 0) continue;

                var zone = FindZoneForAgriculturalPlot(p.PlotId);
                if (zone == null)
                {
                    zone = CreateAgriculturalPlotZoneInHierarchy(p);
                    activeZones.Add(zone);
                }

                zone.TerritoryId = p.PlotId;
                zone.CropKind = p.CropType;
                zone.GrowthStage = p.Stage;

                string ownerName = "Unowned";
                if (p.OwnerResident >= 0 && Runner?.Survival?.Profiles != null && p.OwnerResident < Runner.Survival.Profiles.Count)
                {
                    ownerName = Runner.Survival.Profiles[p.OwnerResident].DisplayName;
                }
                zone.TerritoryName = $"{p.CropType} Plot #{p.PlotId} [{p.Stage}] (Owner: {ownerName})";

                Color color = zone.GetActiveColor();
                zone.CustomColor = color;

                if (zone.BoundaryMarkers == null || zone.BoundaryMarkers.Count < 3)
                {
                    Vector3 center;
                    float w = Mathf.Max(2f, (float)p.WidthCells);
                    float h = Mathf.Max(2f, (float)p.HeightCells);
                    if (grid != null && grid.ValidCell(p.OriginCell))
                    {
                        float ox = (float)grid.X(p.OriginCell);
                        float oz = (float)grid.Z(p.OriginCell);
                        w = p.WidthCells * (float)grid.CellSize;
                        h = p.HeightCells * (float)grid.CellSize;
                        center = new Vector3(ox + w * 0.5f, 0f, oz + h * 0.5f);
                    }
                    else
                    {
                        center = new Vector3(0f, 0f, 0f);
                    }
                    zone.CreateCropPlotMarkers(center, w, h);
                }

                bool effectiveVisible = TerritoriesVisible;
                zone.SetVisibility(effectiveVisible);

                if (zone.NeedsRebuild(color, effectiveVisible))
                {
                    zone.RebuildGeometry(color, effectiveVisible);
                }
            }
        }
    }
}
