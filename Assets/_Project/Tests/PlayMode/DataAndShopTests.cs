using NUnit.Framework;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor.Animations;
#endif

namespace SpaceAdventure.Tests
{
    /// <summary>Checks the generated data assets, animator and save system (no scene needed).</summary>
    public class DataAndShopTests : PlayModeTestBase
    {
        [Test]
        public void Database_Has10Levels_4Upgrades_3Jetpacks_AndAllPrefabs()
        {
            GameDatabase db = Db;
            Assert.AreEqual(10, db.levels.Count, "Expected 10 zone configurations");
            Assert.AreEqual(4, db.upgrades.Count, "Expected 4 shop upgrades");
            Assert.AreEqual(3, db.jetpacks.Count, "Expected 3 jetpack designs");
            Assert.IsNotNull(db.onlineConfig);
            Assert.IsFalse(string.IsNullOrEmpty(db.onlineConfig.apiUrl));

            for (int i = 0; i < db.levels.Count; i++)
            {
                Assert.IsNotNull(db.levels[i], "Level " + i + " is null");
                Assert.AreEqual(i + 1, db.levels[i].levelNumber);
                Assert.IsFalse(string.IsNullOrEmpty(db.levels[i].displayName));
                Assert.Greater(db.levels[i].platformCount, 0);
            }

            foreach (UpgradeData upgrade in db.upgrades)
            {
                Assert.IsNotNull(upgrade);
                Assert.GreaterOrEqual(upgrade.maxLevel, 1);
                Assert.Greater(upgrade.valuePerLevel, 0f);
            }

            foreach (JetpackData jetpack in db.jetpacks)
            {
                Assert.IsNotNull(jetpack);
                Assert.IsNotNull(jetpack.worldSprite, jetpack.name + " has no sprite");
                Assert.IsFalse(string.IsNullOrEmpty(jetpack.id));
            }

            Assert.IsNotNull(db.playerPrefab);
            Assert.IsNotNull(db.platformPrefab);
            Assert.IsNotNull(db.beaconPrefab);
            Assert.IsNotNull(db.coinPrefab);
            Assert.IsNotNull(db.minePrefab);
            Assert.IsNotNull(db.dronePrefab);
            Assert.IsNotNull(db.turretPrefab);
            Assert.IsNotNull(db.asteroidPrefab);
            Assert.IsNotNull(db.bulletPrefab);
            Assert.IsNotNull(db.explosionPrefab);
            Assert.IsNotNull(db.starSprite);
        }

        [Test]
        public void PlayerPrefab_HasAnimatorWithAtLeastThreeStates_AndRigidbody2D()
        {
            GameObject player = Db.playerPrefab;
            Animator animator = player.GetComponent<Animator>();
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(animator, "Player needs an Animator");
            Assert.IsNotNull(body, "Player needs a Rigidbody2D");
            Assert.AreEqual(RigidbodyType2D.Dynamic, body.bodyType);
            Assert.IsTrue(body.freezeRotation);
            Assert.IsNotNull(player.GetComponent<PlayerController>());
            Assert.IsNotNull(player.GetComponent<PlayerInputReader>());
            Assert.IsNotNull(player.GetComponent<PlayerHealth>());

            Assert.IsNotNull(animator.runtimeAnimatorController, "Player Animator needs an AnimatorController");
            Assert.GreaterOrEqual(animator.runtimeAnimatorController.animationClips.Length, 3, "Animator must use at least 3 clips");

#if UNITY_EDITOR
            AnimatorController controller = animator.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(controller, "Player Animator needs an AnimatorController");
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            Assert.GreaterOrEqual(machine.states.Length, 3, "Animator must have at least 3 states");

            bool hasIdle = false, hasThrust = false, hasFall = false, hasHurt = false;
            foreach (ChildAnimatorState child in machine.states)
            {
                string stateName = child.state.name;
                if (stateName == "Idle") hasIdle = true;
                if (stateName == "Thrust") hasThrust = true;
                if (stateName == "Fall") hasFall = true;
                if (stateName == "Hurt") hasHurt = true;
                Assert.IsNotNull(child.state.motion, "State " + stateName + " has no animation clip");
            }
            Assert.IsTrue(hasIdle && hasThrust && hasFall && hasHurt, "Animator should contain Idle, Thrust, Fall and Hurt");

            bool hasGrounded = false, hasThrusting = false, hasHurtTrigger = false;
            foreach (AnimatorControllerParameter parameter in controller.parameters)
            {
                if (parameter.name == "IsGrounded") hasGrounded = true;
                if (parameter.name == "IsThrusting") hasThrusting = true;
                if (parameter.name == "Hurt") hasHurtTrigger = true;
            }
            Assert.IsTrue(hasGrounded && hasThrusting && hasHurtTrigger, "Animator parameters are missing");
#endif
        }

