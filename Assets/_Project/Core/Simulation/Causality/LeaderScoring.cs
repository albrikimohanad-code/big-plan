namespace Core.Simulation
{
    /// <summary>
    /// Single canonical leader/heir scoring helper shared by SimBridge and CampaignGameLoop.
    /// </summary>
    public static class LeaderScoring
    {
        public static float ScoreCandidate(in CharacterRecord ch)
        {
            float bonus = 0f;
            if (ch.Profession == (byte)ProfessionId.Ruler) bonus = 15f;
            else if (ch.Profession == (byte)ProfessionId.Guard) bonus = 10f;
            return ch.CBase + (100f - ch.Fear) * 0.25f + bonus;
        }
    }
}
