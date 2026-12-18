using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Marks a volume where Far vision cones shrink by 40% (* 0.6f).
    /// </summary>
    public sealed class ShadowVolume : MonoBehaviour
    {
        public float Radius = 4.0f;
        public Vector3 HalfExtents = new Vector3(3.0f, 2.0f, 3.0f);
        public bool UseBox = true;
        public bool IsActive = true;

        public bool ContainsPoint(Vector3 worldPos)
        {
            Vector3 delta = worldPos - transform.position;
            if (UseBox)
            {
                Vector3 local = transform.InverseTransformPoint(worldPos);
                return Mathf.Abs(local.x) <= HalfExtents.x
                    && Mathf.Abs(local.y) <= HalfExtents.y
                    && Mathf.Abs(local.z) <= HalfExtents.z;
            }

            return delta.sqrMagnitude <= Radius * Radius;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterShadow(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterShadow(this);
        }
    }
}