        [Test]
        public void SaveSystem_SavesAndLoadsAllProgress()
        {
            SaveSystem.ResetAll();
            SaveData save = SaveSystem.Current;
            save.coins = 321;
            save.unlockedLevelCount = 4;
            save.highestClearedLevel = 3;
            save.upgradeLevels[0] = 2;
            save.upgradeLevels[3] = 1;
            save.unlockedJetpacks.Add("comet");
            save.selectedJetpackId = "comet";
            save.bestScores[2] = 987;
            save.playerName = "VivaPilot";
            save.totalRuns = 7;
            save.pendingScores.Add(new PendingScore { playerName = "VivaPilot", score = 555 });
            SaveSystem.Save();

            SaveData loaded = SaveSystem.Load();

            Assert.AreEqual(321, loaded.coins);
            Assert.AreEqual(4, loaded.unlockedLevelCount);
            Assert.AreEqual(3, loaded.highestClearedLevel, "Highest cleared zone must survive a save/load round trip");
            Assert.AreEqual(2, loaded.upgradeLevels[0]);
            Assert.AreEqual(1, loaded.upgradeLevels[3]);
            Assert.IsTrue(loaded.unlockedJetpacks.Contains("comet"));
            Assert.AreEqual("comet", loaded.selectedJetpackId);
            Assert.AreEqual(987, loaded.bestScores[2]);
            Assert.AreEqual("VivaPilot", loaded.playerName);
            Assert.AreEqual(7, loaded.totalRuns);
            Assert.AreEqual(1, loaded.pendingScores.Count);
            Assert.AreEqual(555, loaded.pendingScores[0].score);
        }

        [Test]
        public void SaveData_Sanitize_FixesMissingArrays()
        {
            SaveData broken = new SaveData();
            broken.upgradeLevels = null;
            broken.bestScores = null;
            broken.unlockedJetpacks = null;
            broken.pendingScores = null;
            broken.unlockedLevelCount = 99;
            broken.highestClearedLevel = -3;
            broken.coins = -5;
            broken.playerName = "";

            broken.Sanitize();

            Assert.AreEqual(4, broken.upgradeLevels.Length);
            Assert.AreEqual(10, broken.bestScores.Length);
            Assert.IsTrue(broken.unlockedJetpacks.Contains("scout"));
            Assert.IsNotNull(broken.pendingScores);
            Assert.AreEqual(10, broken.unlockedLevelCount);
            Assert.AreEqual(0, broken.highestClearedLevel, "Negative highestClearedLevel must be clamped to 0");
            broken.highestClearedLevel = 99;
            broken.Sanitize();
            Assert.AreEqual(10, broken.highestClearedLevel, "highestClearedLevel must be clamped to the zone count");
            Assert.AreEqual(0, broken.coins);
            Assert.AreEqual("Cadet", broken.playerName);
        }

        [Test]
        public void Upgrades_CostCoins_DeductCorrectly_AndRaiseStats()
        {
            GameDatabase db = Db;
            SaveData save = SaveSystem.Current;
            save.coins = 1000;
            SaveSystem.Save();

            PlayerStats before = UpgradeCalculator.Compute(save, db);

            string message;
            Assert.IsTrue(ShopService.TryBuyUpgrade(0, db, out message), message); // Fuel Tank, cost 30
            Assert.AreEqual(970, save.coins);
            Assert.AreEqual(1, save.upgradeLevels[0]);

            Assert.IsTrue(ShopService.TryBuyUpgrade(1, db, out message)); // Thruster, cost 40
            Assert.IsTrue(ShopService.TryBuyUpgrade(2, db, out message)); // Magnet, cost 30
            Assert.IsTrue(ShopService.TryBuyUpgrade(3, db, out message)); // Hull, cost 50
            Assert.AreEqual(1000 - 30 - 40 - 30 - 50, save.coins);

            PlayerStats after = UpgradeCalculator.Compute(save, db);
            Assert.AreEqual(before.maxFuel + 20f, after.maxFuel, 0.001f);
            Assert.AreEqual(before.thrustForce + 2.5f, after.thrustForce, 0.001f);
            Assert.AreEqual(before.magnetRadius + 0.5f, after.magnetRadius, 0.001f);
            Assert.AreEqual(before.maxHp + 1, after.maxHp);
        }

