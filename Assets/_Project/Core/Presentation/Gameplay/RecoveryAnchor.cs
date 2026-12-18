using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Pre-authored recovery destination placed in Whitebox_Village01.unity for defeat evacuation/capture.
    /// </summary>
    public sealed class RecoveryAnchor : MonoBehaviour
    {
        public RecoveryKind Kind = RecoveryKind.SafeHaven;
        public string Label = "Safe Haven";
        public bool IsUnlocked = true;
        public float SpawnYaw;

        public Vector3 SpawnPosition
        {
            get { return transform.position; }
        }

        public Quaternion SpawnRotation
        {
            get { return Quaternion.Euler(0f, SpawnYaw, 0f); }
        }
    }
}
