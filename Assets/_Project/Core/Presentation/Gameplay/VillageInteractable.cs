using UnityEngine;

namespace Core.Presentation
{
    public enum VillageInteractableKind : byte
    {
        ClueChest = 0,
        PoisonWell = 1,
        HidingLocker = 2,
        TraitorEvidence = 3,
        CapturedAllyCell = 4
    }

    /// <summary>
    /// Static fixed-capacity registry for interactive greybox props (zero GC, zero FindAnyObjectByType).
    /// </summary>
    public static class VillageInteractableRegistry
    {
        public const int MaxInteractables = 32;
        public static readonly VillageInteractable[] Items = new VillageInteractable[MaxInteractables];
        public static int ItemCount { get; private set; }

        public static void Register(VillageInteractable item)
        {
            if (item == null || ItemCount >= MaxInteractables) return;
            for (int i = 0; i < ItemCount; i++)
            {
                if (Items[i] == item) return;
            }
            Items[ItemCount++] = item;
        }

        public static void Unregister(VillageInteractable item)
        {
            for (int i = 0; i < ItemCount; i++)
            {
                if (Items[i] == item)
                {
                    Items[i] = Items[--ItemCount];
                    Items[ItemCount] = null;
                    return;
                }
            }
        }

        public static VillageInteractable FindNearest(Vector3 worldPos, float maxDist, bool requireUsable)
        {
            float bestSq = maxDist * maxDist;
            VillageInteractable best = null;
            for (int i = 0; i < ItemCount; i++)
            {
                VillageInteractable item = Items[i];
                if (item == null || !item.isActiveAndEnabled) continue;
                if (requireUsable && item.IsConsumed && item.Kind != VillageInteractableKind.HidingLocker) continue;
                Vector3 d = item.transform.position - worldPos;
                d.y = 0f;
                float dSq = d.sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = item;
                }
            }
            return best;
        }

        public static VillageInteractable FindByKind(VillageInteractableKind kind)
        {
            for (int i = 0; i < ItemCount; i++)
            {
                VillageInteractable item = Items[i];
                if (item != null && item.Kind == kind)
                {
                    return item;
                }
            }
            return null;
        }
    }

    /// <summary>
    /// Interactive world prop backing core GDD loops: Clue Chest (Rule-of-3), Poison Well (Layer-2 tool),
    /// Hiding Locker (player stealth hide), Traitor Evidence (Compromised discovery), and Captured Ally Cell (rescue).
    /// </summary>
    public sealed class VillageInteractable : MonoBehaviour
    {
        public const float DefaultInteractRange = 3.2f;

        public VillageInteractableKind Kind = VillageInteractableKind.ClueChest;
        public string Label = "Interactable";
        public int LinkedCharIdx = -1;
        public bool IsConsumed;

        private void OnEnable()
        {
            VillageInteractableRegistry.Register(this);
        }

        private void OnDisable()
        {
            VillageInteractableRegistry.Unregister(this);
        }

        public string GetPromptLabel()
        {
            switch (Kind)
            {
                case VillageInteractableKind.ClueChest:
                    return IsConsumed ? "Chest Empty" : "[F] Open Clue Chest (+20g)";
                case VillageInteractableKind.PoisonWell:
                    return IsConsumed ? "Supply Poisoned" : "[F] Poison Supply (-1 Sup)";
                case VillageInteractableKind.HidingLocker:
                    return "[F] Hide Inside";
                case VillageInteractableKind.TraitorEvidence:
                    return IsConsumed ? "Evidence Taken" : "[F] Collect Traitor Evidence";
                case VillageInteractableKind.CapturedAllyCell:
                    return IsConsumed ? "Cell Empty" : "[F] Rescue Captured Ally";
                default:
                    return "[F] " + Label;
            }
        }
    }
}
