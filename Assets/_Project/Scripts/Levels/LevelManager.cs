using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SpaceAdventure
{
    public enum RunState
    {
        Playing,
        Paused,
        Won,
        Lost
    }

    /// <summary>
    /// Runs one Gameplay session: builds the selected zone from LevelData, applies saved upgrades
    /// and jetpack, tracks progress, spawns asteroids, handles pause / win / lose and scene changes.
    /// </summary>
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance { get; private set; }

        [Header("Wired by Emergency Builder")]
        public GameDatabase database;
        public CameraFollow cameraFollow;
        public PoolManager poolManager;
        public GameplayUI ui;

        public RunState State { get; private set; }
        public bool IsPlaying { get { return State == RunState.Playing; } }
        public LevelData CurrentLevel { get { return currentLevel; } }
        public BuiltLevel Built { get; private set; }
        public PlayerController Player { get; private set; }
        public PlayerHealth PlayerHealth { get; private set; }
        public PlayerInputReader PlayerInput { get; private set; }
        public JetpackVisuals PlayerJetpack { get; private set; }
        public PlayerAnimatorDriver PlayerAnimator { get; private set; }
        public int LevelIndex { get; private set; }
        public int CoinsCollected { get; private set; }
        public float MaxAltitude { get; private set; }
        public float CurrentAltitude { get; private set; }
        public float Progress01 { get; private set; }
        public float StartY { get; private set; }

        private LevelData currentLevel;
        private float asteroidTimer;
        private System.Random asteroidRng;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;

            Player = FindAnyObjectByType<PlayerController>();
            if (Player != null)
            {
                PlayerHealth = Player.GetComponent<PlayerHealth>();
                PlayerInput = Player.GetComponent<PlayerInputReader>();
                PlayerJetpack = Player.GetComponent<JetpackVisuals>();
                PlayerAnimator = Player.GetComponent<PlayerAnimatorDriver>();
            }
            if (poolManager == null) poolManager = GetComponent<PoolManager>();
            if (ui == null) ui = GetComponent<GameplayUI>();
            if (cameraFollow == null && Camera.main != null) cameraFollow = Camera.main.GetComponent<CameraFollow>();

            SaveSystem.EnsureLoaded();
        }

        void Start()
        {
            if (database == null || database.levels.Count == 0)
            {
                Debug.LogError("LevelManager: GameDatabase or levels are missing. Run Space Adventure > Emergency Build.");
                return;
            }

            LevelIndex = Mathf.Clamp(GameSession.SelectedLevelIndex, 0, database.levels.Count - 1);
            currentLevel = database.levels[LevelIndex];
            asteroidRng = new System.Random(currentLevel.seed + 4242);

            if (Camera.main != null)
            {
                Camera.main.backgroundColor = currentLevel.themeColor;
                if (cameraFollow != null) cameraFollow.SetTarget(Player != null ? Player.transform : null, 1.5f);
            }

            // Pools are filled before gameplay starts, so no Instantiate happens while flying.
            if (poolManager != null)
            {
                poolManager.Prewarm(database.coinPrefab, database.coinPoolSize);
                poolManager.Prewarm(database.bulletPrefab, database.bulletPoolSize);
                poolManager.Prewarm(database.asteroidPrefab, database.asteroidPoolSize);
                poolManager.Prewarm(database.explosionPrefab, database.explosionPoolSize);
            }

            Built = LevelBuilder.Build(currentLevel, database, null);
            StartY = Built.spawnPoint.y;

            if (Player != null)
            {
                PlayerStats stats = UpgradeCalculator.Compute(SaveSystem.Current, database);
                Player.Teleport(Built.spawnPoint);
                Player.ApplyStats(stats);
                PlayerHealth.ApplyStats(stats);
                PlayerHealth.OnDied += HandlePlayerDied;
                Player.SetKillY(Built.spawnPoint.y - 5.5f);

                CircleCollider2D magnet = Player.GetComponentInChildren<CircleCollider2D>();
                if (magnet != null) magnet.radius = stats.magnetRadius;

                if (PlayerJetpack != null) PlayerJetpack.Apply(ShopService.GetSelectedJetpack(database));
                if (cameraFollow != null) cameraFollow.SetTarget(Player.transform, Built.spawnPoint.y);
            }

            CoinsCollected = 0;
            MaxAltitude = 0f;
            Progress01 = 0f;
            asteroidTimer = currentLevel.useAsteroids ? 1.2f : 0f;
            State = RunState.Playing;
            if (ui != null) ui.Bind(this, currentLevel);
            AudioManager.PlayMusic(MusicTrack.Gameplay);
            if (Player != null) AudioManager.PlaySfx(AudioId.PlayerLaunch, Player.transform.position, 0.8f);
        }

        void OnDestroy()
        {
            if (PlayerHealth != null) PlayerHealth.OnDied -= HandlePlayerDied;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (State == RunState.Playing)
            {
                if (PlayerInput != null && PlayerInput.PausePressed)
                {
                    Pause();
                    return;
                }
                UpdateProgress();
                UpdateAsteroidSpawner();
            }
            else if (State == RunState.Paused)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                    HandleEscapePressed();
            }
        }

        private void UpdateProgress()
        {
            if (Player == null || Built == null) return;
            CurrentAltitude = Mathf.Max(0f, Player.transform.position.y - StartY);
            if (CurrentAltitude > MaxAltitude) MaxAltitude = CurrentAltitude;
            float goalAltitude = Mathf.Max(0.01f, Built.goalY - StartY);
            Progress01 = Mathf.Clamp01(MaxAltitude / goalAltitude);
        }

        private void UpdateAsteroidSpawner()
        {
            if (currentLevel == null || !currentLevel.useAsteroids) return;
            if (PoolManager.Instance == null || database.asteroidPrefab == null || Player == null) return;

            asteroidTimer -= Time.deltaTime;
            if (asteroidTimer > 0f) return;

            asteroidTimer = currentLevel.asteroidInterval * Range(asteroidRng, 0.85f, 1.15f);
            float side = asteroidRng.Next(0, 2) == 0 ? -1f : 1f;
            float y = Mathf.Clamp(Player.transform.position.y + Range(asteroidRng, -4.2f, 4.2f), StartY + 1.5f, Built.totalHeight - 1f);

            GameObject go = PoolManager.Instance.Spawn(database.asteroidPrefab, new Vector3(side * 12.5f, y, 0f), Quaternion.identity);
            if (go == null) return;
            Asteroid asteroid = go.GetComponent<Asteroid>();
            if (asteroid != null)
            {
                float speed = 3.2f + currentLevel.levelNumber * 0.12f + Range(asteroidRng, 0f, 0.8f);
                Vector2 direction = new Vector2(-side, Range(asteroidRng, -0.12f, 0.12f)).normalized;
                asteroid.Init(direction * speed, -side * 90f);
            }
        }

        public void CollectCoin(Vector3 position)
        {
            CoinsCollected++;
            AudioManager.PlaySfx(AudioId.CoinPickup, position, 0.85f);
            if (PoolManager.Instance != null && database != null && database.explosionPrefab != null)
                PoolManager.Instance.Spawn(database.explosionPrefab, position, Quaternion.identity);
        }

        private void HandlePlayerDied()
        {
            Lose();
        }

        // ---------------- state changes ----------------

        public void Pause()
        {
            if (State != RunState.Playing) return;
            State = RunState.Paused;
            Time.timeScale = 0f;
            AudioManager.SetPaused(true);
            AudioManager.PlayUi(AudioId.UiPause);
            if (ui != null) ui.ShowPause(true);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            State = RunState.Playing;
            Time.timeScale = 1f;
            AudioManager.SetPaused(false);
            AudioManager.PlayUi(AudioId.UiResume);
            if (ui != null) ui.ShowPause(false);
        }

        /// <summary>
        /// Escape / Back while paused: close the settings overlay first, otherwise resume the run.
        /// Public so the PlayMode tests can verify the back-navigation rule without simulating keys.
        /// </summary>
        public void HandleEscapePressed()
        {
            if (State != RunState.Paused) return;
            if (SettingsPanel.AnyOpen) SettingsPanel.CloseTop();
            else Resume();
        }

        public void Win()
        {
            if (State != RunState.Playing) return;
            State = RunState.Won;
            UpdateProgress();

            int earned = currentLevel.rewardCoins + CoinsCollected * 2;
            int score = Mathf.RoundToInt(MaxAltitude) + CoinsCollected * 10;

            SaveData save = SaveSystem.Current;
            save.coins += earned;
            save.unlockedLevelCount = Mathf.Clamp(Mathf.Max(save.unlockedLevelCount, LevelIndex + 2), 1, database.levels.Count);
            save.highestClearedLevel = Mathf.Clamp(Mathf.Max(save.highestClearedLevel, LevelIndex + 1), 0, database.levels.Count);
            if (LevelIndex < save.bestScores.Length)
                save.bestScores[LevelIndex] = Mathf.Max(save.bestScores[LevelIndex], score);
            save.totalRuns++;
            SaveSystem.Save();

            GameSession.LastRunWon = true;
            GameSession.LastEarnedCoins = earned;
            GameSession.LastScore = score;

            if (PoolManager.Instance != null && database.explosionPrefab != null && Player != null)
                PoolManager.Instance.Spawn(database.explosionPrefab, Player.transform.position, Quaternion.identity);

            Time.timeScale = 0f;
            AudioManager.StopThrust();
            AudioManager.PlayMusic(MusicTrack.Victory);
            AudioManager.PlayUi(AudioId.LevelComplete, 0.85f);
            if (ui != null) ui.ShowResult(true, earned, score, LevelIndex + 1 < database.levels.Count);
        }

        public void Lose()
        {
            if (State != RunState.Playing) return;
            State = RunState.Lost;

            SaveData save = SaveSystem.Current;
            int score = Mathf.RoundToInt(MaxAltitude) + CoinsCollected * 10;
            save.totalRuns++;
            SaveSystem.Save();

            GameSession.LastRunWon = false;
            GameSession.LastEarnedCoins = 0;
            GameSession.LastScore = score;

            Time.timeScale = 0f;
            AudioManager.StopThrust();
            AudioManager.PlayMusic(MusicTrack.Defeat);
            AudioManager.PlayUi(AudioId.LevelFailure, 0.85f);
            if (ui != null) ui.ShowResult(false, 0, score, LevelIndex + 1 < database.levels.Count);
        }

        // ---------------- navigation ----------------

        public void RestartLevel()
        {
            LoadScene("Gameplay");
        }

        public void GoToNextLevel()
        {
            if (database == null || LevelIndex + 1 >= database.levels.Count)
            {
                GoToLevelSelect();
                return;
            }
            GameSession.SelectedLevelIndex = LevelIndex + 1;
            LoadScene("Gameplay");
        }

        public void GoToLevelSelect()
        {
            GameSession.OpenLevelSelectOnLoad = true;
            LoadScene("MainMenu");
        }

        public void GoToMainMenu()
        {
            LoadScene("MainMenu");
        }

        private void LoadScene(string sceneName)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }

        public void SubmitScore()
        {
            if (database == null || database.onlineConfig == null || ui == null) return;
            string playerName = SaveSystem.Current.playerName;
            int score = GameSession.LastScore;
            ui.SetSubmitStatus("Submitting score...");
            LeaderboardService.SubmitScore(this, database.onlineConfig, playerName, score, result =>
            {
                if (ui != null) ui.SetSubmitStatus(result.message);
            });
        }

        private static float Range(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
