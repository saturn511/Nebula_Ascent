using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAdventure.EditorTools
{
    public static partial class EmergencyBuilder
    {
        // ---------------- prefabs ----------------

        private static GameObject SavePrefab(GameObject go, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static void BuildPrefabs(GameDatabase db, Dictionary<string, Sprite> sprites, AnimatorController animatorController)
        {
            PhysicsMaterial2D slippery = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(Root + "/Settings/Slippery.physicsMaterial2D");
            if (slippery == null)
            {
                slippery = new PhysicsMaterial2D("Slippery");
                AssetDatabase.CreateAsset(slippery, Root + "/Settings/Slippery.physicsMaterial2D");
            }
            slippery.friction = 0f;
            slippery.bounciness = 0f;
            EditorUtility.SetDirty(slippery);

            // ---- Platform (tiled sprite + box collider, resized by LevelBuilder) ----
            GameObject platformGo = new GameObject("Platform");
            platformGo.layer = LayerGround;
            SpriteRenderer platformSr = platformGo.AddComponent<SpriteRenderer>();
            platformSr.sprite = sprites["platform"];
            platformSr.drawMode = SpriteDrawMode.Tiled;
            platformSr.size = new Vector2(1f, 0.5f);
            platformSr.sortingOrder = 0;
            BoxCollider2D platformBox = platformGo.AddComponent<BoxCollider2D>();
            platformBox.size = new Vector2(1f, 0.5f);
            GameObject platformPrefab = SavePrefab(platformGo, PrefabFolder + "/Platform.prefab");

            // ---- Coin (pooled pickup) ----
            GameObject coinGo = new GameObject("Coin");
            coinGo.layer = LayerPickup;
            SpriteRenderer coinSr = coinGo.AddComponent<SpriteRenderer>();
            coinSr.sprite = sprites["coin"];
            coinSr.sortingOrder = 5;
            CircleCollider2D coinCol = coinGo.AddComponent<CircleCollider2D>();
            coinCol.isTrigger = true;
            coinCol.radius = 0.34f;
            coinGo.AddComponent<Coin>();
            GameObject coinPrefab = SavePrefab(coinGo, PrefabFolder + "/Coin.prefab");

            // ---- Goal beacon ----
            GameObject beaconGo = new GameObject("Beacon");
            beaconGo.layer = LayerPickup;
            CircleCollider2D beaconCol = beaconGo.AddComponent<CircleCollider2D>();
            beaconCol.isTrigger = true;
            beaconCol.radius = 1.0f;
            GoalBeacon beacon = beaconGo.AddComponent<GoalBeacon>();
            GameObject beaconVisual = new GameObject("Visual");
            beaconVisual.transform.SetParent(beaconGo.transform, false);
            SpriteRenderer beaconSr = beaconVisual.AddComponent<SpriteRenderer>();
            beaconSr.sprite = sprites["beacon"];
            beaconSr.sortingOrder = 4;
            beacon.visual = beaconVisual.transform;
            GameObject beaconPrefab = SavePrefab(beaconGo, PrefabFolder + "/Beacon.prefab");

            // ---- Asteroid (pooled kinematic drifting obstacle) ----
            GameObject asteroidGo = new GameObject("Asteroid");
            asteroidGo.layer = LayerHazard;
            SpriteRenderer asteroidSr = asteroidGo.AddComponent<SpriteRenderer>();
            asteroidSr.sprite = sprites["asteroid"];
            asteroidSr.sortingOrder = 6;
            Rigidbody2D asteroidRb = asteroidGo.AddComponent<Rigidbody2D>();
            asteroidRb.bodyType = RigidbodyType2D.Dynamic;
            asteroidRb.gravityScale = 0f; // no gravity: it drifts across the screen using linearVelocity
            asteroidRb.freezeRotation = true;
            asteroidRb.interpolation = RigidbodyInterpolation2D.Interpolate;
            CircleCollider2D asteroidCol = asteroidGo.AddComponent<CircleCollider2D>();
            asteroidCol.isTrigger = true;
            asteroidCol.radius = 0.5f;
            DamageOnContact asteroidDamage = asteroidGo.AddComponent<DamageOnContact>();
            asteroidDamage.damage = 1;
            asteroidDamage.knockback = 6f;
            asteroidGo.AddComponent<Asteroid>();
            GameObject asteroidPrefab = SavePrefab(asteroidGo, PrefabFolder + "/Asteroid.prefab");

            // ---- Space mine (static pulsing obstacle) ----
            GameObject mineGo = new GameObject("Mine");
            mineGo.layer = LayerHazard;
            SpriteRenderer mineSr = mineGo.AddComponent<SpriteRenderer>();
            mineSr.sprite = sprites["mine"];
            mineSr.sortingOrder = 6;
            CircleCollider2D mineCol = mineGo.AddComponent<CircleCollider2D>();
            mineCol.isTrigger = true;
            mineCol.radius = 0.5f;
            DamageOnContact mineDamage = mineGo.AddComponent<DamageOnContact>();
            mineDamage.damage = 1;
            mineDamage.knockback = 7f;
            mineGo.AddComponent<SpaceMine>();
            GameObject minePrefab = SavePrefab(mineGo, PrefabFolder + "/Mine.prefab");

            // ---- Bullet (pooled kinematic projectile) ----
            GameObject bulletGo = new GameObject("Bullet");
            bulletGo.layer = LayerHazard;
            SpriteRenderer bulletSr = bulletGo.AddComponent<SpriteRenderer>();
            bulletSr.sprite = sprites["bullet"];
            bulletSr.sortingOrder = 9;
            Rigidbody2D bulletRb = bulletGo.AddComponent<Rigidbody2D>();
            bulletRb.bodyType = RigidbodyType2D.Dynamic;
            bulletRb.gravityScale = 0f;
            bulletRb.freezeRotation = true;
            bulletRb.interpolation = RigidbodyInterpolation2D.Interpolate;
            bulletRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            CircleCollider2D bulletCol = bulletGo.AddComponent<CircleCollider2D>();
            bulletCol.isTrigger = true;
            bulletCol.radius = 0.18f;
            DamageOnContact bulletDamage = bulletGo.AddComponent<DamageOnContact>();
            bulletDamage.damage = 1;
            bulletDamage.knockback = 5f;
            bulletGo.AddComponent<Projectile>();
            GameObject bulletPrefab = SavePrefab(bulletGo, PrefabFolder + "/Bullet.prefab");

            // ---- Patrol drone (FSM enemy) ----
            GameObject droneGo = new GameObject("PatrolDrone");
            droneGo.layer = LayerHazard;
            SpriteRenderer droneSr = droneGo.AddComponent<SpriteRenderer>();
            droneSr.sprite = sprites["drone"];
            droneSr.sortingOrder = 8;
            Rigidbody2D droneRb = droneGo.AddComponent<Rigidbody2D>();
            droneRb.bodyType = RigidbodyType2D.Dynamic;
            droneRb.gravityScale = 0f; // enemy drives itself with linearVelocity
            droneRb.freezeRotation = true;
            droneRb.interpolation = RigidbodyInterpolation2D.Interpolate;
            CircleCollider2D droneCol = droneGo.AddComponent<CircleCollider2D>();
            droneCol.isTrigger = true;
            droneCol.radius = 0.5f;
            DamageOnContact droneDamage = droneGo.AddComponent<DamageOnContact>();
            droneDamage.damage = 1;
            droneDamage.knockback = 6f;
            droneGo.AddComponent<PatrolDrone>();
            GameObject dronePrefab = SavePrefab(droneGo, PrefabFolder + "/PatrolDrone.prefab");

            // ---- Sentry turret (FSM enemy, fires pooled bullets) ----
            GameObject turretGo = new GameObject("SentryTurret");
            turretGo.layer = LayerHazard;
            SpriteRenderer turretSr = turretGo.AddComponent<SpriteRenderer>();
            turretSr.sprite = sprites["turret"];
            turretSr.sortingOrder = 7;
            CircleCollider2D turretCol = turretGo.AddComponent<CircleCollider2D>();
            turretCol.isTrigger = true;
            turretCol.radius = 0.48f;
            DamageOnContact turretDamage = turretGo.AddComponent<DamageOnContact>();
            turretDamage.damage = 1;
            turretDamage.knockback = 5f;
            SentryTurret turret = turretGo.AddComponent<SentryTurret>();
            GameObject firePoint = new GameObject("FirePoint");
            firePoint.transform.SetParent(turretGo.transform, false);
            firePoint.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            turret.bulletPrefab = bulletPrefab;
            turret.firePoint = firePoint.transform;
            turret.muzzleRenderer = turretSr;
            turret.idleColor = Color.white;
            turret.aimColor = new Color(1f, 0.82f, 0.45f, 1f);
            turret.fireColor = new Color(1f, 0.5f, 0.5f, 1f);
            GameObject turretPrefab = SavePrefab(turretGo, PrefabFolder + "/SentryTurret.prefab");

            // ---- Explosion FX (pooled, no physics) ----
            GameObject explosionGo = new GameObject("ExplosionFx");
            SpriteRenderer explosionSr = explosionGo.AddComponent<SpriteRenderer>();
            explosionSr.sprite = sprites["explosion"];
            explosionSr.sortingOrder = 20;
            explosionGo.AddComponent<ExplosionFx>();
            GameObject explosionPrefab = SavePrefab(explosionGo, PrefabFolder + "/ExplosionFx.prefab");

            // ---- Player ----
            GameObject playerGo = new GameObject("Player");
            playerGo.layer = LayerPlayer;
            SpriteRenderer bodySr = playerGo.AddComponent<SpriteRenderer>();
            bodySr.sprite = sprites["player_idle_1"];
            bodySr.sortingOrder = 10;

            Rigidbody2D playerRb = playerGo.AddComponent<Rigidbody2D>();
            playerRb.bodyType = RigidbodyType2D.Dynamic;
            playerRb.gravityScale = 1.35f;
            playerRb.freezeRotation = true;
            playerRb.interpolation = RigidbodyInterpolation2D.Interpolate;
            playerRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            playerRb.mass = 1f;

            CapsuleCollider2D playerCol = playerGo.AddComponent<CapsuleCollider2D>();
            playerCol.direction = CapsuleDirection2D.Vertical;
            playerCol.size = new Vector2(0.7f, 1.1f);
            playerCol.sharedMaterial = slippery;

            Animator playerAnimator = playerGo.AddComponent<Animator>();
            playerAnimator.runtimeAnimatorController = animatorController;
            playerAnimator.applyRootMotion = false;
            playerAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            GameObject jetpackGo = new GameObject("Jetpack");
            jetpackGo.transform.SetParent(playerGo.transform, false);
            jetpackGo.transform.localPosition = new Vector3(-0.36f, -0.02f, 0f);
            SpriteRenderer jetpackSr = jetpackGo.AddComponent<SpriteRenderer>();
            jetpackSr.sprite = sprites["jetpack_scout"];
            jetpackSr.sortingOrder = 9;
            jetpackSr.color = new Color(0.45f, 0.9f, 1f, 1f);

            GameObject magnetGo = new GameObject("Magnet");
            magnetGo.layer = LayerPlayer;
            magnetGo.transform.SetParent(playerGo.transform, false);
            CircleCollider2D magnetCol = magnetGo.AddComponent<CircleCollider2D>();
            magnetCol.isTrigger = true;
            magnetCol.radius = 0.75f;

            playerGo.AddComponent<PlayerInputReader>();
            PlayerController playerController = playerGo.AddComponent<PlayerController>();
            playerGo.AddComponent<PlayerHealth>();
            PlayerAnimatorDriver animatorDriver = playerGo.AddComponent<PlayerAnimatorDriver>();
            animatorDriver.animator = playerAnimator;
            animatorDriver.controller = playerController;
            JetpackVisuals jetpackVisuals = playerGo.AddComponent<JetpackVisuals>();
            jetpackVisuals.jetpackRenderer = jetpackSr;
            GameObject playerPrefab = SavePrefab(playerGo, PrefabFolder + "/Player.prefab");

            // ---- Wire every prefab into the database ----
            db.platformPrefab = platformPrefab;
            db.beaconPrefab = beaconPrefab;
            db.coinPrefab = coinPrefab;
            db.minePrefab = minePrefab;
            db.dronePrefab = dronePrefab;
            db.turretPrefab = turretPrefab;
            db.asteroidPrefab = asteroidPrefab;
            db.bulletPrefab = bulletPrefab;
            db.explosionPrefab = explosionPrefab;
            db.playerPrefab = playerPrefab;
            EditorUtility.SetDirty(db);
        }

        // ---------------- scenes ----------------

        private static void BuildScenes(GameDatabase db)
        {
            // ----- MainMenu scene -----
            string mainMenuPath = ScenesFolder + "/MainMenu.unity";
            Scene menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera("Main Camera", new Color(0.035f, 0.045f, 0.12f, 1f), false);
            GameObject menuGame = new GameObject("Game");
            MainMenuUI mainMenuUI = menuGame.AddComponent<MainMenuUI>();
            mainMenuUI.database = db;
            EditorSceneManager.SaveScene(menuScene, mainMenuPath);

            // ----- Gameplay scene -----
            string gameplayPath = ScenesFolder + "/Gameplay.unity";
            Scene gameScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CameraFollow cameraFollow = CreateCamera("Main Camera", new Color(0.035f, 0.05f, 0.14f, 1f), true);

            GameObject game = new GameObject("Game");
            PoolManager poolManager = game.AddComponent<PoolManager>();
            GameplayUI gameplayUI = game.AddComponent<GameplayUI>();
            LevelManager levelManager = game.AddComponent<LevelManager>();
            game.AddComponent<PerfOverlay>();
            levelManager.database = db;
            levelManager.cameraFollow = cameraFollow;
            levelManager.poolManager = poolManager;
            levelManager.ui = gameplayUI;

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(db.playerPrefab);
            player.name = "Player";
            player.transform.position = new Vector3(0f, 1.5f, 0f);

            EditorSceneManager.SaveScene(gameScene, gameplayPath);

            // Build settings: only our two scenes, MainMenu first.
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(mainMenuPath, true),
                new EditorBuildSettingsScene(gameplayPath, true)
            };

            EditorSceneManager.OpenScene(mainMenuPath);
        }

        private static CameraFollow CreateCamera(string name, Color background, bool addFollow)
        {
            GameObject cameraGo = new GameObject(name);
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.backgroundColor = background;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            cameraGo.transform.position = new Vector3(0f, 3.5f, -10f);
            cameraGo.AddComponent<AudioListener>();
            CameraFollow follow = null;
            if (addFollow) follow = cameraGo.AddComponent<CameraFollow>();
            return follow;
        }
    }
}
