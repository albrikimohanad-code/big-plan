using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Marks a low-wall or corner cover snap volume.
    /// </summary>
    public sealed class CoverVolume : MonoBehaviour
    {
        public Vector3 HalfExtents = new Vector3(2.2f, 1.2f, 1.0f);

        public bool ContainsPoint(Vector3 worldPos)
        {
            Vector3 local = transform.InverseTransformPoint(worldPos);
            return Mathf.Abs(local.x) <= HalfExtents.x
                && Mathf.Abs(local.y) <= HalfExtents.y
                && Mathf.Abs(local.z) <= HalfExtents.z;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterCover(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterCover(this);
        }
    }
}
