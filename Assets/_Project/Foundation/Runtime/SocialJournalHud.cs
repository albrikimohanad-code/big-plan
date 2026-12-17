using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace WorldFoundation
{
    public sealed class SocialJournalHud : MonoBehaviour
    {
        public WorldFoundationRunner Runner;
        public VillageSceneRouter Router;
        public DialogueLexicon Lexicon;
        public GameObject Panel;
        public Text Heading, Events, Knowledge;
        public Button RemoveButton;
        public Button PossessButton;
        GameObject tacticalBar;
        Text tacticalBarText;
        RectTransform tacticalBarRt;
        GameObject skillHotbar;
        RectTransform skillHotbarRt;
        Button[] hotbarButtons;
        Text[] hotbarTexts;
        static readonly string[] SkillNames = { "", "Whistle", "Lockpick", "Takedown", "First Aid", "Knife", "Smoke Bomb" };

        GameObject questTrackerPanel;
        RectTransform questTrackerRt;
        Text questTitleText;
        Text questDescText;
        Text questTimerText;
        Text questBadgeText;
        int lastQuestNodeId = -1;
        QuestState lastQuestState = (QuestState)(-1);
        QuestObjectiveType lastQuestObjectiveType = (QuestObjectiveType)(-1);
        string lastQuestClueSummary = null;
        int lastRemainingMinute = -999999;
        string lastInteractionPromptText = null;

        GameObject interactionBanner;
        RectTransform interactionBannerRt;
        Text interactionBannerText;
        Button interactionBannerBtn;

        public void LogForensicClue(string clue)
        {
            if (Heading != null)
            {
                Heading.text = $"[FORENSIC DISCOVERY / كشف جنائي]\n{clue}";
            }
        }

        public BuildingAuthoring SelectedBuilding { get; private set; }
        public int SelectedFactionId { get; private set; }
        public int SelectedProfile => profile;
        public bool IsBuildingSelected => SelectedBuilding != null;
        public bool IsFactionSelected => SelectedFactionId > 0;

        Text[] captions;
        int profile;
        float next;
        public bool AllEvents = true;
        readonly StringBuilder b = new StringBuilder(1024);

        GameObject selectionRing;

        void Awake()
        {
            if (Panel != null)
            {
                captions = Panel.GetComponentsInChildren<Text>(true);
            }
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
        }

        void EnsurePossessButton()
        {
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
        }

        Canvas EnsureCanvas()
        {
            var canvas = GetComponentInParent<Canvas>() ?? (Panel != null ? Panel.GetComponentInParent<Canvas>() : null);
            if (canvas == null)
            {
                canvas = VillageEnvironment.EnsureCanvasAndEventSystem();
            }
            return canvas;
        }

        void EnsureTacticalBar()
        {
            if (tacticalBar != null) return;
            var canvas = EnsureCanvas();
            if (canvas == null) return;

            tacticalBar = new GameObject("TacticalAvatarBar", typeof(RectTransform), typeof(Image));
            tacticalBar.transform.SetParent(canvas.transform, false);
            tacticalBarRt = tacticalBar.GetComponent<RectTransform>();
            tacticalBarRt.anchorMin = new Vector2(0.2f, 0.92f);
            tacticalBarRt.anchorMax = new Vector2(0.8f, 0.985f);
            tacticalBarRt.offsetMin = Vector2.zero;
            tacticalBarRt.offsetMax = Vector2.zero;

            var img = tacticalBar.GetComponent<Image>();
            img.color = new Color(0.05f, 0.09f, 0.14f, 0.92f);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(tacticalBar.transform, false);
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(10, 0);
            textRt.offsetMax = new Vector2(-10, 0);

            tacticalBarText = textGo.GetComponent<Text>();
            tacticalBarText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? (Heading != null ? Heading.font : null);
            tacticalBarText.fontSize = 15;
            tacticalBarText.alignment = TextAnchor.MiddleCenter;
            tacticalBarText.color = new Color(0.3f, 1f, 0.85f);
        }

        void HandleTacticalAvatarBar()
        {
            var pv = SurvivorView.PossessedAvatar;
            if (pv != null && pv.State != null && pv.State.Alive)
            {
                EnsureTacticalBar();
                if (tacticalBar != null)
                {
                    if (!tacticalBar.activeSelf) tacticalBar.SetActive(true);
                    var ps = pv.State;
                    var profName = pv.Profile?.Traits?.DisplayName ?? "Avatar";
                    string stanceName = ps.Posture == TacticalPosture.Crouch ? "CROUCH [C to Stand]" : (ps.Posture == TacticalPosture.Prone ? "PRONE [C to Stand]" : "STAND [C to Crouch]");
                    if (tacticalBarText != null)
                    {
                        tacticalBarText.text = $"★ {profName} | HP {ps.Health:0}/100 | {stanceName} | ST {ps.Stamina:0} | Fat {ps.Fatigue:0} | [F/Esc] Release Control";
                    }
                }
            }
            else
            {
                if (tacticalBar != null && tacticalBar.activeSelf)
                {
                    tacticalBar.SetActive(false);
                }
            }
        }

        void EnsureSkillHotbar()
        {
            if (skillHotbar != null) return;
            var canvas = EnsureCanvas();
            if (canvas == null) return;

            skillHotbar = new GameObject("TacticalSkillHotbar", typeof(RectTransform), typeof(Image));
            skillHotbar.transform.SetParent(canvas.transform, false);
            skillHotbarRt = skillHotbar.GetComponent<RectTransform>();
            skillHotbarRt.anchorMin = new Vector2(0.22f, 0.02f);
            skillHotbarRt.anchorMax = new Vector2(0.78f, 0.085f);
            skillHotbarRt.offsetMin = Vector2.zero;
            skillHotbarRt.offsetMax = Vector2.zero;

            var bgImg = skillHotbar.GetComponent<Image>();
            bgImg.color = new Color(0.05f, 0.08f, 0.12f, 0.94f);

            hotbarButtons = new Button[6];
            hotbarTexts = new Text[6];

            float slotWidth = 1f / 6f;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? (Heading != null ? Heading.font : null);

            for (int i = 0; i < 6; i++)
            {
                int skillIndex = i + 1;
                var slotGo = new GameObject($"Slot_{skillIndex}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotGo.transform.SetParent(skillHotbar.transform, false);
                var slotRt = slotGo.GetComponent<RectTransform>();
                slotRt.anchorMin = new Vector2(i * slotWidth + 0.006f, 0.08f);
                slotRt.anchorMax = new Vector2((i + 1) * slotWidth - 0.006f, 0.92f);
                slotRt.offsetMin = Vector2.zero;
                slotRt.offsetMax = Vector2.zero;

                var btn = slotGo.GetComponent<Button>();
                var btnImg = slotGo.GetComponent<Image>();
                btnImg.color = new Color(0.12f, 0.22f, 0.32f, 0.95f);
                hotbarButtons[i] = btn;

                var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
                textGo.transform.SetParent(slotGo.transform, false);
                var textRt = textGo.GetComponent<RectTransform>();
                textRt.anchorMin = Vector2.zero;
                textRt.anchorMax = Vector2.one;
                textRt.offsetMin = Vector2.zero;
                textRt.offsetMax = Vector2.zero;

                var txt = textGo.GetComponent<Text>();
                txt.font = font;
                txt.fontSize = 11;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.color = Color.white;
                txt.text = $"[{skillIndex}] {SkillNames[skillIndex]}";
                hotbarTexts[i] = txt;

                int capturedSkill = skillIndex;
                btn.onClick.AddListener(() => TriggerSkill((TacticalSkillId)capturedSkill));
            }
        }

        void HandleSkillHotbar()
        {
            var pv = SurvivorView.PossessedAvatar;
            if (pv != null && pv.State != null && pv.State.Alive)
            {
                EnsureSkillHotbar();
                if (skillHotbar != null)
                {
                    if (!skillHotbar.activeSelf) skillHotbar.SetActive(true);
                    pv.State.EnsureSkills();
                    var skills = pv.State.Skills;

                    for (int i = 0; i < 6; i++)
                    {
                        int sIdx = i + 1;
                        if (sIdx < skills.Length)
                        {
                            var sk = skills[sIdx];
                            if (hotbarTexts[i] != null)
                            {
                                if (sk.Cooldown > 0)
                                {
                                    hotbarTexts[i].text = $"[{sIdx}] {SkillNames[sIdx]}\n{sk.Cooldown:0.0}s";
                                    hotbarTexts[i].color = new Color(0.95f, 0.5f, 0.2f);
                                    if (hotbarButtons[i] != null) hotbarButtons[i].image.color = new Color(0.2f, 0.15f, 0.15f, 0.9f);
                                }
                                else if (pv.State.Stamina < sk.StaminaCost)
                                {
                                    hotbarTexts[i].text = $"[{sIdx}] {SkillNames[sIdx]}\n{sk.StaminaCost:0} ST";
                                    hotbarTexts[i].color = new Color(0.6f, 0.6f, 0.6f);
                                    if (hotbarButtons[i] != null) hotbarButtons[i].image.color = new Color(0.15f, 0.18f, 0.2f, 0.9f);
                                }
                                else
                                {
                                    hotbarTexts[i].text = $"[{sIdx}] {SkillNames[sIdx]}\n{sk.StaminaCost:0} ST";
                                    hotbarTexts[i].color = Color.white;
                                    if (hotbarButtons[i] != null) hotbarButtons[i].image.color = new Color(0.12f, 0.35f, 0.45f, 0.95f);
                                }
                            }
                        }
                    }

                    var k = UnityEngine.InputSystem.Keyboard.current;
                    if (k != null)
                    {
                        if (k.digit1Key.wasPressedThisFrame) TriggerSkill(TacticalSkillId.Whistle);
                        else if (k.digit2Key.wasPressedThisFrame) TriggerSkill(TacticalSkillId.Lockpick);
                        else if (k.digit3Key.wasPressedThisFrame) TriggerSkill(TacticalSkillId.SilentTakedown);
                        else if (k.digit4Key.wasPressedThisFrame) TriggerSkill(TacticalSkillId.FirstAid);
                        else if (k.digit5Key.wasPressedThisFrame) TriggerSkill(TacticalSkillId.ThrowingKnife);
                        else if (k.digit6Key.wasPressedThisFrame) TriggerSkill(TacticalSkillId.SprintBurst);
                    }
                }
            }
            else
            {
                if (skillHotbar != null && skillHotbar.activeSelf)
                {
                    skillHotbar.SetActive(false);
                }
            }
        }

        public void TriggerSkill(TacticalSkillId skill)
        {
            var pv = SurvivorView.PossessedAvatar;
            if (pv == null || pv.State == null || Runner?.Survival == null || Router == null || Router.CurrentVillage < 0) return;

            string vId = Runner.World.Villages[Router.CurrentVillage].Definition.Id;
            string pId = pv.Profile?.Traits?.Id;
            if (string.IsNullOrEmpty(pId)) return;

            string targetPid = null;
            double tx = pv.State.X;
            double tz = pv.State.Z;

            if (skill == TacticalSkillId.SilentTakedown || skill == TacticalSkillId.ThrowingKnife)
            {
                float maxRange = skill == TacticalSkillId.SilentTakedown ? 2.5f : 10.0f;
                var views = Object.FindObjectsByType<SurvivorView>();
                SurvivorView bestTarget = null;
                float bestDist = maxRange;
                foreach (var v in views)
                {
                    if (v == pv || v.State == null || !v.State.Alive || v.State.IsUnconscious) continue;
                    float d = Vector3.Distance(pv.transform.position, v.transform.position);
                    if (d <= bestDist)
                    {
                        bestDist = d;
                        bestTarget = v;
                    }
                }
                if (bestTarget != null && bestTarget.Profile?.Traits != null)
                {
                    targetPid = bestTarget.Profile.Traits.Id;
                    tx = bestTarget.State.X;
                    tz = bestTarget.State.Z;
                }
            }
            else if (skill == TacticalSkillId.FirstAid)
            {
                targetPid = pId;
            }

            bool executed = Runner.Survival.ExecuteSkill(vId, pId, skill, tx, tz, targetPid);
            if (executed)
            {
                var noiseRenderer = Object.FindAnyObjectByType<TacticalNoiseRenderer>();
                if (noiseRenderer != null)
                {
                    if (skill == TacticalSkillId.Whistle)
                        noiseRenderer.EmitVisualPing(pv.transform.position, 12f, 1.2f);
                    else if (skill == TacticalSkillId.SprintBurst)
                        noiseRenderer.EmitVisualPing(pv.transform.position, 8f, 0.8f);
                }
            }
        }

        void EnsureQuestTracker()
        {
            if (questTrackerPanel != null) return;
            var canvas = EnsureCanvas();
            if (canvas == null) return;

            questTrackerPanel = new GameObject("CausalQuestTracker", typeof(RectTransform), typeof(Image));
            questTrackerPanel.transform.SetParent(canvas.transform, false);
            questTrackerRt = questTrackerPanel.GetComponent<RectTransform>();
            questTrackerRt.anchorMin = new Vector2(0.70f, 0.70f);
            questTrackerRt.anchorMax = new Vector2(0.98f, 0.98f);
            questTrackerRt.offsetMin = Vector2.zero;
            questTrackerRt.offsetMax = Vector2.zero;

            var bgImg = questTrackerPanel.GetComponent<Image>();
            bgImg.color = new Color(0.04f, 0.07f, 0.11f, 0.94f);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? (Heading != null ? Heading.font : null);

            var titleGo = new GameObject("QuestTitle", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(questTrackerPanel.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.05f, 0.76f);
            titleRt.anchorMax = new Vector2(0.95f, 0.96f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            questTitleText = titleGo.GetComponent<Text>();
            questTitleText.font = font;
            questTitleText.fontSize = 13;
            questTitleText.fontStyle = FontStyle.Bold;
            questTitleText.alignment = TextAnchor.MiddleLeft;
            questTitleText.color = new Color(0.95f, 0.8f, 0.2f);

            var badgeGo = new GameObject("QuestBadge", typeof(RectTransform), typeof(Text));
            badgeGo.transform.SetParent(questTrackerPanel.transform, false);
            var badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.05f, 0.58f);
            badgeRt.anchorMax = new Vector2(0.95f, 0.75f);
            badgeRt.offsetMin = Vector2.zero;
            badgeRt.offsetMax = Vector2.zero;
            questBadgeText = badgeGo.GetComponent<Text>();
            questBadgeText.font = font;
            questBadgeText.fontSize = 11;
            questBadgeText.alignment = TextAnchor.MiddleLeft;
            questBadgeText.color = new Color(0.3f, 0.9f, 1f);

            var descGo = new GameObject("QuestDesc", typeof(RectTransform), typeof(Text));
            descGo.transform.SetParent(questTrackerPanel.transform, false);
            var descRt = descGo.GetComponent<RectTransform>();
            descRt.anchorMin = new Vector2(0.05f, 0.22f);
            descRt.anchorMax = new Vector2(0.95f, 0.56f);
            descRt.offsetMin = Vector2.zero;
            descRt.offsetMax = Vector2.zero;
            questDescText = descGo.GetComponent<Text>();
            questDescText.font = font;
            questDescText.fontSize = 11;
            questDescText.alignment = TextAnchor.UpperLeft;
            questDescText.color = Color.white;

            var timerGo = new GameObject("QuestTimer", typeof(RectTransform), typeof(Text));
            timerGo.transform.SetParent(questTrackerPanel.transform, false);
            var timerRt = timerGo.GetComponent<RectTransform>();
            timerRt.anchorMin = new Vector2(0.05f, 0.04f);
            timerRt.anchorMax = new Vector2(0.95f, 0.20f);
            timerRt.offsetMin = Vector2.zero;
            timerRt.offsetMax = Vector2.zero;
            questTimerText = timerGo.GetComponent<Text>();
            questTimerText.font = font;
            questTimerText.fontSize = 12;
            questTimerText.fontStyle = FontStyle.Bold;
            questTimerText.alignment = TextAnchor.MiddleLeft;
            questTimerText.color = new Color(1f, 0.4f, 0.3f);
        }

        void HandleQuestTracker()
        {
            if (Runner?.Survival == null) return;
            if (Runner.Survival.TryGetActiveQuest(out var quest))
            {
                EnsureQuestTracker();
                if (questTrackerPanel != null)
                {
                    if (!questTrackerPanel.activeSelf) questTrackerPanel.SetActive(true);

                    bool questHeaderDirty = quest.NodeId != lastQuestNodeId || 
                                             quest.State != lastQuestState || 
                                             quest.ObjectiveType != lastQuestObjectiveType || 
                                             quest.ClueSummary != lastQuestClueSummary;

                    if (questHeaderDirty)
                    {
                        lastQuestNodeId = quest.NodeId;
                        lastQuestState = quest.State;
                        lastQuestObjectiveType = quest.ObjectiveType;
                        lastQuestClueSummary = quest.ClueSummary;

                        if (questTitleText != null)
                            questTitleText.text = $"★ {quest.QuestTitle}";

                        if (questBadgeText != null)
                        {
                            if (quest.State == QuestState.Mutated)
                                questBadgeText.text = "[MUTATED: FORENSIC CLUE / مسار بديل]";
                            else if (quest.State == QuestState.Succeeded)
                                questBadgeText.text = "[COMPLETED / تمت بنجاح]";
                            else if (quest.State == QuestState.FailedBiological)
                                questBadgeText.text = "[FAILED: BIOLOGICAL DEATH / فشلت بالوفاة]";
                            else
                                questBadgeText.text = $"[ACTIVE / نشطة: {quest.ObjectiveType}]";
                        }

                        if (questDescText != null)
                        {
                            string clueInfo = !string.IsNullOrEmpty(quest.ClueSummary) ? $"\nClue: {quest.ClueSummary}" : "";
                            questDescText.text = $"{quest.Description}{clueInfo}";
                        }
                    }

                    if (questTimerText != null && Runner.World != null)
                    {
                        double rem = quest.DeadlineMinutes - Runner.World.Minutes;
                        int remMin = (int)rem;
                        if (remMin != lastRemainingMinute)
                        {
                            lastRemainingMinute = remMin;
                            if (rem > 0)
                            {
                                int h = remMin / 60;
                                int m = remMin % 60;
                                questTimerText.text = $"⏱ DEADLINE: {h}h {m:00}m / المهلة";
                                questTimerText.color = rem < 300 ? new Color(1f, 0.3f, 0.3f) : new Color(1f, 0.85f, 0.2f);
                            }
                            else
                            {
                                questTimerText.text = "⏱ DEADLINE EXPIRED / انتهت المهلة";
                                questTimerText.color = Color.red;
                            }
                        }
                    }
                }
            }
            else
            {
                if (questTrackerPanel != null && questTrackerPanel.activeSelf)
                {
                    questTrackerPanel.SetActive(false);
                    lastQuestNodeId = -1;
                    lastQuestState = (QuestState)(-1);
                    lastQuestObjectiveType = (QuestObjectiveType)(-1);
                    lastQuestClueSummary = null;
                    lastRemainingMinute = -999999;
                }
            }
        }

        void EnsureInteractionBanner()
        {
            if (interactionBanner != null) return;
            var canvas = EnsureCanvas();
            if (canvas == null) return;

            interactionBanner = new GameObject("ProximityInteractionBanner", typeof(RectTransform), typeof(Image), typeof(Button));
            interactionBanner.transform.SetParent(canvas.transform, false);
            interactionBannerRt = interactionBanner.GetComponent<RectTransform>();
            interactionBannerRt.anchorMin = new Vector2(0.28f, 0.095f);
            interactionBannerRt.anchorMax = new Vector2(0.72f, 0.145f);
            interactionBannerRt.offsetMin = Vector2.zero;
            interactionBannerRt.offsetMax = Vector2.zero;

            var bgImg = interactionBanner.GetComponent<Image>();
            bgImg.color = new Color(0.10f, 0.38f, 0.50f, 0.95f);

            interactionBannerBtn = interactionBanner.GetComponent<Button>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? (Heading != null ? Heading.font : null);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(interactionBanner.transform, false);
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;

            interactionBannerText = textGo.GetComponent<Text>();
            interactionBannerText.font = font;
            interactionBannerText.fontSize = 13;
            interactionBannerText.fontStyle = FontStyle.Bold;
            interactionBannerText.alignment = TextAnchor.MiddleCenter;
            interactionBannerText.color = Color.white;

            interactionBannerBtn.onClick.AddListener(() =>
            {
                var pv = SurvivorView.PossessedAvatar;
                if (pv != null && SurvivorView.HasActiveInteractionPrompt)
                {
                    if (SurvivorView.ActiveInteractionTargetSlot == -2)
                    {
                        pv.ExecuteWarehouseLootInteraction();
                    }
                    else if (SurvivorView.ActiveInteractionTargetSlot == -3)
                    {
                        pv.ExecuteWildForageInteraction();
                    }
                    else if (SurvivorView.ActiveInteractionTargetState != null)
                    {
                        pv.ExecuteProximityInteraction(
                            SurvivorView.ActiveInteractionTargetSlot,
                            SurvivorView.ActiveInteractionTargetState,
                            SurvivorView.ActiveInteractionTargetName ?? "Target");
                    }
                    else if (SurvivorView.ActiveInteractionTarget != null && SurvivorView.ActiveInteractionTarget.State != null)
                    {
                        var target = SurvivorView.ActiveInteractionTarget;
                        pv.ExecuteProximityInteraction(target.ResidentSlot, target.State, target.Profile?.Traits?.DisplayName ?? target.State.ProfileId);
                    }
                }
            });
        }

        void HandleInteractionBanner()
        {
            if (SurvivorView.PossessedAvatar != null && SurvivorView.HasActiveInteractionPrompt && !string.IsNullOrEmpty(SurvivorView.ActiveInteractionPromptText))
            {
                EnsureInteractionBanner();
                if (interactionBanner != null)
                {
                    if (!interactionBanner.activeSelf) interactionBanner.SetActive(true);
                    if (interactionBannerText != null && SurvivorView.ActiveInteractionPromptText != lastInteractionPromptText)
                    {
                        lastInteractionPromptText = SurvivorView.ActiveInteractionPromptText;
                        interactionBannerText.text = lastInteractionPromptText;
                    }
                }
            }
            else
            {
                lastInteractionPromptText = null;
                if (interactionBanner != null && interactionBanner.activeSelf)
                {
                    interactionBanner.SetActive(false);
                }
            }
        }

        public void TogglePossessSelected()
        {
            HandleProtagonistPossessionHotkey();
        }

        public void HandleProtagonistPossessionHotkey()
        {
            var pv = SurvivorView.PossessedAvatar;
            if (pv != null)
            {
                pv.Unpossess();
            }
            else
            {
                // Strict Protagonist Lock (Directive #238, #239):
                // Hotkey [F] possesses ONLY the designated protagonist (v01_p01)
                SurvivorView.PossessAvatar(SurvivorView.ProtagonistProfileId);
            }
        }

        void EnsureRemoveButton()
        {
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            Panel.SetActive(!Panel.activeSelf);
            if (Panel.activeSelf && captions != null)
            {
                foreach (var text in captions)
                {
                    if (text.font != null) text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
                    text.SetAllDirty();
                }
            }
            next = 0;
            UpdateSelectionRing();
        }

        public void NextCharacter()
        {
            SelectedBuilding = null;
            SelectedFactionId = 0;
            if (Runner.Survival != null && Runner.Survival.Profiles.Count > 0)
            {
                profile = (profile + 1) % Runner.Survival.Profiles.Count;
            }
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
            next = 0;
            UpdateSelectionRing();
        }

        public void PreviousCharacter()
        {
            SelectedBuilding = null;
            SelectedFactionId = 0;
            if (Runner.Survival != null && Runner.Survival.Profiles.Count > 0)
            {
                profile = (profile - 1 + Runner.Survival.Profiles.Count) % Runner.Survival.Profiles.Count;
            }
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
            next = 0;
            UpdateSelectionRing();
        }

        public void NextPage(int pageSize = 10)
        {
            SelectedBuilding = null;
            SelectedFactionId = 0;
            if (Runner.Survival != null && Runner.Survival.Profiles.Count > 0)
            {
                profile = (profile + pageSize) % Runner.Survival.Profiles.Count;
            }
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
            next = 0;
            UpdateSelectionRing();
        }

        public void PreviousPage(int pageSize = 10)
        {
            SelectedBuilding = null;
            SelectedFactionId = 0;
            if (Runner.Survival != null && Runner.Survival.Profiles.Count > 0)
            {
                profile = (profile - pageSize + Runner.Survival.Profiles.Count) % Runner.Survival.Profiles.Count;
            }
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
            next = 0;
            UpdateSelectionRing();
        }

        public void ToggleFilter()
        {
            AllEvents = !AllEvents;
            next = 0;
        }

        public void SelectCharacter(int idx)
        {
            SelectedBuilding = null;
            SelectedFactionId = 0;
            profile = idx;
            if (Panel != null && !Panel.activeSelf) Panel.SetActive(true);
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
            next = 0;
            UpdateSelectionRing();
        }

        public void SelectBuilding(BuildingAuthoring building)
        {
            SelectedBuilding = building;
            SelectedFactionId = 0;
            if (Panel != null && !Panel.activeSelf) Panel.SetActive(true);
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
            next = 0;
            UpdateSelectionRing();
        }

        public void SelectFaction(int factionId)
        {
            SelectedBuilding = null;
            SelectedFactionId = factionId;
            profile = -1;
            if (Panel != null && !Panel.activeSelf) Panel.SetActive(true);
            if (RemoveButton != null) RemoveButton.gameObject.SetActive(false);
            if (PossessButton != null) PossessButton.gameObject.SetActive(false);
            next = 0;
            UpdateSelectionRing();
        }

        public void RemoveSelectedCharacter()
        {
            // Removed by Directive #238: Arbitrary character removal is disabled.
        }

        void Handle3DSelection()
        {
            bool mouseClicked = false;
            Vector2 mousePos = Vector2.zero;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    mouseClicked = true;
                    mousePos = mouse.position.ReadValue();
                }
            }
            if (!mouseClicked) return;
            if (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;

            var cam = Camera.main;
            if (cam == null) return;
            if (CharacterSelectionModal.IsAnyModalOpen) return;

            if (Panel != null && Panel.activeInHierarchy)
            {
                var rt = Panel.GetComponent<RectTransform>();
                if (rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, mousePos))
                    return;
            }

            if (tacticalBar != null && tacticalBar.activeInHierarchy && tacticalBarRt != null)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(tacticalBarRt, mousePos))
                    return;
            }

            if (skillHotbar != null && skillHotbar.activeInHierarchy && skillHotbarRt != null)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(skillHotbarRt, mousePos))
                    return;
            }

            if (questTrackerPanel != null && questTrackerPanel.activeInHierarchy && questTrackerRt != null)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(questTrackerRt, mousePos))
                    return;
            }

            if (interactionBanner != null && interactionBanner.activeInHierarchy && interactionBannerRt != null)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(interactionBannerRt, mousePos))
                    return;
            }

            Ray ray = cam.ScreenPointToRay(mousePos);
            if (Physics.Raycast(ray, out RaycastHit hit, 300f))
            {
                var survivor = hit.collider.GetComponentInParent<SurvivorView>();
                if (survivor != null && survivor.Profile != null && Runner?.Survival != null)
                {
                    string vId = survivor.Village != null ? survivor.Village.VillageId : (Router.CurrentVillage >= 0 && Router.CurrentVillage < Runner.World.Villages.Count ? Runner.World.Villages[Router.CurrentVillage].Definition.Id : null);
                    int idx = vId != null ? Runner.Survival.ResidentIndex(vId, survivor.Profile.Traits.Id) : Runner.Survival.ProfileIndex(survivor.Profile.Traits.Id);
                    if (idx >= 0)
                    {
                        SelectCharacter(idx);
                        return;
                    }
                }

                var building = hit.collider.GetComponentInParent<BuildingAuthoring>();
                if (building != null)
                {
                    SelectBuilding(building);
                    return;
                }

                // Check if clicking inside an active authored territory polygon
                var zones = Object.FindObjectsByType<FactionTerritoryAuthoring>();
                for (int i = 0; i < zones.Length; i++)
                {
                    var z = zones[i];
                    if (z != null && z.Visible && z.FactionId > 0 && z.ContainsPoint(hit.point))
                    {
                        SelectFaction(z.FactionId);
                        return;
                    }
                }
            }
        }

        void CreateSelectionRing()
        {
            if (selectionRing != null) return;
            selectionRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            selectionRing.name = "SelectionIndicatorRing";
            var col = selectionRing.GetComponent<Collider>();
            if (col != null) Destroy(col);
            selectionRing.transform.localScale = new Vector3(2.2f, 0.04f, 2.2f);
            var rend = selectionRing.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
                rend.material.color = new Color(0.2f, 0.9f, 1f, 0.6f);
            }
            selectionRing.SetActive(false);
        }

        void UpdateSelectionRing()
        {
            if (selectionRing == null) CreateSelectionRing();
            if (Panel == null || !Panel.activeSelf)
            {
                selectionRing.SetActive(false);
                return;
            }

            if (SelectedFactionId > 0 && Runner?.Survival != null && Router.CurrentVillage >= 0)
            {
                string id = Runner.World.Villages[Router.CurrentVillage].Definition.Id;
                if (Runner.Survival.TryGetFaction(id, SelectedFactionId, out var faction))
                {
                    selectionRing.SetActive(true);
                    float elev = Terrain.activeTerrain != null ? Terrain.activeTerrain.SampleHeight(new Vector3((float)faction.CenterX, 0, (float)faction.CenterZ)) : 0f;
                    selectionRing.transform.position = new Vector3((float)faction.CenterX, elev + 0.1f, (float)faction.CenterZ);
                    float diameter = (float)faction.Radius * 2.0f;
                    selectionRing.transform.localScale = new Vector3(diameter, 0.08f, diameter);
                    var rend = selectionRing.GetComponent<Renderer>();
                    if (rend != null && rend.material != null)
                    {
                        Color c = faction.ColorIndex == 0 ? new Color(0.92f, 0.22f, 0.20f, 0.8f) :
                                  faction.ColorIndex == 1 ? new Color(0.15f, 0.85f, 0.35f, 0.8f) :
                                  faction.ColorIndex == 2 ? new Color(0.95f, 0.78f, 0.12f, 0.8f) :
                                  faction.ColorIndex == 3 ? new Color(0.20f, 0.58f, 0.98f, 0.8f) :
                                  faction.ColorIndex == 4 ? new Color(0.68f, 0.26f, 0.90f, 0.8f) :
                                  new Color(0.12f, 0.85f, 0.85f, 0.8f);
                        rend.material.color = c;
                    }
                    return;
                }
            }

            if (SelectedBuilding != null)
            {
                selectionRing.SetActive(true);
                selectionRing.transform.position = SelectedBuilding.transform.position + Vector3.up * 0.05f;
                selectionRing.transform.localScale = new Vector3(4.5f, 0.04f, 4.5f);
                var rend = selectionRing.GetComponent<Renderer>();
                if (rend != null && rend.material != null) rend.material.color = new Color(1f, 0.85f, 0.2f, 0.6f);
            }
            else if (Runner?.Survival != null && Router.CurrentVillage >= 0)
            {
                string id = Runner.World.Villages[Router.CurrentVillage].Definition.Id;
                var hab = Runner.Survival.FindHabitat(id);
                if (hab != null && profile >= 0 && profile < hab.Residents.Length)
                {
                    var res = hab.Residents[profile];
                    selectionRing.SetActive(res.Alive);
                    selectionRing.transform.position = new Vector3((float)res.X, (float)res.Y + 0.05f, (float)res.Z);
                    selectionRing.transform.localScale = new Vector3(2.2f, 0.04f, 2.2f);
                    var rend = selectionRing.GetComponent<Renderer>();
                    if (rend != null && rend.material != null) rend.material.color = new Color(0.2f, 0.9f, 1f, 0.6f);
                }
                else
                {
                    selectionRing.SetActive(false);
                }
            }
            else
            {
                selectionRing.SetActive(false);
            }
        }

        void Update()
        {
            Handle3DSelection();
            HandleTacticalAvatarBar();
            HandleSkillHotbar();
            HandleQuestTracker();
            HandleInteractionBanner();

            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null && k.fKey.wasPressedThisFrame)
            {
                TogglePossessSelected();
            }

            if (Panel == null || !Panel.activeSelf || Runner?.Survival == null)
            {
                if (selectionRing != null && selectionRing.activeSelf) selectionRing.SetActive(false);
                return;
            }

            UpdateSelectionRing();

            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;

            var sim = Runner.Survival;
            if (Router.CurrentVillage < 0)
            {
                Heading.text = "Enter a village to inspect its social life.";
                Events.text = Knowledge.text = "";
                return;
            }

            string id = Runner.World.Villages[Router.CurrentVillage].Definition.Id;
            var hab = sim.FindHabitat(id);
            if (hab == null) return;

            if (SelectedFactionId > 0)
            {
                RenderFactionInspection(sim, id, hab);
                return;
            }

            if (SelectedBuilding != null)
            {
                RenderBuildingInspection(hab);
                return;
            }

            RenderCharacterInspection(sim, id, hab);
        }

        void RenderBuildingInspection(HabitatState hab)
        {
            var bld = SelectedBuilding;
            string ownerStr = bld.GetOwnershipSummary();
            string typeName = bld.Kind == BuildingKind.House ? "House" : bld.Kind == BuildingKind.Camp ? "Camp Tent" : bld.Kind == BuildingKind.Bedroll ? "Bedroll Mat" : bld.Kind == BuildingKind.RoughGround ? "Rough Ground (Open Campfire)" : bld.Kind == BuildingKind.CommunalWarehouse ? "Communal Warehouse" : "Market Bazaar";

            Heading.text = $"[BUILDING] {bld.BuildingName}\n[{typeName}]";

            b.Clear();
            b.AppendLine($"OWNER: {ownerStr}");
            b.AppendLine($"TYPE: {typeName}");
            b.AppendLine($"COMFORT: +{bld.ComfortBonus:0} Morale bonus");
            b.AppendLine();
            b.AppendLine("THERMAL & CLIMATE PROTECTION:");
            b.AppendLine($"  Cold Insulation: {bld.ColdInsulation:0.1}x (winter protection)");
            b.AppendLine($"  Heat Shade: {bld.HeatShade:0.1}x (sun protection)");
            b.AppendLine($"  Weather Exposure: {bld.WeatherExposure:P0}");
            Events.text = b.ToString();

            b.Clear();
            b.AppendLine("STORAGE & ECONOMIC STOCKS:");
            b.AppendLine($"  Stored Food: {bld.CurrentFoodStored:0.1} / {bld.FoodStorageCapacity:0} units");
            b.AppendLine($"  Stored Water: {bld.CurrentWaterStored:0.1} / {bld.WaterStorageCapacity:0} units");
            b.AppendLine($"  Stored Coins: {bld.StoredCoins:0.0} coins");
            b.AppendLine();
            if (bld.Kind == BuildingKind.CommunalWarehouse)
            {
                string status = hab.WarehouseLocked ? "LOCKED 🔒 (Monopolized)" : "OPEN 🔓 (Available to Villagers)";
                b.AppendLine($"Warehouse Governance: {status}");
                if (hab.RevoltActive) b.AppendLine("⚠️ POPULAR REVOLT ACTIVE: Villagers storming stores!");
            }
            else if (bld.Kind == BuildingKind.MarketBazaar || bld.IsMarketStall)
            {
                b.AppendLine("Market Status: Active trading center for commodities & wages.");
            }
            Knowledge.text = b.ToString();
        }

        void RenderCharacterInspection(SurvivalSimulation sim, string id, HabitatState hab)
        {
            var h = sim.SocialState(id);
            if (h == null || profile >= h.Agents.Length || profile >= hab.Residents.Length) return;

            var a = h.Agents[profile];
            var resident = hab.Residents[profile];
            var prof = sim.FindProfile(resident.ProfileId) ?? sim.GetProfile(Router.CurrentVillage, profile) ?? (profile < sim.Profiles.Count ? sim.Profiles[profile] : null);
            if (prof == null) return;

            ShelterKind currentShelter = resident.CurrentShelter;
            string guardStr = prof.IsNightGuard ? " [Guard]" : "";
            string shelterStr = $" [{currentShelter}]";
            string contractStr = a.ContractKind == LaborContractKind.WageLabor ? " [Wage Labor]" : a.ContractKind == LaborContractKind.ExploitedLabor ? " [Exploited]" : a.ContractKind == LaborContractKind.FairCooperation ? " [Co-op]" : a.ContractKind == LaborContractKind.CharitableRelief ? " [Charity]" : "";
            string actStr = resident.Action == SurvivalAction.Working ? "Working" : resident.Action == SurvivalAction.Sleeping ? "Sleeping" : resident.Action == SurvivalAction.Patrolling ? "Patrolling" : resident.Action.ToString();
            string status = !resident.Alive ? (resident.Buried ? "Deceased (Buried)" : "Deceased (Unburied)") : (actStr + contractStr + guardStr + shelterStr);

            int totalSurvivors = hab.Residents.Length;
            int pageNum = (profile / 10) + 1;
            int totalPages = (totalSurvivors + 9) / 10;
            string pageStr = $"[#{profile + 1}/{totalSurvivors} | Page {pageNum}/{totalPages}]";
            Heading.text = $"{prof.DisplayName} {pageStr} | {status} | {(AllEvents ? "Village events" : "Character events")}";

            b.Clear();
            int shown = 0;
            for (int n = 0; n < h.JournalCount && shown < 4; n++)
            {
                var e = h.Journal[(h.JournalCursor - 1 - n + h.Journal.Length) % h.Journal.Length];
                if (!AllEvents && e.Actor != profile && e.Listener != profile) continue;
                b.AppendLine(Lexicon.Compose(e, sim, id)).AppendLine();
                shown++;
            }
            Events.text = b.ToString();

            b.Clear();
            b.AppendLine($"VITALS: HP {resident.Health:0}/100 | Food {resident.Hunger:0}% | Water {resident.Thirst:0}% | Fat {resident.Fatigue:0}% | {resident.BodyTemperature:0.1} C | Morale {resident.Morale:0}");
            b.AppendLine($"NUTRITION: Plant {resident.PlantNutrition:0}% | Animal {resident.AnimalNutrition:0}% | Toxicity {resident.WaterToxicity:0}%");
            if (resident.NauseaUntilMinute > sim.Minutes)
            {
                b.AppendLine($"[STATUS] Sick / Nauseated from contaminated water ({resident.NauseaUntilMinute - sim.Minutes:0}m remaining)");
            }
            if (resident.LastMealKind0 != 0 || resident.LastMealKind1 != 0 || resident.LastMealKind2 != 0 || resident.LastMealKind3 != 0)
            {
                b.AppendLine($"DIETARY VARIETY: Last Meals: [{(FoodCommodityKind)resident.LastMealKind0}, {(FoodCommodityKind)resident.LastMealKind1}, {(FoodCommodityKind)resident.LastMealKind2}, {(FoodCommodityKind)resident.LastMealKind3}]");
            }
            b.AppendLine($"WEALTH & COINS: {resident.Coins:0.0} coins | Inventory: {resident.Food:0.1}F / {resident.Water:0.1}W");
            b.AppendLine($"SHELTER TIER: {resident.CurrentShelter} | Pantry: {resident.HomeStoredFood:0.1}F / {resident.HomeStoredWater:0.1}W (Cap {prof.StorageCapacity:0})");
            b.AppendLine($"TRAITS: Prudence {prof.Prudence:0} | Frugal {prof.Frugality:0} | Endurance {prof.Endurance:0} | Coop {prof.Cooperation:0}");
            b.AppendLine($"DESPERATION: {a.Desperation:0}% | Betrayal Readiness: {a.BetrayalReadiness:0}%");

            if (a.ContractKind != LaborContractKind.None && a.ContractEmployer >= 0)
            {
                var empProf = a.ContractEmployer < hab.Residents.Length ? (sim.FindProfile(hab.Residents[a.ContractEmployer].ProfileId) ?? sim.GetProfile(Router.CurrentVillage, a.ContractEmployer)) : null;
                string empName = empProf != null ? empProf.DisplayName : (a.ContractEmployer < sim.Profiles.Count ? sim.Profiles[a.ContractEmployer].DisplayName : $"Resident #{a.ContractEmployer}");
                b.AppendLine($"LABOR CONTRACT: {a.ContractKind} with {empName}");
            }

            if (a.FactionId > 0 && sim.TryGetFaction(id, a.FactionId, out var fac))
            {
                string rankStr = a.FactionRank == 2 ? "Boss / Leader" : a.FactionRank == 1 ? "Lieutenant / Guard" : "Soldier / Member";
                string leaderName = fac.Leader >= 0 && fac.Leader < hab.Residents.Length ? (sim.FindProfile(hab.Residents[fac.Leader].ProfileId)?.DisplayName ?? sim.GetProfile(Router.CurrentVillage, fac.Leader)?.DisplayName ?? $"Leader #{fac.Leader}") : (fac.Leader >= 0 && fac.Leader < sim.Profiles.Count ? sim.Profiles[fac.Leader].DisplayName : "");
                string facName = SurvivalSimulation.FactionDisplayName(fac.Kind, fac.Id, leaderName);
                b.AppendLine($"FACTION: [{facName}] | Role: {rankStr} | Loyalty: {a.FactionLoyalty:0}%");
                b.AppendLine($"  Turf Dominance: {fac.Influence:0}% influence | Territory: {fac.Radius:0.0}m radius");
            }

            if (a.ResidingTerritoryFactionId > 0 && sim.TryGetFaction(id, a.ResidingTerritoryFactionId, out var terrFac))
            {
                if (a.FactionId != terrFac.Id)
                {
                    string rfacLeader = terrFac.Leader >= 0 && terrFac.Leader < hab.Residents.Length ? (sim.FindProfile(hab.Residents[terrFac.Leader].ProfileId)?.DisplayName ?? sim.GetProfile(Router.CurrentVillage, terrFac.Leader)?.DisplayName ?? $"Leader #{terrFac.Leader}") : (terrFac.Leader >= 0 && terrFac.Leader < sim.Profiles.Count ? sim.Profiles[terrFac.Leader].DisplayName : "");
                    string rfacName = SurvivalSimulation.FactionDisplayName(terrFac.Kind, terrFac.Id, rfacLeader);
                    string ruleStr = terrFac.Kind == FactionKind.SyndicateGang ? "Subject to Protection Racket (1.0 Coin Tribute)" :
                                     terrFac.Kind == FactionKind.Commune ? "Peaceful Neighbor (Voluntary Mutual Aid)" :
                                     terrFac.Kind == FactionKind.MerchantGuild ? "Commercial Quarter (Wage Labor & Tariffs)" :
                                     terrFac.Kind == FactionKind.DefenseLeague ? "Protected by Town Watch Security" :
                                     terrFac.Kind == FactionKind.RebelParty ? "Subject to Popular Taxation if Wealthy" :
                                     "Under Faction Territorial Jurisdiction";
                    b.AppendLine($"TERRITORY STATUS: Non-Member living inside [{rfacName}] territory.");
                    b.AppendLine($"  Jurisdiction Rule: {ruleStr}");
                }
            }

            if (a.Migrating)
            {
                b.AppendLine($"[MIGRATION ACTIVE] Heading to {a.MigrationTargetVillage} (Transit: {a.RoadTransitProgress:P0})");
            }

            if (hab.RevoltActive)
            {
                b.AppendLine("[COMMUNAL REVOLT ACTIVE] Warehouse breached by hungry villagers!");
            }

            int known = 0;
            for (int r = 0; r < a.Knowledge.Length; r++)
            {
                var k = a.Knowledge[r];
                if (k.Evidence == EvidenceKind.Unknown) continue;
                known++;
                var site = sim.ResourceDefinition(id, r);
                b.AppendLine($"Site {site.Id}: {k.Evidence} {k.Confidence:0}% | seen {Runner.World.Minutes - k.ObservedMinute:0}m ago");
            }
            if (known == 0) b.AppendLine("No resource locations known.");

            Knowledge.text = b.ToString();
        }

        void RenderFactionInspection(SurvivalSimulation sim, string id, HabitatState hab)
        {
            var h = sim.SocialState(id);
            if (h == null || !sim.TryGetFaction(id, SelectedFactionId, out var f))
            {
                SelectedFactionId = 0;
                profile = 0;
                return;
            }

            string leaderName = f.Leader >= 0 && f.Leader < hab.Residents.Length ? (sim.FindProfile(hab.Residents[f.Leader].ProfileId)?.DisplayName ?? sim.GetProfile(Router.CurrentVillage, f.Leader)?.DisplayName ?? "None") : (f.Leader >= 0 && f.Leader < sim.Profiles.Count ? sim.Profiles[f.Leader].DisplayName : "None");
            string factionName = SurvivalSimulation.FactionDisplayName(f.Kind, f.Id, leaderName);
            string kindLabel = f.Kind == FactionKind.Commune ? "COMMUNE & COOPERATIVE" : f.Kind == FactionKind.MerchantGuild ? "MERCHANT GUILD & CARTEL" : f.Kind == FactionKind.SyndicateGang ? "SYNDICATE GANG & OUTLAWS" : f.Kind == FactionKind.DefenseLeague ? "TOWN WATCH & DEFENSE LEAGUE" : f.Kind == FactionKind.RebelParty ? "REBEL VANGUARD & POPULAR FRONT" : "NOMAD CLAN";

            Heading.text = $"[TERRITORIAL FACTION]\n{factionName}\n[{kindLabel}]";

            b.Clear();
            b.AppendLine("FACTION DOCTRINE & STRATEGY:");
            switch (f.Kind)
            {
                case FactionKind.Commune:
                    b.AppendLine("  'United in survival' — Egalitarian commune prioritizing mutual relief, shared storehouses, and equal distribution.");
                    break;
                case FactionKind.MerchantGuild:
                    b.AppendLine("  'Wealth commands labor' — Commercial syndicate employing wage workers, controlling market trading, and securing monopoly.");
                    break;
                case FactionKind.SyndicateGang:
                    b.AppendLine("  'Take what we are owed' — Outlaw syndicate formed in rebellion against exploitation to enforce territorial turf.");
                    break;
                case FactionKind.DefenseLeague:
                    b.AppendLine("  'Guard the perimeter' — Vigilant town watch securing boundaries, protecting public resources, and preserving order.");
                    break;
                case FactionKind.RebelParty:
                    b.AppendLine("  'Storm the storehouses' — Popular uprising against hoarding; breaches locks and distributes rations to the starving.");
                    break;
                default:
                    b.AppendLine("  Independent faction coordinating survival within their claimed territorial borders.");
                    break;
            }
            b.AppendLine();
            b.AppendLine("RECENT FACTION ACTIVITIES & TURF EVENTS:");
            int shown = 0;
            for (int n = 0; n < h.JournalCount && shown < 4; n++)
            {
                var e = h.Journal[(h.JournalCursor - 1 - n + h.Journal.Length) % h.Journal.Length];
                bool isMember = (e.Actor >= 0 && e.Actor < h.Agents.Length && h.Agents[e.Actor].FactionId == f.Id) ||
                                (e.Listener >= 0 && e.Listener < h.Agents.Length && h.Agents[e.Listener].FactionId == f.Id);
                if (!isMember && e.Kind != SocialEventKind.FactionFormed && e.Kind != SocialEventKind.TerritoryClaimed) continue;
                b.AppendLine(Lexicon.Compose(e, sim, id)).AppendLine();
                shown++;
            }
            if (shown == 0) b.AppendLine("  No recent faction incidents recorded in journal.");
            Events.text = b.ToString();

            b.Clear();
            b.AppendLine("TURF & TERRITORIAL DOMINANCE:");
            b.AppendLine($"  Turf Center: ({f.CenterX:0.1}, {f.CenterZ:0.1})");
            b.AppendLine($"  Territory Radius: {f.Radius:0.1} meters (Strict Non-Overlapping Zone)");
            b.AppendLine($"  Territory Influence: {f.Influence:0}% Control (Dominates Contested Borders)");
            b.AppendLine($"  Active Members: {f.MemberCount} survivors | Formed: {Runner.World.Minutes - f.FormedMinute:0}m ago");
            b.AppendLine();

            b.AppendLine("INTERNAL FOCAL SITES (Enclosed in Territory):");
            b.AppendLine($"  • Public Council Hall: ({f.CouncilX:0.1}, {f.CouncilZ:0.1})");
            b.AppendLine($"  • Private Market: ({f.MarketX:0.1}, {f.MarketZ:0.1})");
            b.AppendLine($"  • Faction Warehouse: ({f.WarehouseX:0.1}, {f.WarehouseZ:0.1})");
            b.AppendLine();

            string guardName = f.WarehouseGuard >= 0 && f.WarehouseGuard < hab.Residents.Length ? (sim.FindProfile(hab.Residents[f.WarehouseGuard].ProfileId)?.DisplayName ?? sim.GetProfile(Router.CurrentVillage, f.WarehouseGuard)?.DisplayName ?? "None") : (f.WarehouseGuard >= 0 && f.WarehouseGuard < sim.Profiles.Count ? sim.Profiles[f.WarehouseGuard].DisplayName : "None");
            b.AppendLine("WAREHOUSE INVENTORY & GUARD LOGISTICS:");
            b.AppendLine($"  Warehouse Sentinel: {guardName} (Rank: Lieutenant / Sentinel)");
            b.AppendLine($"  Guarded Supplies: {f.WarehouseFood:0.1} Food | {f.WarehouseWater:0.1} Water | {f.WarehouseCoins:0.1} Coins");
            if (f.Kind == FactionKind.SyndicateGang)
            {
                b.AppendLine("  Distribution Strata: Tiered by Rank (Boss 50% cut, Lieutenant/Guard 35%, Grunt scraps 15%).");
                b.AppendLine("  Territorial Law: Protection Racket Tribute (1.0 coin or 0.35 food/water demanded from non-members; refusal triggers assault).");
            }
            else if (f.Kind == FactionKind.Commune)
            {
                b.AppendLine("  Distribution Strata: Egalitarian Need-Based (Fair equal rations distributed from guarded communal storehouse).");
                b.AppendLine("  Territorial Law: Peaceful Neighbor Coexistence (Mutual respect, voluntary trade and cooperation pacts).");
            }
            else if (f.Kind == FactionKind.MerchantGuild)
            {
                b.AppendLine("  Distribution Strata: Commercial Wages & Dividend Payouts.");
                b.AppendLine("  Territorial Law: Trade Monopoly (Wage contracts offered to non-members, commercial tariffs on outside trade).");
            }
            else if (f.Kind == FactionKind.DefenseLeague)
            {
                b.AppendLine("  Distribution Strata: Town Watch Security Reserve & Provisions.");
                b.AppendLine("  Territorial Law: Town Watch Peace Order (Safeguards residents from gang extortion, reduces desperation).");
            }
            else if (f.Kind == FactionKind.RebelParty)
            {
                b.AppendLine("  Distribution Strata: Popular Front Rationing to the Needy.");
                b.AppendLine("  Territorial Law: Revolutionary Taxation (Taxes wealthy residents >=6 coins, provides relief to the destitute).");
            }
            else
            {
                b.AppendLine("  Distribution Strata: Clan Kinship Pooling.");
                b.AppendLine("  Territorial Law: Clan Perimeter (Wary defensive tolerance of outsiders).");
            }
            b.AppendLine();

            b.AppendLine("LEADERSHIP & MEMBER ROSTER:");
            b.AppendLine($"  LEADER: {leaderName} (Profile #{f.Leader})");

            double totalCoins = 0;
            double totalFood = 0;
            double totalWater = 0;

            for (int p = 0; p < hab.Residents.Length; p++)
            {
                if (p < h.Agents.Length && h.Agents[p].FactionId == f.Id)
                {
                    var res = hab.Residents[p];
                    var ap = h.Agents[p];
                    if (res.Alive && !res.Departed)
                    {
                        totalCoins += res.Coins;
                        totalFood += res.Food + res.HomeStoredFood;
                        totalWater += res.Water + res.HomeStoredWater;
                        string rankStr = ap.FactionRank == 2 ? "Boss" : ap.FactionRank == 1 ? "Lieutenant/Guard" : "Soldier";
                        var memProf = sim.FindProfile(res.ProfileId) ?? sim.GetProfile(Router.CurrentVillage, p);
                        string memName = memProf != null ? memProf.DisplayName : (p < sim.Profiles.Count ? sim.Profiles[p].DisplayName : res.ProfileId);
                        b.AppendLine($"  • {memName} [{rankStr}] - HP {res.Health:0} | {res.Action} | Loyalty: {ap.FactionLoyalty:0}%");
                    }
                }
            }
            b.AppendLine();
            b.AppendLine("FACTION COLLECTIVE ASSETS:");
            b.AppendLine($"  Combined Treasury: {totalCoins:0.0} coins");
            b.AppendLine($"  Aggregate Provisions: {totalFood:0.1} Food / {totalWater:0.1} Water");
            Knowledge.text = b.ToString();
        }
    }
}
