using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation
{
    /// <summary>
    /// Single shared Screen-Space contextual prompt badge projected over the nearest
    /// valid F-key interactable (lantern, body, hiding spot, guard, speaker, dying ally).
    /// Zero per-object Canvases, zero Instantiate/Destroy after setup, zero per-frame GC.
    /// </summary>
    public sealed class ContextualInteractPrompt : MonoBehaviour
    {
        private const float WorldYOffset = 2.15f;

        private static readonly Color ValidBgColor = new Color(0.06f, 0.09f, 0.14f, 0.88f);
        private static readonly Color BlockedBgColor = new Color(0.36f, 0.10f, 0.10f, 0.90f);
        private static readonly Color ValidTextColor = new Color(0.95f, 0.92f, 0.72f, 1f);
        private static readonly Color BlockedTextColor = new Color(1.0f, 0.78f, 0.78f, 1f);

        public UniversalActionExecutor ActionExecutor;
        public PartyController Party;
        public InputRouter Input;
        public Camera MainCam;

        private RectTransform _canvasRect;
        private RectTransform _badgeRect;
        private Image _badgeBg;
        private Text _badgeText;
        private string _lastLabel;
        private bool _lastBlocked;
        private bool _visible;

        public bool IsVisible => _visible;
        public string CurrentLabel => _lastLabel;

        public void Initialize(Canvas parentCanvas, UniversalActionExecutor executor, PartyController party, InputRouter input)
        {
            ActionExecutor = executor;
            Party = party;
            Input = input;
            if (MainCam == null) MainCam = Camera.main;

            if (parentCanvas == null || _badgeRect != null) return;
            _canvasRect = parentCanvas.GetComponent<RectTransform>();

            GameObject go = new GameObject("ContextualPromptBadge");
            go.transform.SetParent(parentCanvas.transform, false);
            _badgeBg = go.AddComponent<Image>();
            _badgeBg.color = ValidBgColor;
            _badgeBg.raycastTarget = false;

            _badgeRect = go.GetComponent<RectTransform>();
            _badgeRect.anchorMin = new Vector2(0.5f, 0.5f);
            _badgeRect.anchorMax = new Vector2(0.5f, 0.5f);
            _badgeRect.pivot = new Vector2(0.5f, 0f);
            _badgeRect.sizeDelta = new Vector2(150f, 28f);

            GameObject txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            _badgeText = txtGo.AddComponent<Text>();
            _badgeText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _badgeText.fontSize = 13;
            _badgeText.fontStyle = FontStyle.Bold;
            _badgeText.color = ValidTextColor;
            _badgeText.alignment = TextAnchor.MiddleCenter;
            _badgeText.raycastTarget = false;

            RectTransform trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(6f, 2f);
            trt.offsetMax = new Vector2(-6f, -2f);

            go.SetActive(false);
            _visible = false;
        }

        private void LateUpdate()
        {
            if (_badgeRect == null || ActionExecutor == null || _canvasRect == null)
            {
                return;
            }

            if (Input != null && Input.Mode != InputMode.GameplayDirect)
            {
                SetVisible(false);
                return;
            }

            if (MainCam == null) MainCam = Camera.main;
            if (MainCam == null)
            {
                SetVisible(false);
                return;
            }

            CharacterViewRig actor = Party != null ? Party.ActiveRig : null;
            if (!ActionExecutor.TryResolveContextualTarget(actor, out ContextualPromptTarget target))
            {
                SetVisible(false);
                return;
            }

            Vector3 screenPos = MainCam.WorldToScreenPoint(target.WorldPos + Vector3.up * WorldYOffset);
            if (screenPos.z <= 0f)
            {
                SetVisible(false);
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPos, null, out Vector2 localPt))
            {
                _badgeRect.anchoredPosition = localPt;
            }

            if (target.Label != _lastLabel || target.Blocked != _lastBlocked)
            {
                _lastLabel = target.Label;
                _lastBlocked = target.Blocked;
                _badgeText.text = target.Label;
                _badgeBg.color = target.Blocked ? BlockedBgColor : ValidBgColor;
                _badgeText.color = target.Blocked ? BlockedTextColor : ValidTextColor;
            }

            SetVisible(true);
        }

        private void SetVisible(bool show)
        {
            if (_visible == show) return;
            _visible = show;
            if (_badgeRect != null)
            {
                _badgeRect.gameObject.SetActive(show);
            }
        }
    }
}
