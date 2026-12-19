using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Marks a restricted area (e.g., guard post, alarm bell compound, vault).
    /// Entering while guards can see you triggers hostility (trespassing).
    /// Outside restricted zones, guards ignore innocent players unless Wanted or Curfew is active.
    /// </summary>
    public sealed class RestrictedZone : MonoBehaviour
    {
        public float HalfExtentX = 5.0f;
        public float HalfExtentZ = 5.0f;
        public string ZoneLabel = "Restricted Area";

        public bool ContainsPoint(Vector3 worldPos)
        {
            Vector3 c = transform.position;
            return Mathf.Abs(worldPos.x - c.x) <= HalfExtentX
                && Mathf.Abs(worldPos.z - c.z) <= HalfExtentZ;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterRestricted(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterRestricted(this);
        }
    }
}
