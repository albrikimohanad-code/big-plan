using System;
using UnityEngine;
using UnityEngine.UI;

namespace WorldFoundation
{
    public sealed class WorldTravelersHud : MonoBehaviour
    {
        public WorldFoundationRunner Runner;

        [Header("UI References")]
        public GameObject TopBarPill;
        public Text PillText;
        public GameObject DrawerPanel;
        public Text HeaderTitle;
        public Text SummaryStats;
        public RectTransform CardContainer;

        private float nextUpdate;
        private int lastActiveCount = -1;

        private readonly TravelerCardView[] pooledCards = new TravelerCardView[WorldTransitState.MaxConcurrentTravelers];
        private int pooledCardCount = 0;

        private sealed class TravelerCardView
        {
            public GameObject Root;
            public Text NameText;
            public Text BadgeText;
            public Image BadgeBg;
            public Text RouteText;
            public Image ProgressFill;
            public Text ProgressText;
            public Text VitalsText;
            public Text CargoText;
            public Button ViewDestButton;
            public int DestinationVillageIndex = -1;
        }

        public static Canvas EnsureCanvas()
        {
            return VillageEnvironment.EnsureCanvasAndEventSystem();
        }

        public void EnsureTravelersUI()
        {
            if (DrawerPanel != null && TopBarPill != null) return;

            var canvas = EnsureCanvas();
            if (canvas == null) return;

            if (Runner == null) Runner = FindAnyObjectByType<WorldFoundationRunner>();

            Font defaultFont = CharacterSelectionModal.GetDefaultFont();

            // 1. Top Bar Pill
            if (TopBarPill == null)
            {
                var pillGo = new GameObject("TravelersTopPill", typeof(RectTransform), typeof(Image), typeof(Button));
                pillGo.transform.SetParent(canvas.transform, false);
                var rt = pillGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(160f, -8f);
                rt.sizeDelta = new Vector2(250f, 32f);

                var img = pillGo.GetComponent<Image>();
                img.color = new Color(0.1f, 0.12f, 0.16f, 0.92f);

                var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
                textGo.transform.SetParent(pillGo.transform, false);
                var textRt = textGo.GetComponent<RectTransform>();
                textRt.anchorMin = Vector2.zero;
                textRt.anchorMax = Vector2.one;
                textRt.sizeDelta = Vector2.zero;

                PillText = textGo.GetComponent<Text>();
                PillText.font = defaultFont;
                PillText.fontSize = 12;
                PillText.fontStyle = FontStyle.Bold;
                PillText.alignment = TextAnchor.MiddleCenter;
                PillText.color = new Color(0.9f, 0.85f, 0.6f);
                PillText.text = "🐪 Caravans / القوافل (0)";

                var btn = pillGo.GetComponent<Button>();
                btn.onClick.AddListener(ToggleDrawer);

                TopBarPill = pillGo;
            }

            // 2. Drawer Modal Panel
            if (DrawerPanel == null)
            {
                var drawerGo = new GameObject("TravelersDrawerPanel", typeof(RectTransform), typeof(Image));
                drawerGo.transform.SetParent(canvas.transform, false);
                var dRt = drawerGo.GetComponent<RectTransform>();
                dRt.anchorMin = new Vector2(1f, 1f);
                dRt.anchorMax = new Vector2(1f, 1f);
                dRt.pivot = new Vector2(1f, 1f);
                dRt.anchoredPosition = new Vector2(-15f, -50f);
                dRt.sizeDelta = new Vector2(440f, 580f);

                var dImg = drawerGo.GetComponent<Image>();
                dImg.color = new Color(0.06f, 0.08f, 0.12f, 0.96f);

                // Header
                var headerGo = new GameObject("Header", typeof(RectTransform), typeof(Text));
                headerGo.transform.SetParent(drawerGo.transform, false);
                var hRt = headerGo.GetComponent<RectTransform>();
                hRt.anchorMin = new Vector2(0f, 1f);
                hRt.anchorMax = new Vector2(1f, 1f);
                hRt.pivot = new Vector2(0.5f, 1f);
                hRt.anchoredPosition = new Vector2(0f, -8f);
                hRt.sizeDelta = new Vector2(-20f, 42f);

                HeaderTitle = headerGo.GetComponent<Text>();
                HeaderTitle.font = defaultFont;
                HeaderTitle.fontSize = 13;
                HeaderTitle.fontStyle = FontStyle.Bold;
                HeaderTitle.alignment = TextAnchor.MiddleCenter;
                HeaderTitle.color = new Color(0.95f, 0.85f, 0.5f);
                HeaderTitle.text = "WORLD TRANSIT: INTER-VILLAGE CARAVANS & MIGRATION\nحركة القوافل والهجرة بين الواحات";

                // Close Button
                var closeGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                closeGo.transform.SetParent(drawerGo.transform, false);
                var cRt = closeGo.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(1f, 1f);
                cRt.anchorMax = new Vector2(1f, 1f);
                cRt.pivot = new Vector2(1f, 1f);
                cRt.anchoredPosition = new Vector2(-8f, -8f);
                cRt.sizeDelta = new Vector2(28f, 28f);
                closeGo.GetComponent<Image>().color = new Color(0.6f, 0.2f, 0.2f, 0.85f);

                var closeTextGo = new GameObject("X", typeof(RectTransform), typeof(Text));
                closeTextGo.transform.SetParent(closeGo.transform, false);
                var ct = closeTextGo.GetComponent<Text>();
                ct.font = defaultFont;
                ct.fontSize = 14;
                ct.fontStyle = FontStyle.Bold;
                ct.alignment = TextAnchor.MiddleCenter;
                ct.color = Color.white;
                ct.text = "✕";
                closeGo.GetComponent<Button>().onClick.AddListener(ToggleDrawer);

                // Summary Stats
                var sumGo = new GameObject("SummaryStats", typeof(RectTransform), typeof(Text));
                sumGo.transform.SetParent(drawerGo.transform, false);
                var sRt = sumGo.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 1f);
                sRt.anchorMax = new Vector2(1f, 1f);
                sRt.pivot = new Vector2(0.5f, 1f);
                sRt.anchoredPosition = new Vector2(0f, -54f);
                sRt.sizeDelta = new Vector2(-24f, 22f);

                SummaryStats = sumGo.GetComponent<Text>();
                SummaryStats.font = defaultFont;
                SummaryStats.fontSize = 11;
                SummaryStats.alignment = TextAnchor.MiddleLeft;
                SummaryStats.color = new Color(0.8f, 0.85f, 0.9f);
                SummaryStats.text = "Active Travelers: 0 | Highway Speed: 3.42 km/h (57 m/min)";

                // Scroll View with RectMask2D (Zero stencil culling)
                var scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
                scrollGo.transform.SetParent(drawerGo.transform, false);
                var scrollRt = scrollGo.GetComponent<RectTransform>();
                scrollRt.anchorMin = Vector2.zero;
                scrollRt.anchorMax = Vector2.one;
                scrollRt.anchoredPosition = new Vector2(0f, -40f);
                scrollRt.sizeDelta = new Vector2(-16f, -90f);

                var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
                contentGo.transform.SetParent(scrollGo.transform, false);
                CardContainer = contentGo.GetComponent<RectTransform>();
                CardContainer.anchorMin = new Vector2(0f, 1f);
                CardContainer.anchorMax = new Vector2(1f, 1f);
                CardContainer.pivot = new Vector2(0.5f, 1f);
                CardContainer.anchoredPosition = Vector2.zero;
                CardContainer.sizeDelta = new Vector2(0f, 100f);

                var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
                vlg.childControlHeight = false;
                vlg.childControlWidth = true;
                vlg.childForceExpandHeight = false;
                vlg.childForceExpandWidth = true;
                vlg.spacing = 8f;
                vlg.padding = new RectOffset(4, 4, 4, 4);

                var csf = contentGo.GetComponent<ContentSizeFitter>();
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                var sr = scrollGo.GetComponent<ScrollRect>();
                sr.content = CardContainer;
                sr.horizontal = false;
                sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.scrollSensitivity = 25f;

                DrawerPanel = drawerGo;
                DrawerPanel.SetActive(false);
            }
        }

