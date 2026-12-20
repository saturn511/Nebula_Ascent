using UnityEngine;

namespace SpaceAdventure
{
    public enum UpgradeType
    {
        FuelCapacity,
        ThrustPower,
        CoinMagnet,
        Hull
    }

    /// <summary>
    /// One ScriptableObject asset per shop upgrade. Holds data only, no game logic.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Adventure/Upgrade Data", fileName = "UpgradeData")]
    public class UpgradeData : ScriptableObject
    {
        public string id = "upgrade";
        public string displayName = "Upgrade";
        [TextArea] public string description = "";
        public string effectText = "";
        public UpgradeType upgradeType = UpgradeType.FuelCapacity;

        [Header("Cost and scaling")]
        public int maxLevel = 5;
        public int baseCost = 30;
        public int costIncreasePerLevel = 25;
        public float valuePerLevel = 1f;

        public int GetCost(int currentLevel)
        {
            return baseCost + costIncreasePerLevel * currentLevel;
        }
    }
}
