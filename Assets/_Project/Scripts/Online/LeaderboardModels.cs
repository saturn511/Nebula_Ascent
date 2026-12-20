using System;
using System.Collections.Generic;

namespace SpaceAdventure
{
    [Serializable]
    public class ScoreEntry
    {
        public string name;
        public int score;
    }

    [Serializable]
    public class LeaderboardPayload
    {
        public List<ScoreEntry> scores = new List<ScoreEntry>();
    }

    /// <summary>Shape of the JSON document stored by the online leaderboard.</summary>
    [Serializable]
    public class LeaderboardDocument
    {
        public string name;
        public LeaderboardPayload data = new LeaderboardPayload();
    }

    /// <summary>Result of an online call, including whether cached data was used or a score was queued.</summary>
    public class OnlineResult
    {
        public bool success;
        public bool fromCache;
        public bool queued;
        public string message = "";
        public List<ScoreEntry> entries = new List<ScoreEntry>();
    }
}
