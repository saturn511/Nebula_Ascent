using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceAdventure.Tests
{
    /// <summary>End-to-end tests that load the real Gameplay scene and play it.</summary>
    public class GameplayTests : PlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Start_AppliesSavedUpgrades_AndSelectedJetpack()
        {
            SaveData save = SaveSystem.Current;
            save.coins = 500;
            save.upgradeLevels[0] = 2; // Fuel Tank: +40 fuel
            save.upgradeLevels[1] = 1; // Thruster: +2.5 force
            save.upgradeLevels[2] = 3; // Magnet: +1.5 radius
            save.upgradeLevels[3] = 2; // Hull: +2 HP
            save.unlockedJetpacks.Add("comet");
            save.selectedJetpackId = "comet";
            SaveSystem.Save();

            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            Assert.IsNotNull(level);
            Assert.AreEqual(RunState.Playing, level.State);
            Assert.IsNotNull(level.Player);

            PlayerController player = level.Player;
            Assert.AreEqual(140f, player.MaxFuel, 0.001f, "Fuel Tank Lv2 should give 140 max fuel");
            Assert.AreEqual(140f, player.Fuel, 0.001f, "Run should start with a full tank");
            Assert.AreEqual(34.5f, player.ThrustForce, 0.001f, "Thruster Lv1 should give 34.5 thrust");

            Assert.AreEqual(5, level.PlayerHealth.MaxHp, "Hull Lv2 should give 5 HP");
            Assert.AreEqual(5, level.PlayerHealth.CurrentHp);

            CircleCollider2D magnet = player.GetComponentInChildren<CircleCollider2D>();
            Assert.IsNotNull(magnet, "Player needs a Magnet child collider");
            Assert.AreEqual(2.25f, magnet.radius, 0.001f, "Magnet Lv3 should give radius 0.75 + 1.5");

            Assert.IsNotNull(level.PlayerJetpack);
            Assert.IsNotNull(level.PlayerJetpack.Current);
            Assert.AreEqual("comet", level.PlayerJetpack.Current.id, "Selected jetpack should be applied in gameplay");
        }

        [UnityTest]
        public IEnumerator Player_Thrust_Rises_DrainsFuel_AndAnimatorMatchesPhysics()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            PlayerController player = level.Player;
            yield return new WaitForSeconds(0.5f); // settle on the start pad

            Assert.IsTrue(player.IsGrounded, "Player should be standing on the start pad");
            Assert.AreEqual("Idle", level.PlayerAnimator.CurrentStateName(), "Animator should idle on the ground");

            float startY = player.transform.position.y;
            float startFuel = player.Fuel;

            level.PlayerInput.debugHoldThrust = true;
            yield return new WaitForSeconds(0.7f);

            Assert.IsTrue(player.IsThrusting, "Thrust should be active while the input is held");
            Assert.Greater(player.transform.position.y, startY + 0.5f, "Thrust should lift the player");
            Assert.Less(player.Fuel, startFuel - 5f, "Fuel should drain while thrusting");
            Assert.AreEqual("Thrust", level.PlayerAnimator.CurrentStateName(), "Animator should show Thrust");

            // Release the thrust button: the player must stop burning fuel and show Fall (or Idle if landed).
            level.PlayerInput.debugHoldThrust = false;
            yield return null;
            yield return null;
            float fuelAtRelease = player.Fuel;
            yield return new WaitForSeconds(0.25f);

            Assert.IsFalse(player.IsThrusting, "Thrust should stop when the input is released");
            Assert.GreaterOrEqual(player.Fuel, fuelAtRelease - 0.01f, "Fuel must not drain while coasting");
            string expected = player.IsGrounded ? "Idle" : "Fall";
            Assert.AreEqual(expected, level.PlayerAnimator.CurrentStateName(),
                "Animator state should follow the physics state (grounded=" + player.IsGrounded + ")");
        }

        [UnityTest]
        public IEnumerator Player_OnPlatform_RefillsFuel()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            PlayerController player = LevelManager.Instance.Player;
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(player.IsGrounded);

            player.Fuel = 10f;
            yield return new WaitForSeconds(0.3f);

            Assert.Greater(player.Fuel, 30f, "Standing on a platform should refill fuel");
            Assert.LessOrEqual(player.Fuel, player.MaxFuel + 0.001f, "Fuel must never exceed the tank size");
        }

        [UnityTest]
        public IEnumerator Player_FallingOffTheLevel_RespawnsAtCheckpoint_AndLosesOneHp()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            PlayerController player = level.Player;
            yield return new WaitForSeconds(0.5f);

            int hpBefore = level.PlayerHealth.CurrentHp;
            player.Teleport(new Vector2(0f, -40f)); // far below the kill plane
            yield return new WaitForSeconds(0.25f);

            Assert.Greater(player.transform.position.y, -5f, "Player should be back on a platform after falling out");
            Assert.AreEqual(hpBefore - 1, level.PlayerHealth.CurrentHp, "Falling out should cost exactly 1 HP");
            Assert.AreEqual(RunState.Playing, level.State, "One fall should not end the run");
        }

        [UnityTest]
        public IEnumerator Player_Death_ShowsDefeatScreen_AndStopsTime()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            PlayerHealth health = level.PlayerHealth;
            Assert.AreEqual(3, health.CurrentHp);

            health.TakeDamage(1, Vector2.zero, true);
            yield return null;
            Assert.AreEqual(2, health.CurrentHp);
            Assert.IsFalse(health.IsDead);
            Assert.AreEqual(RunState.Playing, level.State);

            health.TakeDamage(1, Vector2.zero, true);
            health.TakeDamage(1, Vector2.zero, true);
            yield return null;

            Assert.IsTrue(health.IsDead);
            Assert.AreEqual(RunState.Lost, level.State);
            Assert.AreEqual(0f, Time.timeScale, "Time should freeze on the result screen");
            Assert.IsFalse(GameSession.LastRunWon);
            Assert.AreEqual(1, SaveSystem.Current.totalRuns, "A failed run should be counted");

            GameObject resultPanel = GameObject.Find("ResultPanel");
            Assert.IsNotNull(resultPanel, "Result panel should be visible after defeat");
            Assert.AreEqual("RUN FAILED", GameObject.Find("ResultTitle").GetComponent<Text>().text);
            Assert.IsNull(GameObject.Find("SubmitButton"), "Submit button should be hidden when the run is lost");
            Assert.IsNotNull(GameObject.Find("RetryButton"));
        }

        [UnityTest]
        public IEnumerator GoalBeacon_Win_UnlocksNextZone_RewardsCoins_AndShowsResult()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            int coinsBefore = SaveSystem.Current.coins;
            int reward = level.CurrentLevel.rewardCoins;

            level.Player.Teleport(level.Built.beaconPosition);

            float deadline = Time.realtimeSinceStartup + 3f;
            while (level.State == RunState.Playing && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.AreEqual(RunState.Won, level.State, "Touching the beacon should clear the zone");
            Assert.AreEqual(0f, Time.timeScale, "Time should freeze on the result screen");
            Assert.AreEqual(coinsBefore + reward + level.CoinsCollected * 2, SaveSystem.Current.coins,
                "Win reward should be added to the saved coins");
            Assert.AreEqual(2, SaveSystem.Current.unlockedLevelCount, "Clearing Zone 1 should unlock Zone 2");
            Assert.AreEqual(1, SaveSystem.Current.highestClearedLevel, "Clearing Zone 1 should be recorded as a Zone 1 clear");
            Assert.Greater(SaveSystem.Current.bestScores[0], 0, "Best score for the zone should be stored");
            Assert.AreEqual(1, SaveSystem.Current.totalRuns);
            Assert.IsTrue(GameSession.LastRunWon);
            Assert.AreEqual(Mathf.RoundToInt(level.MaxAltitude) + level.CoinsCollected * 10, GameSession.LastScore);
            Assert.Less(GameSession.LastScore, 100, "Teleporting straight to the beacon should still leave coins uncollected");

            GameObject resultPanel = GameObject.Find("ResultPanel");
            Assert.IsNotNull(resultPanel, "Result panel should be visible after winning");
            Assert.AreEqual("ZONE CLEAR!", GameObject.Find("ResultTitle").GetComponent<Text>().text);
            Assert.IsNotNull(GameObject.Find("SubmitButton"), "Submit Score button should be shown on the win screen");
            Assert.IsNotNull(GameObject.Find("NextButton"), "Next Zone button should be shown when another zone exists");
            Assert.IsNotNull(GameObject.Find("RetryButton"));
            Assert.IsNotNull(GameObject.Find("LevelSelectButton"));
            Assert.IsNotNull(GameObject.Find("MainMenuButton"));
        }

        [UnityTest]
        public IEnumerator Pause_StopsTime_ShowsPausePanel_AndResumeRestoresPlay()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            level.Pause();
            yield return null;

            Assert.AreEqual(RunState.Paused, level.State);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsNotNull(GameObject.Find("PausePanel"), "Pause panel should be visible while paused");
            Assert.IsNull(GameObject.Find("ResultPanel"), "Result panel must stay hidden while paused");

            level.Resume();
            yield return null;

            Assert.AreEqual(RunState.Playing, level.State);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsNull(GameObject.Find("PausePanel"), "Pause panel should hide again after Resume");
        }

        [UnityTest]
        public IEnumerator Zone9_Gauntlet_BuildsAllHazards_AndSpawnsAsteroidsFromPool()
        {
            GameSession.SelectedLevelIndex = 8; // Zone 9 "Gauntlet": asteroids + drones + turrets
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            LevelData data = level.CurrentLevel;
            GameDatabase db = Db;
            Assert.AreEqual(9, data.levelNumber);
            Assert.IsTrue(data.useAsteroids);

            Assert.AreEqual(data.platformCount + 2, level.Built.platformCenters.Count,
                "Should be start pad + platforms + goal pad");
            Assert.AreEqual((data.platformCount + 1) * 3, Object.FindObjectsByType<Coin>(FindObjectsInactive.Exclude).Length,
                "Three coins per gap");

            PatrolDrone[] drones = Object.FindObjectsByType<PatrolDrone>(FindObjectsInactive.Exclude);
            SentryTurret[] turrets = Object.FindObjectsByType<SentryTurret>(FindObjectsInactive.Exclude);
            Assert.AreEqual(data.droneCount, drones.Length);
            Assert.AreEqual(data.turretCount, turrets.Length);
            Assert.AreEqual(3, drones.Length);
            Assert.AreEqual(3, turrets.Length);

            foreach (PatrolDrone drone in drones)
                Assert.AreEqual("PatrolState", drone.CurrentStateName, "Drones start by patrolling");
            foreach (SentryTurret turret in turrets)
                Assert.IsNotNull(turret.CurrentState, "Turrets must start their state machine");

            PoolManager pool = level.poolManager;
            Assert.AreEqual(db.asteroidPoolSize, pool.CountAll(db.asteroidPrefab),
                "Asteroid pool should be prewarmed with exactly the configured pool size");
            Assert.AreEqual(0, Object.FindObjectsByType<Asteroid>(FindObjectsInactive.Exclude).Length,
                "No asteroid should exist before the spawn timer fires");

            yield return new WaitForSeconds(1.8f);

            Asteroid[] asteroids = Object.FindObjectsByType<Asteroid>(FindObjectsInactive.Exclude);
            Assert.GreaterOrEqual(asteroids.Length, 1, "Asteroid spawner should emit pooled asteroids in Zone 9");
            Assert.AreEqual(db.asteroidPoolSize, pool.CountAll(db.asteroidPrefab),
                "Spawning asteroids must reuse the pool, not create new instances");
        }

        [UnityTest]
        public IEnumerator Zone8_Crossfire_BuildsMinesAndTurrets_FromLevelData()
        {
            GameSession.SelectedLevelIndex = 7; // Zone 8 "Crossfire": 5 mines + 4 turrets
            yield return LoadSceneAndWait("Gameplay");

            LevelData data = LevelManager.Instance.CurrentLevel;
            Assert.AreEqual(8, data.levelNumber);
            Assert.AreEqual(5, data.mineCount);
            Assert.AreEqual(4, data.turretCount);

            Assert.AreEqual(data.mineCount, Object.FindObjectsByType<SpaceMine>(FindObjectsInactive.Exclude).Length);
            Assert.AreEqual(data.turretCount, Object.FindObjectsByType<SentryTurret>(FindObjectsInactive.Exclude).Length);
            Assert.AreEqual(data.droneCount, Object.FindObjectsByType<PatrolDrone>(FindObjectsInactive.Exclude).Length);
            Assert.AreEqual(0, Object.FindObjectsByType<Asteroid>(FindObjectsInactive.Exclude).Length,
                "Zone 8 has no asteroid spawner");
        }

        [UnityTest]
        public IEnumerator Player_SteersHorizontally_WithInput_AndStopsWhenReleased()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            PlayerController player = level.Player;
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(player.IsGrounded, "Player should start on the pad");

            float startX = player.transform.position.x;

            // Hold thrust + steer right (A/D or arrow keys in real play; debug fields in tests).
            level.PlayerInput.debugHoldThrust = true;
            level.PlayerInput.debugHorizontal = 1f;
            yield return new WaitForSeconds(0.6f);

            Assert.Greater(player.transform.position.x, startX + 1f, "Steering right should move the player right");
            Assert.Greater(body.linearVelocity.x, 1f, "Horizontal velocity should build up while steering");
            Assert.LessOrEqual(Mathf.Abs(body.linearVelocity.x), player.maxHorizontalSpeed + 0.01f,
                "Horizontal speed must be capped at maxHorizontalSpeed");
            Assert.AreEqual("Thrust", level.PlayerAnimator.CurrentStateName(), "Animator should still show Thrust");

            // Release both inputs: thrust stops and horizontal momentum is braked to a stop.
            level.PlayerInput.debugHoldThrust = false;
            level.PlayerInput.debugHorizontal = 0f;
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(0f, body.linearVelocity.x, 0.05f, "Releasing the keys should brake horizontal movement");
            float stoppedX = player.transform.position.x;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(stoppedX, player.transform.position.x, 0.03f, "Player must not keep drifting sideways after release");

            // Steering left by itself also works (no thrust needed).
            level.PlayerInput.debugHorizontal = -1f;
            yield return new WaitForSeconds(0.4f);
            Assert.Less(body.linearVelocity.x, -1f, "Steering left should produce negative horizontal velocity");
            level.PlayerInput.debugHorizontal = 0f;
            yield return new WaitForSeconds(0.4f);
        }

        [UnityTest]
        public IEnumerator CoinMagnet_Upgrade_CollectsCoinsBeyondBaseReach()
        {
            GameDatabase db = Db;
            Vector3 offset = new Vector3(2.0f, 0f, 0f); // 0.66 units beyond the 1.34 base reach (capsule + coin)

            // --- Without the upgrade: a coin 2.0 units to the right is NOT collected. ---
            SaveSystem.Current.upgradeLevels[2] = 0;
            SaveSystem.Save();
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            yield return new WaitForSeconds(0.5f); // let the start-pad coins settle
            CircleCollider2D magnet = level.Player.GetComponentInChildren<CircleCollider2D>();
            Assert.AreEqual(0.75f, magnet.radius, 0.001f, "Base magnet radius should be 0.75");

            int before = level.CoinsCollected;
            Vector3 spawnAt = level.Player.transform.position + offset;
            GameObject plainCoin = level.poolManager.Spawn(db.coinPrefab, spawnAt, Quaternion.identity);
            Assert.IsNotNull(plainCoin);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(before, level.CoinsCollected,
                "With no Coin Magnet upgrade, a coin 2.0 units away must stay uncollected");
            if (plainCoin != null && plainCoin.activeSelf) level.poolManager.Despawn(plainCoin);

            // --- Magnet level 3 (radius 0.75 + 3 * 0.5 = 2.25): the same coin IS collected. ---
            SaveSystem.Current.upgradeLevels[2] = 3;
            SaveSystem.Save();
            yield return LoadSceneAndWait("Gameplay");

            level = LevelManager.Instance;
            yield return new WaitForSeconds(0.6f); // start-pad coins inside the larger radius get collected
            magnet = level.Player.GetComponentInChildren<CircleCollider2D>();
            Assert.AreEqual(2.25f, magnet.radius, 0.001f, "Magnet Lv3 should give radius 2.25");

            before = level.CoinsCollected;
            spawnAt = level.Player.transform.position + offset;
            GameObject magnetCoin = level.poolManager.Spawn(db.coinPrefab, spawnAt, Quaternion.identity);
            Assert.IsNotNull(magnetCoin);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(before + 1, level.CoinsCollected,
                "Magnet Lv3 (radius 2.25) should collect a coin 2.0 units away");
            Assert.IsFalse(magnetCoin.activeSelf, "The collected coin should have been returned to the pool");
        }

        [UnityTest]
        public IEnumerator ClearingZone9_UnlocksZone10_ButVoidJetpackNeedsTheZone10ClearItself()
        {
            GameDatabase db = Db;
            JetpackData voidJetpack = db.jetpacks[2];

            // Clear Zone 9 (index 8) by touching its beacon.
            GameSession.SelectedLevelIndex = 8;
            yield return LoadSceneAndWait("Gameplay");
            LevelManager zone9 = LevelManager.Instance;
            Assert.AreEqual(9, zone9.CurrentLevel.levelNumber);
            zone9.Player.Teleport(zone9.Built.beaconPosition);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (zone9.State == RunState.Playing && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.AreEqual(RunState.Won, zone9.State, "Touching the beacon in Zone 9 should clear it");
            SaveData save = SaveSystem.Current;
            Assert.AreEqual(10, save.unlockedLevelCount, "Clearing Zone 9 should unlock Zone 10");
            Assert.AreEqual(9, save.highestClearedLevel, "Only Zone 9 has actually been cleared so far");
            Assert.IsFalse(ShopService.IsJetpackUnlocked(voidJetpack, save, db),
                "The Void jetpack must stay locked until Zone 10 itself is cleared");
            Assert.IsFalse(ShopService.EquipJetpack(voidJetpack, db));

            // Now clear Zone 10 (index 9): the reward jetpack must unlock and be equippable.
            GameSession.SelectedLevelIndex = 9;
            yield return LoadSceneAndWait("Gameplay");
            LevelManager zone10 = LevelManager.Instance;
            Assert.AreEqual(10, zone10.CurrentLevel.levelNumber);
            Assert.AreEqual(RunState.Playing, zone10.State, "Zone 10 should start in Playing state");
            zone10.Player.Teleport(zone10.Built.beaconPosition);
            deadline = Time.realtimeSinceStartup + 3f;
            while (zone10.State == RunState.Playing && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.AreEqual(RunState.Won, zone10.State, "Touching the beacon in Zone 10 should clear it: state=" + zone10.State
                + " hp=" + (zone10.PlayerHealth != null ? zone10.PlayerHealth.CurrentHp : -1));
            save = SaveSystem.Current;
            Assert.AreEqual(10, save.unlockedLevelCount, "All 10 zones should now be unlocked");
            Assert.AreEqual(10, save.highestClearedLevel, "Clearing Zone 10 should be recorded");
            Assert.IsTrue(ShopService.IsJetpackUnlocked(voidJetpack, save, db),
                "Clearing Zone 10 must unlock the Void jetpack");
            Assert.IsTrue(ShopService.EquipJetpack(voidJetpack, db), "Void jetpack should be equippable after clearing Zone 10");
            Assert.AreEqual("void", save.selectedJetpackId);
        }
    }
}