        public void ToggleDrawer()
        {
            if (DrawerPanel == null) EnsureTravelersUI();
            if (DrawerPanel != null)
            {
                DrawerPanel.SetActive(!DrawerPanel.activeSelf);
                if (DrawerPanel.activeSelf)
                {
                    nextUpdate = 0f;
                    lastActiveCount = -1;
                }
            }
        }

        void Start()
        {
            EnsureTravelersUI();
        }

        void Update()
        {
            if (Runner == null) Runner = FindAnyObjectByType<WorldFoundationRunner>();
            if (Runner == null || Runner.Survival == null) return;

            var transit = Runner.Survival.WorldTransit;
            int activeCount = transit != null ? transit.ActiveCount : 0;
            double currentMin = Runner.World != null ? Runner.World.Minutes : 0;

            if (PillText != null && activeCount != lastActiveCount)
            {
                lastActiveCount = activeCount;
                PillText.text = activeCount > 0
                    ? $"🐪 Travelers / المسافرون ({activeCount})"
                    : "🐪 Travelers / المسافرون (0)";
                PillText.color = activeCount > 0
                    ? new Color(0.95f, 0.85f, 0.4f)
                    : new Color(0.7f, 0.75f, 0.8f);
            }

            if (DrawerPanel == null || !DrawerPanel.activeSelf) return;

            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + 0.25f; // 4 Hz refresh

            RenderDrawerRoster(transit, currentMin);
        }

