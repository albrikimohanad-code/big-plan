using Core.Data;
using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Prewarms 3 reusable LineRenderers for deterministic Green / Yellow / Red tactical preview lines.
    /// Zero runtime Instantiate/Destroy, zero MaterialPropertyBlock, zero new Material.
    /// </summary>
    public sealed class TacticalPreviewRenderer : MonoBehaviour
    {
        public const int LineCount = 3;
        private const float LineYOffset = 0.25f;
        private const float LineWidth = 0.14f;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public GreyboxMaterialPalette Palette;

        private readonly LineRenderer[] _lines = new LineRenderer[LineCount];
        private readonly OrderStatus[] _statuses = new OrderStatus[LineCount];
        private bool _initialized;

        public int PrewarmedLineCount
        {
            get { return _initialized ? LineCount : 0; }
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Palette == null && Bridge != null) Palette = Bridge.MaterialPalette;

            EnsureLines();
            ClearAll();
        }

        public void EnsureLines()
        {
            if (_initialized) return;

            for (int i = 0; i < LineCount; i++)
            {
                string childName = i == 0 ? "PreviewLine_0" : (i == 1 ? "PreviewLine_1" : "PreviewLine_2");
                Transform existing = transform.Find(childName);
                GameObject go;
                if (existing != null)
                {
                    go = existing.gameObject;
                }
                else
                {
                    go = new GameObject(childName);
                    go.transform.SetParent(transform, false);
                }

                LineRenderer lr = go.GetComponent<LineRenderer>();
                if (lr == null) lr = go.AddComponent<LineRenderer>();

                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.startWidth = LineWidth;
                lr.endWidth = LineWidth;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.numCapVertices = 2;
                if (lr.sharedMaterial == null && Palette != null && Palette.PreviewGreen != null)
                {
                    lr.sharedMaterial = Palette.PreviewGreen;
                }
                lr.enabled = false;

                _lines[i] = lr;
                _statuses[i] = OrderStatus.GreenGuaranteed;
            }

            _initialized = true;
        }

        public void SetOrderLine(int slotIndex, bool visible, Vector3 startPos, Vector3 endPos, OrderStatus status)
        {
            if (!_initialized) EnsureLines();
            if (slotIndex < 0 || slotIndex >= LineCount) return;

            LineRenderer lr = _lines[slotIndex];
            if (lr == null) return;

            lr.enabled = visible;
            if (!visible) return;

            Vector3 a = new Vector3(startPos.x, startPos.y + LineYOffset, startPos.z);
            Vector3 b = new Vector3(endPos.x, endPos.y + LineYOffset, endPos.z);
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);

            _statuses[slotIndex] = status;

            if (Palette == null && Bridge != null)
            {
                Palette = Bridge.MaterialPalette;
            }

            Material mat = ResolveMaterial(status);
            if (mat != null && lr.sharedMaterial != mat)
            {
                lr.sharedMaterial = mat;
            }

            Color col = ResolveColor(status);
            lr.startColor = col;
            lr.endColor = col;
        }

        public void ClearLine(int slotIndex)
        {
            if (!_initialized || slotIndex < 0 || slotIndex >= LineCount) return;
            if (_lines[slotIndex] != null)
            {
                _lines[slotIndex].enabled = false;
            }
        }

        public void ClearAll()
        {
            if (!_initialized) return;
            for (int i = 0; i < LineCount; i++)
            {
                if (_lines[i] != null)
                {
                    _lines[i].enabled = false;
                }
            }
        }

        public LineRenderer GetLineRenderer(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= LineCount) return null;
            return _lines[slotIndex];
        }

        public OrderStatus GetLineStatus(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= LineCount) return OrderStatus.RedLocked;
            return _statuses[slotIndex];
        }

        private Material ResolveMaterial(OrderStatus status)
        {
            if (Palette == null) return null;
            switch (status)
            {
                case OrderStatus.GreenGuaranteed:
                    return Palette.PreviewGreen;
                case OrderStatus.YellowModified:
                    return Palette.PreviewYellow;
                default:
                    return Palette.PreviewRed;
            }
        }

        private static Color ResolveColor(OrderStatus status)
        {
            switch (status)
            {
                case OrderStatus.GreenGuaranteed:
                    return new Color(0.18f, 0.90f, 0.36f, 0.95f);
                case OrderStatus.YellowModified:
                    return new Color(0.98f, 0.80f, 0.16f, 0.95f);
                default:
                    return new Color(0.96f, 0.22f, 0.22f, 0.95f);
            }
        }
    }
}
