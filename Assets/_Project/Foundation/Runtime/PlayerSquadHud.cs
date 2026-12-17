using System;
using UnityEngine;
using UnityEngine.UI;

namespace WorldFoundation
{
    /// <summary>
    /// Tactical Squad HUD Drawer & Roster Management (Phase 18).
    /// Displays 4-member squad roster (Tariq + 3 Recruited Companions).
    /// Provides hotkeys [1]..[4] to switch active hero, live HP/Stamina/Stance meters,
    /// and Synchronized Shadow Planning Mode controls.
    /// </summary>
    public sealed class PlayerSquadHud : MonoBehaviour
    {
        public static PlayerSquadHud Instance { get; private set; }

        GameObject squadBarPanel;
        RectTransform squadBarRt;
        GameObject[] memberCards = new GameObject[4];
        Image[] cardBackgrounds = new Image[4];
        Text[] cardTexts = new Text[4];
        Button[] cardButtons = new Button[4];

        GameObject shadowBanner;
        RectTransform shadowBannerRt;
        Text shadowBannerText;

        GameObject shadowGhostInstance;
        LineRenderer shadowTrajectoryLine;
        Material ghostMaterial;

        WorldFoundationRunner runner;
        float nextUiRefresh = 0f;

        int[] cachedHp = new int[] { -1, -1, -1, -1 };
        int[] cachedSt = new int[] { -1, -1, -1, -1 };
        string[] cachedStance = new string[] { "", "", "", "" };
        bool[] cachedControlled = new bool[4];
        bool[] cachedActive = new bool[4];

        static readonly string[] CompanionArchetypes =
        {
            "Tariq (Scout)",
            "Layla (Infiltrator)",
            "Qasim (Scimitar)",
            "Yasmin (Apothecary)"
        };

        void Awake()
        {
            Instance = this;
            runner = UnityEngine.Object.FindAnyObjectByType<WorldFoundationRunner>();
        }

        void Start()
        {
            EnsureSquadUI();
        }

        void OnDisable()
        {
            if (Time.timeScale < 1.0f) Time.timeScale = 1.0f;
            ClearShadowGhost();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Time.timeScale < 1.0f) Time.timeScale = 1.0f;
            if (shadowGhostInstance != null) Destroy(shadowGhostInstance);
        }

