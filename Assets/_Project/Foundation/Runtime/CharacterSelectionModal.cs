using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WorldFoundation
{
    /// <summary>
    /// Character Selection Screen and Protagonist Lock Modal (شاشة اختيار الشخصيات والبطل الأوحد).
    /// Displays inhabitants of the oasis, locking all characters except the designated protagonist
    /// Tariq Al-Nakhl (v01_p01). Pauses simulation time until the protagonist is selected.
    /// </summary>
    public sealed class CharacterSelectionModal : MonoBehaviour
    {
        public static CharacterSelectionModal Instance { get; private set; }
        public static bool IsAnyModalOpen => Instance != null && Instance.gameObject.activeInHierarchy && Instance.modalPanel != null && Instance.modalPanel.activeSelf;
        public const string ProtagonistProfileId = "v01_p01";

        public GameObject modalPanel;
        public RectTransform modalRt;
        public Text titleText;
        public Text subtitleText;
        public Text loreText;
        public Transform cardsContainer;
        public Button selectProtagonistBtn;
        public Text selectBtnText;
        public Text selectedHeroDetailsText;

        private static Font s_CachedFont;

        public static Font GetDefaultFont()
        {
            if (s_CachedFont != null) return s_CachedFont;
            try { s_CachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (s_CachedFont != null) return s_CachedFont;
            try { s_CachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
            if (s_CachedFont != null) return s_CachedFont;
            try
            {
                var all = Resources.FindObjectsOfTypeAll<Font>();
                if (all != null && all.Length > 0) { s_CachedFont = all[0]; return s_CachedFont; }
            }
            catch { }
            try { s_CachedFont = Font.CreateDynamicFontFromOSFont("Arial", 16); } catch { }
            return s_CachedFont;
        }

        WorldFoundationRunner runner;
        string currentlyViewedProfileId = ProtagonistProfileId;

        public static Canvas EnsureGlobalCanvas()
        {
            var canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                var canvasGo = new GameObject("[Global_UI_Canvas]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                Object.DontDestroyOnLoad(canvasGo);
            }

            if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var esGo = new GameObject("[Global_EventSystem]", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                Object.DontDestroyOnLoad(esGo);
            }

            return canvas;
        }

        void Awake()
        {
            Instance = this;
            runner = Object.FindAnyObjectByType<WorldFoundationRunner>();
        }

        void Start()
        {
            EnsureUIHierarchy();
            // Trap 1 Remediation: Pause simulation clock while on selection screen
            if (runner != null)
            {
                runner.Paused = true;
            }
            PopulateCharacterCards();
            SelectCard(ProtagonistProfileId);
        }

        void Update()
        {
            if (modalPanel != null && modalPanel.activeSelf)
            {
                if (runner != null && !runner.Paused)
                {
                    runner.Paused = true;
                }
                if (cardsContainer != null && cardsContainer.childCount <= 1 && runner?.Experiment?.Profiles != null && runner.Experiment.Profiles.Length > 1)
                {
                    PopulateCharacterCards();
                    SelectCard(ProtagonistProfileId);
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void OpenModal()
        {
            EnsureUIHierarchy();
            if (modalPanel != null) modalPanel.SetActive(true);
            if (runner != null) runner.Paused = true;
            PopulateCharacterCards();
            SelectCard(ProtagonistProfileId);
        }

        public void CloseModal()
        {
            if (modalPanel != null) modalPanel.SetActive(false);
        }

        public bool ContainsScreenPoint(Vector2 screenPoint)
        {
            if (modalRt == null || modalPanel == null || !modalPanel.activeInHierarchy) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(modalRt, screenPoint);
        }

        public void EnsureUIHierarchy()
        {
            if (modalPanel != null) return;

            var canvas = EnsureGlobalCanvas();

            modalPanel = new GameObject("CharacterSelectionModalPanel", typeof(RectTransform), typeof(Image));
            modalPanel.transform.SetParent(canvas.transform, false);
            modalPanel.transform.SetAsLastSibling();
            modalRt = modalPanel.GetComponent<RectTransform>();
            modalRt.anchorMin = Vector2.zero;
            modalRt.anchorMax = Vector2.one;
            modalRt.offsetMin = Vector2.zero;
            modalRt.offsetMax = Vector2.zero;

            var bg = modalPanel.GetComponent<Image>();
            bg.color = new Color(0.04f, 0.07f, 0.10f, 0.96f);

            var font = GetDefaultFont();

            // Header Banner
            var headerGo = new GameObject("HeaderBanner", typeof(RectTransform));
            headerGo.transform.SetParent(modalPanel.transform, false);
            var headerRt = headerGo.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0.05f, 0.88f);
            headerRt.anchorMax = new Vector2(0.95f, 0.98f);
            headerRt.offsetMin = Vector2.zero;
            headerRt.offsetMax = Vector2.zero;

            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(headerGo.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 0.45f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            titleText = titleGo.GetComponent<Text>();
            titleText.font = font;
            titleText.fontSize = 22;
            titleText.fontStyle = FontStyle.Bold;
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.color = new Color(1.0f, 0.84f, 0.25f);
            titleText.text = "WORLD FOUNDATION: INHABITANTS & HEROES / أبطال وسكان الواحة";

            var subtitleGo = new GameObject("Subtitle", typeof(RectTransform), typeof(Text));
            subtitleGo.transform.SetParent(headerGo.transform, false);
            var subRt = subtitleGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 0f);
            subRt.anchorMax = new Vector2(1f, 0.45f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;
            subtitleText = subtitleGo.GetComponent<Text>();
            subtitleText.font = font;
            subtitleText.fontSize = 14;
            subtitleText.alignment = TextAnchor.MiddleCenter;
            subtitleText.color = new Color(0.7f, 0.85f, 0.95f);
            subtitleText.text = "Select your protagonist to begin the story / اختر بطلك لتبدأ المغامرة";

            // Left Panel: Inhabitant Roster (Scrollable List)
            var rosterGo = new GameObject("RosterPanel", typeof(RectTransform), typeof(Image));
            rosterGo.transform.SetParent(modalPanel.transform, false);
            var rosterRt = rosterGo.GetComponent<RectTransform>();
            rosterRt.anchorMin = new Vector2(0.05f, 0.08f);
            rosterRt.anchorMax = new Vector2(0.42f, 0.86f);
            rosterRt.offsetMin = Vector2.zero;
            rosterRt.offsetMax = Vector2.zero;
            var rosterBg = rosterGo.GetComponent<Image>();
            rosterBg.color = new Color(0.06f, 0.10f, 0.15f, 0.92f);

            var scrollGo = new GameObject("RosterScrollView", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(rosterGo.transform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0.02f, 0.02f);
            scrollRt.anchorMax = new Vector2(0.98f, 0.98f);
            scrollRt.offsetMin = Vector2.zero;
            scrollRt.offsetMax = Vector2.zero;
            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = new Vector2(0, 1200);

            var layout = contentGo.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            layout.padding = new RectOffset(6, 6, 6, 6);

            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = contentRt;
            cardsContainer = contentGo.transform;

            // Right Panel: Hero Dossier & Prologue
            var detailsGo = new GameObject("DetailsPanel", typeof(RectTransform), typeof(Image));
            detailsGo.transform.SetParent(modalPanel.transform, false);
            var detailsRt = detailsGo.GetComponent<RectTransform>();
            detailsRt.anchorMin = new Vector2(0.44f, 0.08f);
            detailsRt.anchorMax = new Vector2(0.95f, 0.86f);
            detailsRt.offsetMin = Vector2.zero;
            detailsRt.offsetMax = Vector2.zero;
            var detailsBg = detailsGo.GetComponent<Image>();
            detailsBg.color = new Color(0.07f, 0.12f, 0.18f, 0.94f);

            var heroDetailsGo = new GameObject("HeroDetailsText", typeof(RectTransform), typeof(Text));
            heroDetailsGo.transform.SetParent(detailsGo.transform, false);
            var hdRt = heroDetailsGo.GetComponent<RectTransform>();
            hdRt.anchorMin = new Vector2(0.04f, 0.55f);
            hdRt.anchorMax = new Vector2(0.96f, 0.95f);
            hdRt.offsetMin = Vector2.zero;
            hdRt.offsetMax = Vector2.zero;
            selectedHeroDetailsText = heroDetailsGo.GetComponent<Text>();
            selectedHeroDetailsText.font = font;
            selectedHeroDetailsText.fontSize = 17;
            selectedHeroDetailsText.lineSpacing = 1.25f;
            selectedHeroDetailsText.alignment = TextAnchor.UpperLeft;
            selectedHeroDetailsText.color = Color.white;

            var loreGo = new GameObject("LoreText", typeof(RectTransform), typeof(Text));
            loreGo.transform.SetParent(detailsGo.transform, false);
            var loreRt = loreGo.GetComponent<RectTransform>();
            loreRt.anchorMin = new Vector2(0.04f, 0.20f);
            loreRt.anchorMax = new Vector2(0.96f, 0.52f);
            loreRt.offsetMin = Vector2.zero;
            loreRt.offsetMax = Vector2.zero;
            loreText = loreGo.GetComponent<Text>();
            loreText.font = font;
            loreText.fontSize = 15;
            loreText.lineSpacing = 1.3f;
            loreText.alignment = TextAnchor.UpperLeft;
            loreText.color = new Color(0.85f, 0.90f, 0.75f);

            // Select & Play Button
            var btnGo = new GameObject("SelectProtagonistButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(detailsGo.transform, false);
            var btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.15f, 0.04f);
            btnRt.anchorMax = new Vector2(0.85f, 0.15f);
            btnRt.offsetMin = Vector2.zero;
            btnRt.offsetMax = Vector2.zero;

            var btnBg = btnGo.GetComponent<Image>();
            btnBg.color = new Color(0.90f, 0.65f, 0.15f, 1.0f);
            selectProtagonistBtn = btnGo.GetComponent<Button>();

            var btnTextGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            btnTextGo.transform.SetParent(btnGo.transform, false);
            var bTextRt = btnTextGo.GetComponent<RectTransform>();
            bTextRt.anchorMin = Vector2.zero;
            bTextRt.anchorMax = Vector2.one;
            bTextRt.offsetMin = Vector2.zero;
            bTextRt.offsetMax = Vector2.zero;
            selectBtnText = btnTextGo.GetComponent<Text>();
            selectBtnText.font = font;
            selectBtnText.fontSize = 18;
            selectBtnText.fontStyle = FontStyle.Bold;
            selectBtnText.alignment = TextAnchor.MiddleCenter;
            selectBtnText.color = new Color(0.05f, 0.08f, 0.12f);
            selectBtnText.text = "SELECT & PLAY / اختر وابدأ الرحلة";

            selectProtagonistBtn.onClick.AddListener(() =>
            {
                if (currentlyViewedProfileId == ProtagonistProfileId)
                {
                    SelectProtagonistAndPlay(ProtagonistProfileId);
                }
            });
        }

        public void PopulateCharacterCards()
        {
            if (cardsContainer == null) return;

            // Clear existing children
            for (int i = cardsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(cardsContainer.GetChild(i).gameObject);
            }

            var font = GetDefaultFont();
            var profiles = runner?.Experiment?.Profiles;

            if (profiles == null || profiles.Length == 0)
            {
                // Fallback demo profile card if runner profiles not yet initialized
                CreateCard(ProtagonistProfileId, "Tariq Al-Nakhl / طارق النخل", true, font);
                return;
            }

            // Always put unlocked hero Tariq at the top
            for (int i = 0; i < profiles.Length; i++)
            {
                var p = profiles[i];
                if (p?.Traits == null) continue;
                if (p.Traits.Id == ProtagonistProfileId)
                {
                    CreateCard(p.Traits.Id, p.Traits.DisplayName, true, font);
                    break;
                }
            }

            // Populate remaining locked inhabitants (capped at 20 for responsive UI)
            int count = 0;
            for (int i = 0; i < profiles.Length && count < 20; i++)
            {
                var p = profiles[i];
                if (p?.Traits == null) continue;
                if (p.Traits.Id == ProtagonistProfileId) continue;

                CreateCard(p.Traits.Id, p.Traits.DisplayName, false, font);
                count++;
            }
        }

        void CreateCard(string profileId, string displayName, bool isUnlocked, Font font)
        {
            var cardGo = new GameObject($"Card_{profileId}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            cardGo.transform.SetParent(cardsContainer, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.sizeDelta = new Vector2(0, 52);

            var le = cardGo.GetComponent<LayoutElement>();
            le.minHeight = 52;
            le.preferredHeight = 52;
            le.flexibleHeight = 0;

            var img = cardGo.GetComponent<Image>();
            img.color = isUnlocked ? new Color(0.18f, 0.32f, 0.22f, 0.95f) : new Color(0.09f, 0.12f, 0.16f, 0.85f);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(cardGo.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(10, 0);
            trt.offsetMax = new Vector2(-10, 0);

            var txt = textGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 14;
            txt.fontStyle = isUnlocked ? FontStyle.Bold : FontStyle.Normal;
            txt.alignment = TextAnchor.MiddleLeft;

            string badge = isUnlocked ? "[🔓 UNLOCKED / متاح للعب]" : "[🔒 LOCKED / مقفول]";
            txt.color = isUnlocked ? new Color(1.0f, 0.88f, 0.35f) : new Color(0.65f, 0.70f, 0.75f);
            txt.text = $"{badge}  {displayName}";

            var btn = cardGo.GetComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                SelectCard(profileId);
            });
        }

        public void SelectCard(string profileId)
        {
            currentlyViewedProfileId = profileId;
            bool isProtagonist = profileId == ProtagonistProfileId;

            if (isProtagonist)
            {
                if (selectedHeroDetailsText != null)
                {
                    selectedHeroDetailsText.text =
                        "★ PROTAGONIST / البطل الأوحد: Tariq Al-Nakhl (طارق النخل)\n" +
                        "• Archetype: Devoted Son & Agile Scout (فتى الواحة الكادح)\n" +
                        "• Base Speed: 1.2 m/s | Endurance: 75 | Cooperation: 80\n" +
                        "• Status: Active, Healthy, Ready for Expedition\n" +
                        "• Family: Fatima Al-Nakhl (Sick Mother / الوالدة العليلة)";
                }

                if (loreText != null)
                {
                    loreText.text =
                        "PROLOGUE / مقدمة القصة:\n" +
                        "\"The eldest son of the Al-Nakhl family. When a sudden burning fever strikes his mother Fatima, " +
                        "he takes it upon himself to cross treacherous biomes in search of the rare mountain flower before the sands of time run out.\"\n\n" +
                        "(ابن عائلة النخل الأكبر. حين أصابت الحمى القاتلة والدته فاطمة، قطع عهداً على نفسه بقطع البراري الوعرة لجلب زهرة الجبل الشافية قبل أن تنفد الرمال في ساعة القدر.)";
                }

                if (selectProtagonistBtn != null)
                {
                    selectProtagonistBtn.interactable = true;
                    var img = selectProtagonistBtn.GetComponent<Image>();
                    if (img != null) img.color = new Color(0.95f, 0.75f, 0.15f, 1.0f);
                }

                if (selectBtnText != null)
                {
                    selectBtnText.text = "SELECT & PLAY / اختر وابدأ الرحلة";
                    selectBtnText.color = new Color(0.05f, 0.08f, 0.12f);
                }
            }
            else
            {
                var prof = runner?.Experiment?.Profiles != null ? System.Array.Find(runner.Experiment.Profiles, p => p?.Traits != null && p.Traits.Id == profileId) : null;
                string name = prof?.Traits?.DisplayName ?? profileId;

                if (selectedHeroDetailsText != null)
                {
                    selectedHeroDetailsText.text =
                        $"[🔒 LOCKED INHABITANT / ساكن مقفول]: {name}\n" +
                        "• Archetype: Autonomous Village Resident (ساكن حر بالواحة)\n" +
                        "• Control Status: LOCKED (غير متاح للتحكم المباشر)\n" +
                        "• Directive: The story revolves around the devoted son Tariq.";
                }

                if (loreText != null)
                {
                    loreText.text =
                        "INHABITANT NOTICE / تنبيه السكان:\n" +
                        "\"This hero is living autonomously in the world. Recruit them in-game through deeds and friendship.\"\n\n" +
                        "(هذه الشخصية تعيش حياتها اليومية في العالم بحرية. يمكنك كسب ثقتها ومرافقتها لاحقاً بالمهام والروابط الاجتماعية.)";
                }

                if (selectProtagonistBtn != null)
                {
                    selectProtagonistBtn.interactable = false;
                    var img = selectProtagonistBtn.GetComponent<Image>();
                    if (img != null) img.color = new Color(0.25f, 0.28f, 0.32f, 0.6f);
                }

                if (selectBtnText != null)
                {
                    selectBtnText.text = "[🔒 LOCKED / مقفول - اختر طارق]";
                    selectBtnText.color = new Color(0.6f, 0.65f, 0.70f);
                }
            }
        }

        public void SelectProtagonistAndPlay(string profileId = ProtagonistProfileId)
        {
            CloseModal();

            // Unpause simulation
            if (runner != null)
            {
                runner.Paused = false;
            }

            // Possess protagonist
            SurvivorView.PossessAvatar(profileId);

            // Focus and track camera on protagonist
            var cam = Object.FindAnyObjectByType<VillageCamera>();
            if (cam != null)
            {
                cam.SetZoom(25f);
                if (SurvivorView.PossessedAvatar != null)
                {
                    cam.SetFocus(SurvivorView.PossessedAvatar.transform.position);
                    cam.SetTrackingTarget(SurvivorView.PossessedAvatar.transform);
                }
            }
        }
    }
}
