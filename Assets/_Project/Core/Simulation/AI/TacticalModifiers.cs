namespace Core.Simulation
{
    public static class TacticalModifiers
    {
        public static float CooldownMultiplier(float fear, float stress)
        {
            float f = fear > 40f ? fear - 40f : 0f;
            float s = stress > 50f ? stress - 50f : 0f;
            return 1f + 0.005f * f + 0.003f * s;
        }

        public static float NoiseMultiplier(float fear)
        {
            float f = fear > 50f ? fear - 50f : 0f;
            return 1f + 0.006f * f;
        }

        public static bool IsKillLocked(SimWorld w, int actor, int target)
        {
            if (w == null || actor < 0 || target < 0 || actor >= w.CharacterCount || target >= w.CharacterCount)
            {
                return false;
            }

            ref CharacterRecord a = ref w.Characters[actor];
            if (a.Ethics.X >= 0.85f)
            {
                return true;
            }

            int targetId = w.Characters[target].CharacterId;
            int begin = w.EdgeBegin(actor);
            int end = w.EdgeEnd(actor);
            for (int i = begin; i < end; i++)
            {
                ref RelationshipEdge e = ref w.Edges[i];
                if (e.TargetId == targetId &&
                    (e.Type == (byte)RelationType.Kin || e.Type == (byte)RelationType.Friend) &&
                    e.Weight >= 75)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
