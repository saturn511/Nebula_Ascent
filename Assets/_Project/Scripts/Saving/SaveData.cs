using System;
using System.Collections.Generic;

namespace SpaceAdventure
{
    [Serializable]
    public class PendingScore
    {
        public string playerName;
        public int score;
    }

    /// <summary>
    /// Everything that is saved. Serialized to JSON and stored in PlayerPrefs by SaveSystem.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int coins;
        public int unlockedLevelCount = 1;
        // Highest zone number that has actually been cleared (1-10). Used for zone-clear rewards.
        public int highestClearedLevel;
        public int[] upgradeLevels = new int[4];
        public List<string> unlockedJetpacks = new List<string> { "scout" };
        public string selectedJetpackId = "scout";
        public int[] bestScores = new int[10];
        public string playerName = "Cadet";
        public int totalRuns;
        public List<PendingScore> pendingScores = new List<PendingScore>();

        /// <summary>Guarantees sensible values even if the save is old or partly corrupted.</summary>
        public void Sanitize()
        {
            if (coins < 0) coins = 0;
            if (unlockedLevelCount < 1) unlockedLevelCount = 1;
            if (unlockedLevelCount > 10) unlockedLevelCount = 10;
            if (highestClearedLevel < 0) highestClearedLevel = 0;
            if (highestClearedLevel > 10) highestClearedLevel = 10;
            if (upgradeLevels == null) upgradeLevels = new int[4];
            if (upgradeLevels.Length != 4) Array.Resize(ref upgradeLevels, 4);
            if (bestScores == null) bestScores = new int[10];
            if (bestScores.Length != 10) Array.Resize(ref bestScores, 10);
            if (unlockedJetpacks == null) unlockedJetpacks = new List<string>();
            if (!unlockedJetpacks.Contains("scout")) unlockedJetpacks.Add("scout");
            if (string.IsNullOrEmpty(selectedJetpackId)) selectedJetpackId = "scout";
            if (string.IsNullOrEmpty(playerName)) playerName = "Cadet";
            if (pendingScores == null) pendingScores = new List<PendingScore>();
            if (totalRuns < 0) totalRuns = 0;
        }
    }
}
