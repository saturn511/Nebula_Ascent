using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpaceAdventure.EditorTools
{
    public static partial class EmergencyBuilder
    {
        private static T CreateOrLoad<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static GameDatabase BuildDataAssets(Dictionary<string, Sprite> sprites)
        {
            // ---------------- Online leaderboard config ----------------
            OnlineConfig online = CreateOrLoad<OnlineConfig>(DataFolder + "/OnlineConfig.asset");
            online.apiUrl = "https://api.restful-api.dev/objects/ff808181a2289a8e01a2924d460638df";
            online.documentName = "spaceadventure242009-leaderboard";
            online.timeoutSeconds = 8;
            online.maxEntriesShown = 10;
            online.maxEntriesStored = 25;
            online.cacheKey = "nebula_leaderboard_cache";
            online.simulateOffline = false;
            EditorUtility.SetDirty(online);

            // ---------------- 4 shop upgrades (ScriptableObjects) ----------------
            List<UpgradeData> upgrades = new List<UpgradeData>();
            upgrades.Add(MakeUpgrade("FuelTank", "fuel", "Fuel Tank",
                "A bigger tank keeps the thrusters burning longer on every climb.",
                "+20 max fuel per level", UpgradeType.FuelCapacity, 5, 30, 20, 20f));
            upgrades.Add(MakeUpgrade("ThrusterNozzle", "thruster", "Thruster Nozzle",
                "Stronger thrust means faster climbs and easier saves.",
                "+2.5 thrust force per level", UpgradeType.ThrustPower, 5, 40, 25, 2.5f));
            upgrades.Add(MakeUpgrade("CoinMagnet", "magnet", "Coin Magnet",
                "Pulls in coins from further away so you can focus on flying.",
                "+0.5 coin pickup radius per level", UpgradeType.CoinMagnet, 5, 30, 20, 0.5f));
            upgrades.Add(MakeUpgrade("HullPlating", "hull", "Hull Plating",
                "Extra hull lets you survive more hits from hazards.",
                "+1 max hull per level", UpgradeType.Hull, 5, 50, 35, 1f));

            // ---------------- 3 jetpack designs (ScriptableObjects) ----------------
            List<JetpackData> jetpacks = new List<JetpackData>();
            jetpacks.Add(MakeJetpack("Scout", "scout", "Scout Mk-I",
                "Standard academy jetpack with a cool cyan glow.",
                sprites["jetpack_scout"], new Color(0.45f, 0.9f, 1f, 1f), JetpackUnlockType.Default, 0, 10));
            jetpacks.Add(MakeJetpack("Comet", "comet", "Comet Mk-II",
                "Swept-wing racer with a fiery orange trail.",
                sprites["jetpack_comet"], new Color(1f, 0.68f, 0.3f, 1f), JetpackUnlockType.Coins, 150, 10));
            jetpacks.Add(MakeJetpack("Void", "void", "Void Mk-III",
                "Prototype orb drive. Reward for clearing Zone 10.",
                sprites["jetpack_void"], new Color(0.8f, 0.52f, 1f, 1f), JetpackUnlockType.LevelComplete, 0, 10));

            // ---------------- 10 zones (reusable LevelData configurations) ----------------
            List<LevelData> levels = new List<LevelData>();
            levels.Add(MakeLevel(1, "Launch Pad", "Learn to fly: no hazards, just coins.",
                new Color(0.035f, 0.05f, 0.14f), 8, 101, 50, false, 3.5f, 0, 0, 0));
            levels.Add(MakeLevel(2, "Debris Field", "Drifting asteroids cross your path.",
                new Color(0.055f, 0.04f, 0.14f), 9, 202, 60, true, 3.4f, 0, 0, 0));
            levels.Add(MakeLevel(3, "Mine Alley", "Pulsing mines guard the platforms.",
                new Color(0.03f, 0.065f, 0.14f), 10, 303, 70, false, 3.5f, 6, 0, 0));
            levels.Add(MakeLevel(4, "Drone Patrol", "Patrol drones chase anything that flies near.",
                new Color(0.07f, 0.04f, 0.12f), 10, 404, 80, false, 3.5f, 0, 3, 0));
            levels.Add(MakeLevel(5, "Sentry Line", "Turrets aim before they fire. Keep moving.",
                new Color(0.04f, 0.06f, 0.13f), 11, 505, 90, false, 3.5f, 0, 0, 3));
            levels.Add(MakeLevel(6, "Asteroid Shower", "Asteroids and mines together.",
                new Color(0.08f, 0.045f, 0.1f), 12, 606, 100, true, 2.3f, 4, 0, 0));
            levels.Add(MakeLevel(7, "Drone Squadron", "A swarm of drones in an asteroid field.",
                new Color(0.045f, 0.03f, 0.12f), 13, 707, 110, true, 3.0f, 0, 4, 0));
            levels.Add(MakeLevel(8, "Crossfire", "Turrets cover a minefield.",
                new Color(0.07f, 0.03f, 0.1f), 14, 808, 120, false, 3.5f, 5, 0, 4));
            levels.Add(MakeLevel(9, "Gauntlet", "Asteroids, drones and turrets.",
                new Color(0.09f, 0.04f, 0.08f), 15, 909, 140, true, 2.8f, 0, 3, 3));
            levels.Add(MakeLevel(10, "The Core", "Every hazard at once. Clear it to earn the Void Mk-III.",
                new Color(0.1f, 0.03f, 0.06f), 17, 1010, 200, true, 2.2f, 6, 4, 4));

            // ---------------- Central database asset ----------------
            GameDatabase database = CreateOrLoad<GameDatabase>(DataFolder + "/GameDatabase.asset");
            database.levels = levels;
            database.upgrades = upgrades;
            database.jetpacks = jetpacks;
            database.onlineConfig = online;
            database.baseStats = new PlayerBaseStats { maxFuel = 100f, thrustForce = 32f, magnetRadius = 0.75f, maxHp = 3 };
            database.starSprite = sprites["star"];
            database.coinPoolSize = 24;
            database.bulletPoolSize = 10;
            database.asteroidPoolSize = 8;
            database.explosionPoolSize = 6;
            EditorUtility.SetDirty(database);
            return database;
        }

        private static UpgradeData MakeUpgrade(string file, string id, string displayName, string description,
            string effectText, UpgradeType type, int maxLevel, int baseCost, int costIncrease, float valuePerLevel)
        {
            UpgradeData upgrade = CreateOrLoad<UpgradeData>(DataFolder + "/Upgrades/" + file + ".asset");
            upgrade.id = id;
            upgrade.displayName = displayName;
            upgrade.description = description;
            upgrade.effectText = effectText;
            upgrade.upgradeType = type;
            upgrade.maxLevel = maxLevel;
            upgrade.baseCost = baseCost;
            upgrade.costIncreasePerLevel = costIncrease;
            upgrade.valuePerLevel = valuePerLevel;
            EditorUtility.SetDirty(upgrade);
            return upgrade;
        }

        private static JetpackData MakeJetpack(string file, string id, string displayName, string description,
            Sprite worldSprite, Color tint, JetpackUnlockType unlockType, int price, int requiredLevel)
        {
            JetpackData jetpack = CreateOrLoad<JetpackData>(DataFolder + "/Jetpacks/" + file + ".asset");
            jetpack.id = id;
            jetpack.displayName = displayName;
            jetpack.description = description;
            jetpack.worldSprite = worldSprite;
            jetpack.tintColor = tint;
            jetpack.unlockType = unlockType;
            jetpack.price = price;
            jetpack.requiredLevelNumber = requiredLevel;
            EditorUtility.SetDirty(jetpack);
            return jetpack;
        }

        private static LevelData MakeLevel(int number, string name, string tagline, Color theme, int platformCount,
            int seed, int rewardCoins, bool useAsteroids, float asteroidInterval, int mines, int drones, int turrets)
        {
            string file = "Level_" + number.ToString("00");
            LevelData level = CreateOrLoad<LevelData>(DataFolder + "/Levels/" + file + ".asset");
            level.levelNumber = number;
            level.displayName = name;
            level.tagline = tagline;
            level.themeColor = theme;
            level.platformCount = platformCount;
            level.seed = seed;
            level.rewardCoins = rewardCoins;
            level.useAsteroids = useAsteroids;
            level.asteroidInterval = asteroidInterval;
            level.mineCount = mines;
            level.droneCount = drones;
            level.turretCount = turrets;
            EditorUtility.SetDirty(level);
            return level;
        }
    }
}
