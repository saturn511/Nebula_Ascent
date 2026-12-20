using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// All shop rules in one place: buying upgrades, unlocking/equipping jetpacks, adding coins.
    /// Every change is saved immediately through SaveSystem.
    /// </summary>
    public static class ShopService
    {
        public static void AddCoins(int amount)
        {
            SaveData save = SaveSystem.EnsureLoaded();
            save.coins += amount;
            if (save.coins < 0) save.coins = 0;
            SaveSystem.Save();
        }

        public static int GetUpgradeLevel(int upgradeIndex)
        {
            SaveData save = SaveSystem.EnsureLoaded();
            if (upgradeIndex < 0 || upgradeIndex >= save.upgradeLevels.Length) return 0;
            return save.upgradeLevels[upgradeIndex];
        }

        public static bool TryBuyUpgrade(int upgradeIndex, GameDatabase db, out string message)
        {
            SaveData save = SaveSystem.EnsureLoaded();
            if (upgradeIndex < 0 || upgradeIndex >= db.upgrades.Count)
            {
                message = "Unknown upgrade.";
                return false;
            }

            UpgradeData upgrade = db.upgrades[upgradeIndex];
            int level = save.upgradeLevels[upgradeIndex];

            if (level >= upgrade.maxLevel)
            {
                message = upgrade.displayName + " is already at max level.";
                return false;
            }

            int cost = upgrade.GetCost(level);
            if (save.coins < cost)
            {
                message = "Not enough coins. You need " + (cost - save.coins) + " more.";
                return false;
            }

            save.coins -= cost;
            save.upgradeLevels[upgradeIndex] = level + 1;
            SaveSystem.Save();
            message = upgrade.displayName + " upgraded to level " + (level + 1) + "!";
            return true;
        }

        public static bool IsJetpackUnlocked(JetpackData jetpack, SaveData save, GameDatabase db)
        {
            if (jetpack == null) return false;
            if (jetpack.unlockType == JetpackUnlockType.Default) return true;
            if (save.unlockedJetpacks.Contains(jetpack.id)) return true;

            // Unlocking the last zone is NOT the same as clearing it: only a saved clear of the
            // required zone number earns this reward jetpack.
            if (jetpack.unlockType == JetpackUnlockType.LevelComplete &&
                db != null && jetpack.requiredLevelNumber >= 1 &&
                jetpack.requiredLevelNumber <= db.levels.Count &&
                save.highestClearedLevel >= jetpack.requiredLevelNumber)
            {
                return true;
            }
            return false;
        }

        public static bool TryUnlockJetpack(JetpackData jetpack, GameDatabase db, out string message)
        {
            SaveData save = SaveSystem.EnsureLoaded();
            if (IsJetpackUnlocked(jetpack, save, db))
            {
                message = jetpack.displayName + " is already unlocked.";
                return false;
            }

            if (jetpack.unlockType == JetpackUnlockType.Coins)
            {
                if (save.coins < jetpack.price)
                {
                    message = "Not enough coins. You need " + (jetpack.price - save.coins) + " more.";
                    return false;
                }
                save.coins -= jetpack.price;
                save.unlockedJetpacks.Add(jetpack.id);
                SaveSystem.Save();
                message = jetpack.displayName + " unlocked!";
                return true;
            }

            if (jetpack.unlockType == JetpackUnlockType.LevelComplete)
            {
                if (save.highestClearedLevel < jetpack.requiredLevelNumber)
                {
                    message = "Clear Zone " + jetpack.requiredLevelNumber + " to unlock this jetpack.";
                    return false;
                }
                save.unlockedJetpacks.Add(jetpack.id);
                SaveSystem.Save();
                message = jetpack.displayName + " unlocked!";
                return true;
            }

            message = "This jetpack cannot be unlocked here.";
            return false;
        }

        public static bool EquipJetpack(JetpackData jetpack, GameDatabase db)
        {
            SaveData save = SaveSystem.EnsureLoaded();
            if (!IsJetpackUnlocked(jetpack, save, db)) return false;
            if (!save.unlockedJetpacks.Contains(jetpack.id)) save.unlockedJetpacks.Add(jetpack.id);
            save.selectedJetpackId = jetpack.id;
            SaveSystem.Save();
            return true;
        }

        public static JetpackData GetSelectedJetpack(GameDatabase db)
        {
            SaveData save = SaveSystem.EnsureLoaded();
            for (int i = 0; i < db.jetpacks.Count; i++)
            {
                if (db.jetpacks[i] != null && db.jetpacks[i].id == save.selectedJetpackId)
                    return db.jetpacks[i];
            }
            return db.jetpacks.Count > 0 ? db.jetpacks[0] : null;
        }
    }
}
