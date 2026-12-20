namespace SpaceAdventure
{
    /// <summary>
    /// Small static bag for values passed between scenes (Unity scenes cannot pass parameters directly).
    /// </summary>
    public static class GameSession
    {
        public static int SelectedLevelIndex = 0;
        public static bool OpenLevelSelectOnLoad = false;
        public static bool LastRunWon = false;
        public static int LastEarnedCoins = 0;
        public static int LastScore = 0;
    }
}