        private void RenderDrawerRoster(WorldTransitState transit, double currentMin)
        {
            int cardIdx = 0;
            int activeCaravans = 0;
            int activeMigrants = 0;

            if (transit != null && CardContainer != null)
            {
                for (int i = 0; i < WorldTransitState.MaxConcurrentTravelers; i++)
                {
                    if (!transit.Travelers[i].Active) continue;
                    ref var t = ref transit.Travelers[i];

                    if (t.Kind == TravelerKind.Trader) activeCaravans++;
                    else activeMigrants++;

                    var card = GetOrCreateCard(cardIdx++);
                    card.Root.SetActive(true);

                    // Identity
                    var prof = Runner.Survival.FindProfile(t.ProfileId);
                    string dispName = prof != null ? prof.DisplayName : t.ProfileId;
                    card.NameText.text = $"{dispName} ({t.ProfileId})";

                    // Role Badge
                    if (t.Kind == TravelerKind.Trader)
                    {
                        card.BadgeText.text = "🐪 TRADER / قافلة تجارية";
                        card.BadgeText.color = new Color(0.95f, 0.85f, 0.3f);
                        card.BadgeBg.color = new Color(0.35f, 0.25f, 0.05f, 0.9f);
                    }
                    else
                    {
                        card.BadgeText.text = "⛺ MIGRANT / هجرة واستيطان";
                        card.BadgeText.color = new Color(0.4f, 0.85f, 1f);
                        card.BadgeBg.color = new Color(0.05f, 0.22f, 0.35f, 0.9f);
                    }

                    // Route
                    string origLabel = GetVillageLabel(t.OriginVillage);
                    string destLabel = GetVillageLabel(t.DestinationVillage);
                    card.RouteText.text = $"{origLabel} ➔ {destLabel}  ({t.RoadDistanceKm:0.1} km)";

                    // Progress & ETA
                    float progress = Mathf.Clamp01((float)t.CurrentProgress);
                    card.ProgressFill.fillAmount = progress;
                    double remaining = Math.Max(0, t.ArrivalMinute - currentMin);
                    card.ProgressText.text = $"{progress * 100f:0}%  [ETA: {remaining:0}m]";

                    // Vitals & Cargo
                    if (t.StateSnapshot != null)
                    {
                        card.VitalsText.text = $"HP {t.StateSnapshot.Health:0} | Food {t.StateSnapshot.Food:0.1} | Water {t.StateSnapshot.Water:0.1} | Coins {t.StateSnapshot.Coins:0.0}";
                    }
                    else
                    {
                        card.VitalsText.text = "Vitals: Stable in transit";
                    }

                    double cargoUnits = t.Cargo.FoodUnits + t.Cargo.WaterUnits + t.Cargo.HerbUnits;
                    if (cargoUnits > 0 || t.Cargo.CoinValue > 0)
                    {
                        card.CargoText.text = $"CARGO: {t.Cargo.FoodUnits:0}F, {t.Cargo.WaterUnits:0}W, {t.Cargo.HerbUnits:0}H | Vault: {t.Cargo.CoinValue:0} Coins";
                        card.CargoText.gameObject.SetActive(true);
                    }
                    else
                    {
                        card.CargoText.gameObject.SetActive(false);
                    }

                    // View Destination Button Hook
                    card.DestinationVillageIndex = t.DestinationVillage;
                }
            }

            // Deactivate remaining unused cards
            for (int k = cardIdx; k < pooledCardCount; k++)
            {
                if (pooledCards[k] != null && pooledCards[k].Root != null)
                    pooledCards[k].Root.SetActive(false);
            }

            if (SummaryStats != null)
            {
                SummaryStats.text = $"Active: {activeCaravans} Caravans, {activeMigrants} Migrants | World Minute: {currentMin:0.0}";
            }
        }