        public void EnsureSquadUI()
        {
            if (squadBarPanel != null) return;

            var canvas = VillageEnvironment.EnsureCanvasAndEventSystem();
            if (canvas == null) return;

            var font = CharacterSelectionModal.GetDefaultFont();

            // 1. Squad Roster Bar (Anchored at Top-Left)
            squadBarPanel = new GameObject("TacticalSquadRosterBar", typeof(RectTransform), typeof(Image));
            squadBarPanel.transform.SetParent(canvas.transform, false);
            squadBarRt = squadBarPanel.GetComponent<RectTransform>();
            squadBarRt.anchorMin = new Vector2(0.01f, 0.76f);
            squadBarRt.anchorMax = new Vector2(0.24f, 0.98f);
            squadBarRt.offsetMin = Vector2.zero;
            squadBarRt.offsetMax = Vector2.zero;

            var bg = squadBarPanel.GetComponent<Image>();
            bg.color = new Color(0.04f, 0.08f, 0.12f, 0.92f);

            float cardHeight = 1f / 4f;
            for (int i = 0; i < 4; i++)
            {
                int slotIndex = i;
                var cardGo = new GameObject($"MemberCard_{slotIndex}", typeof(RectTransform), typeof(Image), typeof(Button));
                cardGo.transform.SetParent(squadBarPanel.transform, false);
                var cardRt = cardGo.GetComponent<RectTransform>();
                cardRt.anchorMin = new Vector2(0.03f, 1f - (i + 1) * cardHeight + 0.02f);
                cardRt.anchorMax = new Vector2(0.97f, 1f - i * cardHeight - 0.02f);
                cardRt.offsetMin = Vector2.zero;
                cardRt.offsetMax = Vector2.zero;

                var cardBg = cardGo.GetComponent<Image>();
                cardBg.color = new Color(0.08f, 0.14f, 0.20f, 0.90f);
                var cardBtn = cardGo.GetComponent<Button>();

                var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
                textGo.transform.SetParent(cardGo.transform, false);
                var textRt = textGo.GetComponent<RectTransform>();
                textRt.anchorMin = Vector2.zero;
                textRt.anchorMax = Vector2.one;
                textRt.offsetMin = new Vector2(8, 0);
                textRt.offsetMax = new Vector2(-8, 0);

                var txt = textGo.GetComponent<Text>();
                txt.font = font;
                txt.fontSize = 12;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleLeft;
                txt.color = Color.white;
                txt.text = $"[F{slotIndex + 1}] {CompanionArchetypes[slotIndex]}";

                cardButtons[i] = cardBtn;
                cardBackgrounds[i] = cardBg;
                cardTexts[i] = txt;
                memberCards[i] = cardGo;

                cardBtn.onClick.AddListener(() =>
                {
                    SwitchToSquadMember(slotIndex);
                });
            }

            // 2. Synchronized Shadow Mode Banner (Top Center)
            shadowBanner = new GameObject("ShadowPlanningBanner", typeof(RectTransform), typeof(Image));
            shadowBanner.transform.SetParent(canvas.transform, false);
            shadowBannerRt = shadowBanner.GetComponent<RectTransform>();
            shadowBannerRt.anchorMin = new Vector2(0.25f, 0.88f);
            shadowBannerRt.anchorMax = new Vector2(0.75f, 0.94f);
            shadowBannerRt.offsetMin = Vector2.zero;
            shadowBannerRt.offsetMax = Vector2.zero;

            var sbBg = shadowBanner.GetComponent<Image>();
            sbBg.color = new Color(0.05f, 0.25f, 0.35f, 0.95f);

            var sbTextGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            sbTextGo.transform.SetParent(shadowBanner.transform, false);
            var sbTextRt = sbTextGo.GetComponent<RectTransform>();
            sbTextRt.anchorMin = Vector2.zero;
            sbTextRt.anchorMax = Vector2.one;
            sbTextRt.offsetMin = Vector2.zero;
            sbTextRt.offsetMax = Vector2.zero;

            shadowBannerText = sbTextGo.GetComponent<Text>();
            shadowBannerText.font = font;
            shadowBannerText.fontSize = 14;
            shadowBannerText.fontStyle = FontStyle.Bold;
            shadowBannerText.alignment = TextAnchor.MiddleCenter;
            shadowBannerText.color = new Color(0.4f, 1f, 0.9f);
            shadowBannerText.text = "★ SHADOW PLANNING MODE / نمط التخطيط المتزامن - [Right Click] Plan | [Enter] Execute | [Z / Esc] Cancel";
            shadowBanner.SetActive(false);
        }

        void Update()
        {
            if (CharacterSelectionModal.IsAnyModalOpen)
            {
                if (squadBarPanel != null && squadBarPanel.activeSelf) squadBarPanel.SetActive(false);
                if (shadowBanner != null && shadowBanner.activeSelf) shadowBanner.SetActive(false);
                return;
            }
            else if (squadBarPanel != null && !squadBarPanel.activeSelf)
            {
                squadBarPanel.SetActive(true);
            }

            if (runner == null) runner = UnityEngine.Object.FindAnyObjectByType<WorldFoundationRunner>();
            if (runner?.Survival == null) return;

            EnsureSquadUI();
            HandleHotkeys();

            if (Time.unscaledTime >= nextUiRefresh)
            {
                nextUiRefresh = Time.unscaledTime + 0.1f; // 10Hz UI refresh with zero allocations
                RefreshSquadUI();
            }
        }

        void HandleHotkeys()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return;

