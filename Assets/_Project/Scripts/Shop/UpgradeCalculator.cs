using System.Collections.Generic;

namespace SpaceAdventure
{
    /// <summary>
    /// Pure calculation: base stats + bought upgrade levels = final player stats.
    /// No Unity scene objects are needed, so this is easy to explain and unit test.
    /// </summary>
    public static class UpgradeCalculator
    {
        public static PlayerStats Compute(SaveData save, GameDatabase db)
        {
            PlayerStats stats = new PlayerStats();
            stats.maxFuel = db.baseStats.maxFuel;
            stats.thrustForce = db.baseStats.thrustForce;
            stats.magnetRadius = db.baseStats.magnetRadius;
            stats.maxHp = db.baseStats.maxHp;

            if (save == null || db == null) return stats;

            List<UpgradeData> upgrades = db.upgrades;
            for (int i = 0; i < upgrades.Count && i < save.upgradeLevels.Length; i++)
            {
                UpgradeData upgrade = upgrades[i];
                if (upgrade == null) continue;
                int level = save.upgradeLevels[i];
                float bonus = upgrade.valuePerLevel * level;

                switch (upgrade.upgradeType)
                {
                    case UpgradeType.FuelCapacity:
                        stats.maxFuel += bonus;
                        break;
                    case UpgradeType.ThrustPower:
                        stats.thrustForce += bonus;
                        break;
                    case UpgradeType.CoinMagnet:
                        stats.magnetRadius += bonus;
                        break;
                    case UpgradeType.Hull:
                        stats.maxHp += (int)bonus;
                        break;
                }
            }
            return stats;
        }
    }
}