        private string GetVillageLabel(int villageIndex)
        {
            if (Runner?.World?.Villages != null && villageIndex >= 0 && villageIndex < Runner.World.Villages.Count)
            {
                var v = Runner.World.Villages[villageIndex];
                if (v?.Definition != null) return v.Definition.MapLabel;
            }
            return $"Village #{villageIndex + 1}";
        }

        private TravelerCardView GetOrCreateCard(int index)
        {
            if (index < pooledCardCount && pooledCards[index] != null)
            {
                return pooledCards[index];
            }

            Font defaultFont = CharacterSelectionModal.GetDefaultFont();

            var cardGo = new GameObject($"TravelerCard_{index}", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(CardContainer, false);
            var crt = cardGo.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(0f, 108f);

            var cImg = cardGo.GetComponent<Image>();
            cImg.color = new Color(0.12f, 0.14f, 0.19f, 0.92f);

            // 1. Identity Name
            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(Text));
            nameGo.transform.SetParent(cardGo.transform, false);
            var nRt = nameGo.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0f, 1f);
            nRt.anchorMax = new Vector2(0.65f, 1f);
            nRt.pivot = new Vector2(0f, 1f);
            nRt.anchoredPosition = new Vector2(8f, -6f);
            nRt.sizeDelta = new Vector2(0f, 20f);

            var nameTxt = nameGo.GetComponent<Text>();
            nameTxt.font = defaultFont;
            nameTxt.fontSize = 12;
            nameTxt.fontStyle = FontStyle.Bold;
            nameTxt.color = Color.white;

            // 2. Role Badge
            var badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(cardGo.transform, false);
            var bRt = badgeGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 1f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(1f, 1f);
            bRt.anchoredPosition = new Vector2(-8f, -6f);
            bRt.sizeDelta = new Vector2(130f, 18f);

            var badgeImg = badgeGo.GetComponent<Image>();

            var badgeTextGo = new GameObject("BadgeText", typeof(RectTransform), typeof(Text));
            badgeTextGo.transform.SetParent(badgeGo.transform, false);
            var btRt = badgeTextGo.GetComponent<RectTransform>();
            btRt.anchorMin = Vector2.zero;
            btRt.anchorMax = Vector2.one;
            btRt.sizeDelta = Vector2.zero;

            var badgeTxt = badgeTextGo.GetComponent<Text>();
            badgeTxt.font = defaultFont;
            badgeTxt.fontSize = 10;
            badgeTxt.fontStyle = FontStyle.Bold;
            badgeTxt.alignment = TextAnchor.MiddleCenter;

            // 3. Route Text
            var routeGo = new GameObject("Route", typeof(RectTransform), typeof(Text));
            routeGo.transform.SetParent(cardGo.transform, false);
            var rRt = routeGo.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0f, 1f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(0f, 1f);
            rRt.anchoredPosition = new Vector2(8f, -28f);
            rRt.sizeDelta = new Vector2(-16f, 16f);

            var routeTxt = routeGo.GetComponent<Text>();
            routeTxt.font = defaultFont;
            routeTxt.fontSize = 11;
            routeTxt.color = new Color(0.75f, 0.8f, 0.9f);

