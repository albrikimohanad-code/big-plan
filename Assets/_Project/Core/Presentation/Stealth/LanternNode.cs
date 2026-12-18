using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Toggleable lantern node. Point Light ALWAYS uses LightShadows.None (hard invariant).
    /// Extinguishing turns off the light, activates its linked ShadowVolume, and raises AnomalyFlagged.
    /// </summary>
    public sealed class LanternNode : MonoBehaviour
    {
        public const float DefaultRange = 7.0f;
        public const float ToggleRange = 2.2f;

        public Light PointLight;
        public ShadowVolume ShadowZone;
        public bool IsLit = true;
        public bool AnomalyFlagged;
        public float LightRange = DefaultRange;

        public void ConfigureLightInvariant()
        {
            if (PointLight != null)
            {
                PointLight.type = LightType.Point;
                PointLight.shadows = LightShadows.None;
                PointLight.range = LightRange;
                PointLight.enabled = IsLit;
            }

            if (ShadowZone != null)
            {
                ShadowZone.UseBox = false;
                ShadowZone.Radius = LightRange;
                ShadowZone.IsActive = !IsLit;
            }
        }

        public bool Toggle()
        {
            SetLit(!IsLit);
            return IsLit;
        }

        public void SetLit(bool lit)
        {
            if (IsLit == lit) return;
            IsLit = lit;
            AnomalyFlagged = !lit;
            ConfigureLightInvariant();
        }

        public void ClearAnomaly()
        {
            AnomalyFlagged = false;
        }

        private void Awake()
        {
            if (PointLight == null)
            {
                PointLight = GetComponentInChildren<Light>(true);
            }
            if (ShadowZone == null)
            {
                ShadowZone = GetComponent<ShadowVolume>();
            }
            ConfigureLightInvariant();
        }

        private void OnValidate()
        {
            if (PointLight != null)
            {
                PointLight.type = LightType.Point;
                PointLight.shadows = LightShadows.None;
                PointLight.range = LightRange;
            }
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterLantern(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterLantern(this);
        }
    }
}
