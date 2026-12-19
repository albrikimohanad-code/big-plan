namespace Core.Data
{
    public enum ClueAccessPath : byte
    {
        PersonAlive = 0,
        BodyOrHome = 1,
        AllyOrBlackMarket = 2
    }

    public struct ChapterClueDef
    {
        public short ClueId;
        public string Title;
        public string PathAlive;
        public string PathBodyOrHome;
        public string PathAllyOrBlackMarket;

        public bool SatisfiesRuleOfThree()
        {
            return !string.IsNullOrEmpty(PathAlive)
                && !string.IsNullOrEmpty(PathBodyOrHome)
                && !string.IsNullOrEmpty(PathAllyOrBlackMarket);
        }
    }

    public struct StoryChapterDef
    {
        public int ChapterIndex; // 0..5
        public int PrimaryNodeIdx;
        public string Title;
        public string ObjectiveSummary;
        public ChapterClueDef KeystoneClue;
    }

    /// <summary>
    /// Six-chapter campaign scaffold (Phase 5 Batch 3) enforcing the Rule of Three Clues
    /// so no critical plot lead can ever soft-lock if an NPC dies or refuses cooperation.
    /// </summary>
    public static class StoryChapterCatalog
    {
        public const int ChapterCount = 6;

        public static readonly string[] VillageNames = new string[6]
        {
            "Village 1 — Frontier",
            "Village 2 — River Port",
            "Village 3 — Iron Mine",
            "Village 4 — Watch Citadel",
            "Village 5 — Timber Valley",
            "Village 6 — Salt Oasis"
        };

        public static string GetVillageName(int nodeIdx)
        {
            if (nodeIdx >= 0 && nodeIdx < VillageNames.Length)
            {
                return VillageNames[nodeIdx];
            }
            return "Node #" + nodeIdx;
        }

        public static StoryChapterDef GetChapter(int index)
        {
            switch (index)
            {
                case 0:
                    return new StoryChapterDef
                    {
                        ChapterIndex = 0,
                        PrimaryNodeIdx = 0,
                        Title = "Ch.1: First Spark",
                        ObjectiveSummary = "Uncover who leaked the Frontier patrol routes.",
                        KeystoneClue = new ChapterClueDef
                        {
                            ClueId = 101,
                            Title = "Patrol Cipher",
                            PathAlive = "Eavesdrop or befriend the Frontier Watch Captain",
                            PathBodyOrHome = "Search the Captain's Manor ledger",
                            PathAllyOrBlackMarket = "Buy copy from Forge Contact"
                        }
                    };
                case 1:
                    return new StoryChapterDef
                    {
                        ChapterIndex = 1,
                        PrimaryNodeIdx = 1,
                        Title = "Ch.2: River of Whispers",
                        ObjectiveSummary = "Intercept courier rumor traffic at the River Port.",
                        KeystoneClue = new ChapterClueDef
                        {
                            ClueId = 102,
                            Title = "Harbor Manifest",
                            PathAlive = "Pickpocket or question the Dockmaster",
                            PathBodyOrHome = "Search Warehouse crate manifest",
                            PathAllyOrBlackMarket = "Purchase ledger at River Tavern"
                        }
                    };
                case 2:
                    return new StoryChapterDef
                    {
                        ChapterIndex = 2,
                        PrimaryNodeIdx = 2,
                        Title = "Ch.3: Iron Debt",
                        ObjectiveSummary = "Expose the forged supply shipments feeding the Citadel.",
                        KeystoneClue = new ChapterClueDef
                        {
                            ClueId = 103,
                            Title = "Smelter Seal",
                            PathAlive = "Convince the Foreman to reveal the buyer",
                            PathBodyOrHome = "Recover seal from Foreman's office",
                            PathAllyOrBlackMarket = "Trade favor with Miner Union ally"
                        }
                    };
                case 3:
                    return new StoryChapterDef
                    {
                        ChapterIndex = 3,
                        PrimaryNodeIdx = 3,
                        Title = "Ch.4: Glass Ramparts",
                        ObjectiveSummary = "Identify the double agent inside the Watch Citadel.",
                        KeystoneClue = new ChapterClueDef
                        {
                            ClueId = 104,
                            Title = "Coded Dispatch",
                            PathAlive = "Eavesdrop on Citadel Officer briefing",
                            PathBodyOrHome = "Inspect Officer's quarters desk",
                            PathAllyOrBlackMarket = "Obtain cipher from Signal Runner"
                        }
                    };
                case 4:
                    return new StoryChapterDef
                    {
                        ChapterIndex = 4,
                        PrimaryNodeIdx = 4,
                        Title = "Ch.5: Hollow Pines",
                        ObjectiveSummary = "Sever the outer border supply line through Timber Valley.",
                        KeystoneClue = new ChapterClueDef
                        {
                            ClueId = 105,
                            Title = "Caravan Route Map",
                            PathAlive = "Persuade the Lead Ranger",
                            PathBodyOrHome = "Loot map from Ranger outpost",
                            PathAllyOrBlackMarket = "Hire smuggler scout in Valley"
                        }
                    };
                default:
                    return new StoryChapterDef
                    {
                        ChapterIndex = 5,
                        PrimaryNodeIdx = 5,
                        Title = "Ch.6: Salt Horizon",
                        ObjectiveSummary = "Confront the regional syndicate leader at Salt Oasis.",
                        KeystoneClue = new ChapterClueDef
                        {
                            ClueId = 106,
                            Title = "Syndicate Charter",
                            PathAlive = "Expose or confront the Syndicate Envoy",
                            PathBodyOrHome = "Open Envoy vault during night shift",
                            PathAllyOrBlackMarket = "Rally allied village leaders"
                        }
                    };
            }
        }
    }
}