            // 4. Progress Bar
            var barBgGo = new GameObject("ProgressBarBg", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(cardGo.transform, false);
            var pbgRt = barBgGo.GetComponent<RectTransform>();
            pbgRt.anchorMin = new Vector2(0f, 1f);
            pbgRt.anchorMax = new Vector2(1f, 1f);
            pbgRt.pivot = new Vector2(0f, 1f);
            pbgRt.anchoredPosition = new Vector2(8f, -48f);
            pbgRt.sizeDelta = new Vector2(-120f, 12f);
            barBgGo.GetComponent<Image>().color = new Color(0.2f, 0.22f, 0.28f);

            var barFillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
            barFillGo.transform.SetParent(barBgGo.transform, false);
            var pfRt = barFillGo.GetComponent<RectTransform>();
            pfRt.anchorMin = Vector2.zero;
            pfRt.anchorMax = Vector2.one;
            pfRt.sizeDelta = Vector2.zero;

            var fillImg = barFillGo.GetComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;
            fillImg.color = new Color(0.3f, 0.8f, 0.45f);

            var progTxtGo = new GameObject("ProgressText", typeof(RectTransform), typeof(Text));
            progTxtGo.transform.SetParent(cardGo.transform, false);
            var ptRt = progTxtGo.GetComponent<RectTransform>();
            ptRt.anchorMin = new Vector2(1f, 1f);
            ptRt.anchorMax = new Vector2(1f, 1f);
            ptRt.pivot = new Vector2(1f, 1f);
            ptRt.anchoredPosition = new Vector2(-8f, -46f);
            ptRt.sizeDelta = new Vector2(105f, 16f);

            var progTxt = progTxtGo.GetComponent<Text>();
            progTxt.font = defaultFont;
            progTxt.fontSize = 10;
            progTxt.fontStyle = FontStyle.Bold;
            progTxt.alignment = TextAnchor.MiddleRight;
            progTxt.color = new Color(0.9f, 0.95f, 1f);

            // 5. Vitals & Cargo
            var vitalsGo = new GameObject("Vitals", typeof(RectTransform), typeof(Text));
            vitalsGo.transform.SetParent(cardGo.transform, false);
            var vRt = vitalsGo.GetComponent<RectTransform>();
            vRt.anchorMin = new Vector2(0f, 1f);
            vRt.anchorMax = new Vector2(0.7f, 1f);
            vRt.pivot = new Vector2(0f, 1f);
            vRt.anchoredPosition = new Vector2(8f, -66f);
            vRt.sizeDelta = new Vector2(0f, 16f);

            var vitalsTxt = vitalsGo.GetComponent<Text>();
            vitalsTxt.font = defaultFont;
            vitalsTxt.fontSize = 10;
            vitalsTxt.color = new Color(0.8f, 0.85f, 0.7f);

            var cargoGo = new GameObject("Cargo", typeof(RectTransform), typeof(Text));
            cargoGo.transform.SetParent(cardGo.transform, false);
            var cgRt = cargoGo.GetComponent<RectTransform>();
            cgRt.anchorMin = new Vector2(0f, 1f);
            cgRt.anchorMax = new Vector2(0.7f, 1f);
            cgRt.pivot = new Vector2(0f, 1f);
            cgRt.anchoredPosition = new Vector2(8f, -84f);
            cgRt.sizeDelta = new Vector2(0f, 16f);

            var cargoTxt = cargoGo.GetComponent<Text>();
            cargoTxt.font = defaultFont;
            cargoTxt.fontSize = 10;
            cargoTxt.color = new Color(0.95f, 0.8f, 0.4f);

            // 6. View Destination Button
            var viewBtnGo = new GameObject("ViewDestBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            viewBtnGo.transform.SetParent(cardGo.transform, false);
            var vbRt = viewBtnGo.GetComponent<RectTransform>();
            vbRt.anchorMin = new Vector2(1f, 0f);
            vbRt.anchorMax = new Vector2(1f, 0f);
            vbRt.pivot = new Vector2(1f, 0f);
            vbRt.anchoredPosition = new Vector2(-8f, 8f);
            vbRt.sizeDelta = new Vector2(110f, 26f);

            var vbImg = viewBtnGo.GetComponent<Image>();
            vbImg.color = new Color(0.18f, 0.35f, 0.5f, 0.95f);

            var vbTextGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            vbTextGo.transform.SetParent(viewBtnGo.transform, false);
            var vbtRt = vbTextGo.GetComponent<RectTransform>();
            vbtRt.anchorMin = Vector2.zero;
            vbtRt.anchorMax = Vector2.one;
            vbtRt.sizeDelta = Vector2.zero;

            var vbTxt = vbTextGo.GetComponent<Text>();
            vbTxt.font = defaultFont;
            vbTxt.fontSize = 10;
            vbTxt.fontStyle = FontStyle.Bold;
            vbTxt.alignment = TextAnchor.MiddleCenter;
            vbTxt.color = Color.white;
            vbTxt.text = "👁 Focus Dest";

            var viewBtn = viewBtnGo.GetComponent<Button>();

            var cardView = new TravelerCardView
            {
                Root = cardGo,
                NameText = nameTxt,
                BadgeText = badgeTxt,
                BadgeBg = badgeImg,
                RouteText = routeTxt,
                ProgressFill = fillImg,
                ProgressText = progTxt,
                VitalsText = vitalsTxt,
                CargoText = cargoTxt,
                ViewDestButton = viewBtn
            };

            viewBtn.onClick.AddListener(() =>
            {
                if (Runner?.World?.Villages != null && cardView.DestinationVillageIndex >= 0 && cardView.DestinationVillageIndex < Runner.World.Villages.Count)
                {
                    Runner.World.SelectVillage(cardView.DestinationVillageIndex);
                }
            });

            pooledCards[index] = cardView;
            if (index >= pooledCardCount) pooledCardCount = index + 1;
            return cardView;
        }
    }
}
