using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Settings for the online leaderboard (one REST JSON document: GET to read, PUT to replace).
    /// </summary>
    [CreateAssetMenu(menuName = "Space Adventure/Online Config", fileName = "OnlineConfig")]
    public class OnlineConfig : ScriptableObject
    {
        [Tooltip("REST URL of the leaderboard document. Default uses api.restful-api.dev.")]
        public string apiUrl = "https://api.restful-api.dev/objects/ff808181a2289a8e01a2924d460638df";
        public string documentName = "spaceadventure242009-leaderboard";
        public int timeoutSeconds = 8;
        public int maxEntriesShown = 10;
        public int maxEntriesStored = 25;
        public string cacheKey = "nebula_leaderboard_cache";
        [Tooltip("Tick to pretend the device is offline (for demonstrating offline fallback).")]
        public bool simulateOffline;
    }
}
