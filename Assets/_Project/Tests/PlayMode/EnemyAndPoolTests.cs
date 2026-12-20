using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpaceAdventure.Tests
{
    /// <summary>Tests enemy finite state machines and object pooling inside the real Gameplay scene.</summary>
    public class EnemyAndPoolTests : PlayModeTestBase
    {
        [UnityTest]
        public IEnumerator PatrolDrone_Fsm_Patrol_Chase_Attack_Return()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            GameDatabase db = Db;
            Vector2 playerPos = level.Player.transform.position;

            // Spawn a drone 12 units to the right of the player so it starts in PatrolState.
            // Its patrol lane is 1 unit above the player, so it can reach the player later.
            Vector2 home = playerPos + new Vector2(12f, 1f);
            GameObject droneGo = Object.Instantiate(db.dronePrefab, home, Quaternion.identity);
            PatrolDrone drone = droneGo.GetComponent<PatrolDrone>();
            drone.Init(home, home.x - 2.5f, home.x + 2.5f);

            yield return null;
            yield return null;
            Assert.AreEqual("PatrolState", drone.CurrentStateName, "A far-away drone should patrol its lane");

            // Move the drone next to the player: Patrol -> Chase -> Attack.
            Vector2 nearPlayer = playerPos + new Vector2(0f, 2.1f);
            drone.Body.position = nearPlayer;
            drone.transform.position = nearPlayer;

            HashSet<string> seen = new HashSet<string>();
            float deadline = Time.time + 1.3f;
            while (Time.time < deadline)
            {
                seen.Add(drone.CurrentStateName);
                yield return null;
            }
            Assert.IsTrue(seen.Contains("ChaseState"),
                "Drone should chase when the player is within chaseRange. Seen: " + string.Join(",", seen));
            Assert.IsTrue(seen.Contains("AttackState"),
                "Drone should lunge when within attackRange. Seen: " + string.Join(",", seen));

            // Teleport the drone far from the player: it should give up and enter ReturnState.
            Vector2 farAway = playerPos + new Vector2(14f, 2f);
            drone.Body.position = farAway;
            drone.transform.position = farAway;

            seen.Clear();
            deadline = Time.time + 0.9f;
            while (Time.time < deadline)
            {
                seen.Add(drone.CurrentStateName);
                yield return null;
            }
            Assert.IsTrue(seen.Contains("ReturnState"),
                "Drone should return home when the player escapes. Seen: " + string.Join(",", seen));

            Object.Destroy(droneGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SentryTurret_Fsm_Aims_FiresPooledBullet_ThenCoolsDown()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            GameDatabase db = Db;
            PoolManager pool = level.poolManager;
            int spawnedBefore = pool.TotalSpawnedFromPools;

            Vector2 turretPos = (Vector2)level.Player.transform.position + new Vector2(2.6f, 1.4f);
            GameObject turretGo = Object.Instantiate(db.turretPrefab, turretPos, Quaternion.identity);
            SentryTurret turret = turretGo.GetComponent<SentryTurret>();

            HashSet<string> seen = new HashSet<string>();
            float deadline = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < deadline && !seen.Contains("CooldownState"))
            {
                if (turret.CurrentState != null) seen.Add(turret.CurrentStateName);
                yield return null;
            }

            Assert.IsTrue(seen.Contains("AimState"),
                "Turret should aim when the player is in range. Seen: " + string.Join(",", seen));
            Assert.IsTrue(seen.Contains("FireState"),
                "Turret should fire after the aim delay. Seen: " + string.Join(",", seen));
            Assert.AreEqual("CooldownState", turret.CurrentStateName,
                "Turret should enter cooldown right after firing. Seen: " + string.Join(",", seen));

            Assert.Greater(pool.TotalSpawnedFromPools, spawnedBefore, "Firing should take a bullet from the pool");
            Assert.AreEqual(db.bulletPoolSize, pool.CountAll(db.bulletPrefab),
                "Bullet pool must be reused, not re-instantiated");

            Projectile[] bullets = Object.FindObjectsByType<Projectile>(FindObjectsInactive.Exclude);
            Assert.GreaterOrEqual(bullets.Length, 1, "A bullet should be active after the turret fires");
            foreach (Projectile bullet in bullets)
            {
                Rigidbody2D bulletBody = bullet.GetComponent<Rigidbody2D>();
                Assert.Greater(bulletBody.linearVelocity.sqrMagnitude, 1f, "Bullet should be travelling toward the player");
            }

            Object.Destroy(turretGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PoolManager_Prewarms_AndReusesTheSameInstance()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");

            LevelManager level = LevelManager.Instance;
            GameDatabase db = Db;
            PoolManager pool = level.poolManager;

            Assert.AreEqual(db.bulletPoolSize, pool.CountAll(db.bulletPrefab), "Bullets should be prewarmed");
            Assert.AreEqual(db.explosionPoolSize, pool.CountAll(db.explosionPrefab), "Explosions should be prewarmed");

            int spawnedBefore = pool.TotalSpawnedFromPools;
            int despawnedBefore = pool.TotalDespawnedToPools;

            GameObject first = pool.Spawn(db.bulletPrefab, new Vector3(40f, 40f, 0f), Quaternion.identity);
            Assert.IsNotNull(first);
            Assert.IsTrue(first.activeSelf);
            Assert.AreEqual(db.bulletPoolSize, pool.CountAll(db.bulletPrefab));

            pool.Despawn(first);
            Assert.IsFalse(first.activeSelf, "Despawned objects are deactivated inside the pool");
            Assert.AreEqual(despawnedBefore + 1, pool.TotalDespawnedToPools);

            GameObject second = pool.Spawn(db.bulletPrefab, new Vector3(40f, 40f, 0f), Quaternion.identity);
            Assert.AreSame(first, second, "The second spawn must reuse the same GameObject instance");
            Assert.AreEqual(spawnedBefore + 2, pool.TotalSpawnedFromPools);
            Assert.AreEqual(db.bulletPoolSize, pool.CountAll(db.bulletPrefab), "Pool must not grow when reusing objects");

            // Zone 1 needs 27 coins but the pool is prewarmed with 24: it grows only by the missing 3.
            Assert.AreEqual(27, pool.CountAll(db.coinPrefab), "Coin pool should grow to the exact number needed");
            Assert.AreEqual(27, Object.FindObjectsByType<Coin>(FindObjectsInactive.Exclude).Length);

            pool.Despawn(second);
            yield return null;
        }
    }
}