            bool ctrl = k.ctrlKey.isPressed || k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;

            // Direct Squad Switching: [F1..F4], [Tab] cycle, or [Ctrl + 1..4]
            if (k.f1Key.wasPressedThisFrame || (ctrl && k.digit1Key.wasPressedThisFrame)) SwitchToSquadMember(0);
            else if (k.f2Key.wasPressedThisFrame || (ctrl && k.digit2Key.wasPressedThisFrame)) SwitchToSquadMember(1);
            else if (k.f3Key.wasPressedThisFrame || (ctrl && k.digit3Key.wasPressedThisFrame)) SwitchToSquadMember(2);
            else if (k.f4Key.wasPressedThisFrame || (ctrl && k.digit4Key.wasPressedThisFrame)) SwitchToSquadMember(3);
            else if (k.tabKey.wasPressedThisFrame)
            {
                if (runner?.Survival?.Squad != null && runner.Survival.Squad.MemberCount > 1)
                {
                    int cur = runner.Survival.Squad.ActiveControlledSlot;
                    int next = (cur + 1) % runner.Survival.Squad.MemberCount;
                    SwitchToSquadMember(next);
                }
            }

            // Synchronized Shadow Mode: [Z] to toggle, [Enter] to execute, [Escape] to cancel
            if (k.zKey.wasPressedThisFrame)
            {
                bool active = runner.Survival.Squad.ShadowPlanningActive;
                ToggleShadowPlanning(!active);
            }

