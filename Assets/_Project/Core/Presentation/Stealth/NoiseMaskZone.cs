using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Marks a zone (Forge, Bell Tower, Storm) that halves sound radius (MaskFactor = 0.5f).
    /// </summary>
    public sealed class NoiseMaskZone : MonoBehaviour
    {
        public string ZoneLabel = "Forge";
        public float Radius = 7.0f;
        [Range(0.1f, 1.0f)] public float MaskFactor = 0.5f;
        public bool IsActive = true;

        public bool ContainsPoint(Vector3 worldPos)
        {
            return (worldPos - transform.position).sqrMagnitude <= Radius * Radius;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterNoiseMask(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterNoiseMask(this);
        }
    }
}