        [Test]
        public void Upgrades_RejectWhenTooPoor_AndCapAtMaxLevel()
        {
            GameDatabase db = Db;
            SaveData save = SaveSystem.Current;
            save.coins = 0;
            SaveSystem.Save();

            string message;
            Assert.IsFalse(ShopService.TryBuyUpgrade(0, db, out message));
            Assert.IsTrue(message.Contains("Not enough coins"), message);
            Assert.AreEqual(0, save.upgradeLevels[0]);

            // Buying 5 levels costs 30+50+70+90+110 = 350 for the Fuel Tank.
            save.coins = 5000;
            SaveSystem.Save();
            for (int i = 0; i < 5; i++)
                Assert.IsTrue(ShopService.TryBuyUpgrade(0, db, out message), message);

            Assert.AreEqual(5, ShopService.GetUpgradeLevel(0));
            int coinsAtMax = save.coins;
            Assert.IsFalse(ShopService.TryBuyUpgrade(0, db, out message), "Level 6 should be rejected");
            Assert.IsTrue(message.Contains("max level"), message);
            Assert.AreEqual(coinsAtMax, save.coins, "A rejected purchase must not take coins");
            Assert.AreEqual(5000 - 350, save.coins);
        }

        [Test]
        public void Jetpacks_ScoutDefault_CometWithCoins_VoidRequiresZone10Clear()
        {
            GameDatabase db = Db;
            SaveData save = SaveSystem.Current;
            JetpackData scout = db.jetpacks[0];
            JetpackData comet = db.jetpacks[1];
            JetpackData voidJetpack = db.jetpacks[2];

            // Scout: default unlocked and equipped.
            Assert.IsTrue(ShopService.IsJetpackUnlocked(scout, save, db));
            Assert.AreEqual("scout", ShopService.GetSelectedJetpack(db).id);

            // Comet: needs 150 coins.
            string message;
            save.coins = 100;
            SaveSystem.Save();
            Assert.IsFalse(ShopService.IsJetpackUnlocked(comet, save, db));
            Assert.IsFalse(ShopService.TryUnlockJetpack(comet, db, out message));
            Assert.IsFalse(ShopService.EquipJetpack(comet, db));

            save.coins = 200;
            SaveSystem.Save();
            Assert.IsTrue(ShopService.TryUnlockJetpack(comet, db, out message), message);
            Assert.AreEqual(50, save.coins, "Comet should cost 150 coins");
            Assert.IsTrue(ShopService.IsJetpackUnlocked(comet, save, db));
            Assert.IsTrue(ShopService.EquipJetpack(comet, db));
            Assert.AreEqual("comet", save.selectedJetpackId);

            // Void: locked until all levels are cleared.
            Assert.IsFalse(ShopService.IsJetpackUnlocked(voidJetpack, save, db));
            Assert.IsFalse(ShopService.TryUnlockJetpack(voidJetpack, db, out message));
            Assert.IsFalse(ShopService.EquipJetpack(voidJetpack, db));
            Assert.AreEqual("comet", save.selectedJetpackId, "Failed Void equip must not change selection");

            // Zone 10 being unlocked (unlockedLevelCount == 10 after clearing Zone 9) is NOT enough:
            // the Void jetpack requires the Zone 10 clear itself.
            save.unlockedLevelCount = 10;
            save.highestClearedLevel = 9;
            SaveSystem.Save();
            Assert.IsFalse(ShopService.IsJetpackUnlocked(voidJetpack, save, db),
                "Clearing Zone 9 unlocks Zone 10, but must not unlock the Zone 10 reward jetpack");
            Assert.IsFalse(ShopService.TryUnlockJetpack(voidJetpack, db, out message));
            Assert.IsTrue(message.Contains("Zone 10"), message);
            Assert.IsFalse(ShopService.EquipJetpack(voidJetpack, db));
            Assert.AreEqual("comet", save.selectedJetpackId, "Failed Void equip must not change selection");

            save.highestClearedLevel = 10;
            SaveSystem.Save();
            Assert.IsTrue(ShopService.IsJetpackUnlocked(voidJetpack, save, db));
            Assert.IsTrue(ShopService.EquipJetpack(voidJetpack, db));
            Assert.AreEqual("void", save.selectedJetpackId);
            Assert.IsTrue(save.unlockedJetpacks.Contains("void"), "Equipping the earned jetpack should record it");
        }
    }
}