            if (runner.Survival.Squad.ShadowPlanningActive)
            {
                HandleShadowMousePlanning();

                if (k.enterKey.wasPressedThisFrame)
                {
                    Time.timeScale = 1.0f;
                    bool ok = runner.Survival.ExecuteSynchronizedShadowActions();
                    ClearShadowGhost();
                    if (shadowBanner != null)
                    {
                        shadowBanner.SetActive(true);
                        shadowBannerText.text = ok
                            ? "⚔ EXECUTING SYNCHRONIZED STRIKE! / جارٍ تنفيذ الضربة المتزامنة"
                            : "⚠ SHADOW ACTION ABORTED: COMPROMISED / تم الإلغاء: كشف العدو";
                    }
                }
                else if (k.escapeKey.wasPressedThisFrame)
                {
                    ToggleShadowPlanning(false);
                }
            }
        }

        public void ToggleShadowPlanning(bool enable)
        {
            if (runner?.Survival?.Squad == null) return;
            runner.Survival.ToggleShadowPlanning(enable);
            Time.timeScale = enable ? 0.2f : 1.0f;
            if (shadowBanner != null)
            {
                shadowBanner.SetActive(enable);
                if (enable && shadowBannerText != null)
                {
                    shadowBannerText.text = "★ SHADOW PLANNING MODE / نمط التخطيط المتزامن - [Right Click] Plan | [Enter] Execute | [Z / Esc] Cancel";
                }
            }
            if (!enable)
            {
                ClearShadowGhost();
            }
        }

        void HandleShadowMousePlanning()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return;

            if (m.rightButton.wasPressedThisFrame)
            {
                var cam = Camera.main;
                if (cam == null) return;

                Ray ray = cam.ScreenPointToRay(m.position.ReadValue());
                Vector3 hitPoint = Vector3.zero;
                bool didHit = false;
                SurvivorView targetSurvivor = null;

                if (Physics.Raycast(ray, out RaycastHit hit, 500f))
                {
                    hitPoint = hit.point;
                    didHit = true;
                    targetSurvivor = hit.collider.GetComponentInParent<SurvivorView>();
                }
                else
                {
                    float groundY = SurvivorView.PossessedAvatar != null ? SurvivorView.PossessedAvatar.transform.position.y : 0f;
                    Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
                    if (groundPlane.Raycast(ray, out float enter))
                    {
                        hitPoint = ray.GetPoint(enter);
                        didHit = true;
                    }
                }

                if (didHit)
                {
                    int slot = runner.Survival.Squad.ActiveControlledSlot;
                    if (targetSurvivor != null && targetSurvivor != SurvivorView.PossessedAvatar && targetSurvivor.State != null && targetSurvivor.State.Alive)
                    {
                        runner.Survival.QueueShadowAction(slot, ShadowActionType.Takedown, hitPoint.x, hitPoint.z, TacticalSkillId.SilentTakedown, targetSurvivor.Profile.Traits.Id);
                        CreateOrUpdateShadowGhost(hitPoint, isCombat: true);
                        if (shadowBannerText != null)
                        {
                            shadowBannerText.text = $"★ TARGET LOCKED: {targetSurvivor.Profile.Traits.DisplayName} [Takedown] | [Enter] Execute | [Z / Esc] Cancel";
                        }
                    }
                    else
                    {
                        runner.Survival.QueueShadowAction(slot, ShadowActionType.Move, hitPoint.x, hitPoint.z);
                        CreateOrUpdateShadowGhost(hitPoint, isCombat: false);
                        if (shadowBannerText != null)
                        {
                            shadowBannerText.text = $"★ WAYPOINT SET: ({hitPoint.x:0.0}, {hitPoint.z:0.0}) | [Enter] Execute | [Z / Esc] Cancel";
                        }
                    }
                }
            }
        }

        void CreateOrUpdateShadowGhost(Vector3 pos, bool isCombat)
        {
            if (shadowGhostInstance == null)
            {
                shadowGhostInstance = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shadowGhostInstance.name = "[Holographic_Shadow_Ghost]";
                var col = shadowGhostInstance.GetComponent<Collider>();
                if (col != null) Destroy(col);

                shadowGhostInstance.transform.localScale = new Vector3(0.8f, 1.0f, 0.8f);

                var r = shadowGhostInstance.GetComponent<Renderer>();
                if (r != null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                    ghostMaterial = new Material(shader);
                    if (ghostMaterial.HasProperty("_Surface")) ghostMaterial.SetFloat("_Surface", 1); // Transparent in URP
                    r.material = ghostMaterial;
                }

                shadowTrajectoryLine = shadowGhostInstance.AddComponent<LineRenderer>();
                shadowTrajectoryLine.startWidth = 0.12f;
                shadowTrajectoryLine.endWidth = 0.05f;
                shadowTrajectoryLine.positionCount = 2;
                shadowTrajectoryLine.material = ghostMaterial;
            }

            shadowGhostInstance.SetActive(true);
            pos.y += 1.0f;
            shadowGhostInstance.transform.position = pos;

            Color c = isCombat
                ? new Color(1.0f, 0.25f, 0.15f, 0.65f)
                : new Color(0.15f, 0.85f, 1.0f, 0.55f);

            if (ghostMaterial != null)
            {
                ghostMaterial.color = c;
                if (ghostMaterial.HasProperty("_BaseColor")) ghostMaterial.SetColor("_BaseColor", c);
            }

            if (shadowTrajectoryLine != null)
            {
                shadowTrajectoryLine.startColor = c;
                shadowTrajectoryLine.endColor = c;
                Vector3 origin = SurvivorView.PossessedAvatar != null ? SurvivorView.PossessedAvatar.transform.position + Vector3.up * 0.5f : pos;
                shadowTrajectoryLine.SetPosition(0, origin);
                shadowTrajectoryLine.SetPosition(1, pos);
            }
        }

        void ClearShadowGhost()
        {
            if (shadowGhostInstance != null)
            {
                shadowGhostInstance.SetActive(false);
            }
        }

        public void SwitchToSquadMember(int slotIndex)
        {
            if (runner?.Survival?.Squad == null) return;
            if (slotIndex < 0 || slotIndex >= PlayerSquadState.MaxSquadSize) return;

            if (!runner.Survival.Squad.Members[slotIndex].Active)
            {
                return; // Slot is empty
            }

            runner.Survival.SwitchControlledSquadMember(slotIndex);
            string profileId = runner.Survival.Squad.Members[slotIndex].ProfileId;

            // Possess avatar view
            SurvivorView.PossessAvatar(profileId);

            // Focus and track camera
            var cam = UnityEngine.Object.FindAnyObjectByType<VillageCamera>();
            if (cam != null && SurvivorView.PossessedAvatar != null)
            {
                cam.SetZoom(25f);
                cam.SetFocus(SurvivorView.PossessedAvatar.transform.position);
                cam.SetTrackingTarget(SurvivorView.PossessedAvatar.transform);
            }
        }

        void RefreshSquadUI()
        {
            var squad = runner.Survival.Squad;
            if (squad == null) return;

            int activeSlot = squad.ActiveControlledSlot;

            for (int i = 0; i < 4; i++)
            {
                var member = squad.Members[i];
                if (member.Active)
                {
                    bool isControlled = (i == activeSlot);
                    if (cardBackgrounds[i] != null && isControlled != cachedControlled[i])
                    {
                        cachedControlled[i] = isControlled;
                        cardBackgrounds[i].color = isControlled
                            ? new Color(0.95f, 0.70f, 0.15f, 0.95f) // Active Gold
                            : new Color(0.10f, 0.22f, 0.32f, 0.90f);
                    }

                    int v = member.VillageIndex;
                    int p = member.ResidentIndex;
                    int hp = 100, st = 100;
                    string stance = "STD";
                    if (v >= 0 && v < runner.Survival.Habitats.Count && p >= 0 && p < runner.Survival.Habitats[v].Residents.Length)
                    {
                        var s = runner.Survival.Habitats[v].Residents[p];
                        hp = (int)s.Health;
                        st = (int)s.Stamina;
                        stance = s.Posture == TacticalPosture.Crouch ? "CRH" : (s.Posture == TacticalPosture.Prone ? "PRN" : "STD");
                    }

                    bool dirty = !cachedActive[i] || hp != cachedHp[i] || st != cachedSt[i] || stance != cachedStance[i] || isControlled != cachedControlled[i];
                    if (dirty && cardTexts[i] != null)
                    {
                        cachedActive[i] = true;
                        cachedHp[i] = hp;
                        cachedSt[i] = st;
                        cachedStance[i] = stance;
                        string prefix = isControlled ? "★" : $"[F{i + 1}]";
                        cardTexts[i].text = $"{prefix} {CompanionArchetypes[i]}\nHP {hp} | ST {st} | {stance}";
                        cardTexts[i].color = isControlled ? new Color(0.05f, 0.08f, 0.12f) : Color.white;
                    }
                }
                else
                {
                    if (cachedActive[i] || cardBackgrounds[i] == null)
                    {
                        cachedActive[i] = false;
                        if (cardBackgrounds[i] != null)
                        {
                            cardBackgrounds[i].color = new Color(0.05f, 0.08f, 0.10f, 0.60f);
                        }
                        if (cardTexts[i] != null)
                        {
                            cardTexts[i].text = $"[F{i + 1}] [+ RECRUITABLE / متاح للتجنيد]\n{CompanionArchetypes[i]}";
                            cardTexts[i].color = new Color(0.55f, 0.60f, 0.65f);
                        }
                    }
                }
            }

            if (shadowBanner != null)
            {
                if (squad.ShadowPlanningActive && !shadowBanner.activeSelf)
                {
                    shadowBanner.SetActive(true);
                    shadowBannerText.text = "★ SHADOW PLANNING MODE / نمط التخطيط المتزامن - [Right Click] Plan | [Enter] Execute | [Z / Esc] Cancel";
                }
                else if (!squad.ShadowPlanningActive && !squad.ShadowExecutionActive && shadowBanner.activeSelf)
                {
                    shadowBanner.SetActive(false);
                }
            }
        }
    }
}
