using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Marks a crowd blending zone (&gt;= 3 civilians within 3.5m masks Unaware identity).
    /// </summary>
    public sealed class CrowdZone : MonoBehaviour
    {
        public float Radius = 4.5f;
        public int MinCivilians = 3;
        public float CivilianCheckRadius = 3.5f;

        public bool ContainsPoint(Vector3 worldPos)
        {
            return (worldPos - transform.position).sqrMagnitude <= Radius * Radius;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterCrowd(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterCrowd(this);
        }
    }
}
