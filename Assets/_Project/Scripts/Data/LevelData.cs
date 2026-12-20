using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Reusable level configuration. All 10 zones are built at runtime from one of these assets.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Adventure/Level Data", fileName = "LevelData")]
    public class LevelData : ScriptableObject
    {
        [Header("Identity")]
        public int levelNumber = 1;
        public string displayName = "Launch Pad";
        public string tagline = "Learn to fly.";
        public Color themeColor = new Color(0.04f, 0.06f, 0.15f, 1f);
        public int rewardCoins = 50;

        [Header("Layout (reusable generator settings)")]
        public int platformCount = 8;
        public int seed = 1001;

        [Header("Hazards")]
        public bool useAsteroids;
        public float asteroidInterval = 3f;
        public int mineCount;
        public int droneCount;
        public int turretCount;
    }
}
