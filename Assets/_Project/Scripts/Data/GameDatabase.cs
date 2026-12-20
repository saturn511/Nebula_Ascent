using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceAdventure
{
    [Serializable]
    public class PlayerBaseStats
    {
        public float maxFuel = 100f;
        public float thrustForce = 32f;
        public float magnetRadius = 0.75f;
        public int maxHp = 3;
    }

    /// <summary>
    /// Final numbers after base stats + shop upgrades have been applied.
    /// </summary>
    public class PlayerStats
    {
        public float maxFuel;
        public float thrustForce;
        public float magnetRadius;
        public int maxHp;
    }

    /// <summary>
    /// Central database asset: references every data asset and prefab the game needs at runtime.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Adventure/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        [Header("Data assets")]
        public List<LevelData> levels = new List<LevelData>();
        public List<UpgradeData> upgrades = new List<UpgradeData>();
        public List<JetpackData> jetpacks = new List<JetpackData>();
        public OnlineConfig onlineConfig;
        public PlayerBaseStats baseStats = new PlayerBaseStats();

        [Header("Prefabs")]
        public GameObject playerPrefab;
        public GameObject platformPrefab;
        public GameObject beaconPrefab;
        public GameObject coinPrefab;
        public GameObject minePrefab;
        public GameObject dronePrefab;
        public GameObject turretPrefab;
        public GameObject asteroidPrefab;
        public GameObject bulletPrefab;
        public GameObject explosionPrefab;

        [Header("Sprites")]
        public Sprite starSprite;

        [Header("Pool sizes")]
        public int coinPoolSize = 24;
        public int bulletPoolSize = 10;
        public int asteroidPoolSize = 8;
        public int explosionPoolSize = 6;
    }
}
