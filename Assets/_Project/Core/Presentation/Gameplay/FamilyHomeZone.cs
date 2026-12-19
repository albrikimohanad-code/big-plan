using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Fixed-capacity registry of shared family homes (zero GC, no FindAnyObjectByType).
    /// Civilians are grouped by Core.Simulation RelationType.Kin edges so relatives live together.
    /// </summary>
    public static class FamilyHomeRegistry
    {
        public const int MaxHomes = 16;
        public static readonly FamilyHomeZone[] Homes = new FamilyHomeZone[MaxHomes];
        public static int HomeCount { get; private set; }

        public static void Register(FamilyHomeZone h)
        {
            if (h == null || HomeCount >= MaxHomes) return;
            for (int i = 0; i < HomeCount; i++) if (Homes[i] == h) return;
            Homes[HomeCount++] = h;
        }

        public static void Unregister(FamilyHomeZone h)
        {
            for (int i = 0; i < HomeCount; i++)
            {
                if (Homes[i] == h)
                {
                    Homes[i] = Homes[--HomeCount];
                    Homes[HomeCount] = null;
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Flat floor-square marker representing a shared family home (one per household/family, not per NPC).
    /// </summary>
    public sealed class FamilyHomeZone : MonoBehaviour
    {
        public int FamilyId;
        public string FamilyLabel = "House";

        private void OnEnable()
        {
            FamilyHomeRegistry.Register(this);
        }

        private void OnDisable()
        {
            FamilyHomeRegistry.Unregister(this);
        }
    }
}
