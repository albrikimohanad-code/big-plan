using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Stash point (crate/hay/closet) for DragAndHideBody within 2.0m.
    /// </summary>
    public sealed class HidingSpot : MonoBehaviour
    {
        public float InteractRadius = 2.0f;
        public int Capacity = 2;
        public int OccupiedCount;

        public bool IsFull => OccupiedCount >= Capacity;

        public bool TryStashBody()
        {
            if (IsFull) return false;
            OccupiedCount++;
            return true;
        }

        public bool ReleaseBody()
        {
            if (OccupiedCount <= 0) return false;
            OccupiedCount--;
            return true;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterHidingSpot(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterHidingSpot(this);
        }
    }
}
