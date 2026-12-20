using UnityEngine;
using UnityEngine.UI;

namespace SpaceAdventure
{
    /// <summary>
    /// Gameplay HUD (zone name, hull, fuel bar, altitude bar, coins, pause) plus the Pause overlay
    /// and the Result overlay (win/lose, rewards, submit score, retry / next zone / menus).
    /// Built once in code; text is only rewritten when a value changes to avoid per-frame garbage.
    /// </summary>
    public class GameplayUI : MonoBehaviour
    {
        private LevelManager manager;
        private LevelData level;

        private GameObject pausePanel;
        private GameObject resultPanel;
        private SettingsPanel settings;

        private Text zoneText;
        private Text hpText;
        private Text coinText;
        private Text altitudeText;
        private Text animStateText;
        private UIBar fuelBar;
        private UIBar progressBar;

        private Text resultTitle;
        private Text resultSummary;
        private Text submitStatusText;
        private Button submitButton;
        private Button nextButton;
        private Button retryButton;
        private Button levelSelectButton;
        private Button mainMenuButton;

        private int lastHp = -1;
        private int lastCoins = -1;
        private int lastPercent = -1;
        private string lastAnimState = "";

        void Awake()
        {
            manager = GetComponent<LevelManager>();
            BuildUi();
        }

        private void BuildUi()
        {
            Canvas canvas = UIFactory.CreateCanvas("GameplayCanvas");

            // ---------------- HUD ----------------
            RectTransform hud = UIFactory.CreateRect(canvas.transform, "HUD");
            hud.anchorMin = Vector2.zero;
            hud.anchorMax = Vector2.one;
            hud.offsetMin = Vector2.zero;
            hud.offsetMax = Vector2.zero;

            zoneText = UIFactory.CreateText(hud, "ZoneText", "ZONE", 32, UIFactory.TitleColor,
                new Vector2(-560, 22), new Vector2(860, 44), TextAnchor.MiddleLeft, FontStyle.Bold);
            hpText = UIFactory.CreateText(hud, "HpText", "HULL", 28, UIFactory.TextColor,
                new Vector2(-560, 68), new Vector2(500, 36), TextAnchor.MiddleLeft);
            animStateText = UIFactory.CreateText(hud, "AnimStateText", "ANIM STATE  -", 22, UIFactory.DimColor,
                new Vector2(-560, 104), new Vector2(500, 32), TextAnchor.MiddleLeft);

            coinText = UIFactory.CreateText(hud, "CoinText", "COINS  0", 30, UIFactory.GoldColor,
                new Vector2(520, 22), new Vector2(380, 44), TextAnchor.MiddleRight, FontStyle.Bold);

            altitudeText = UIFactory.CreateText(hud, "AltitudeText", "ALTITUDE 0%", 28, UIFactory.TextColor,
                new Vector2(0, 24), new Vector2(520, 38), TextAnchor.MiddleCenter, FontStyle.Bold);
            progressBar = UIFactory.CreateBar(hud, "ProgressBar", new Vector2(0, 66), new Vector2(560, 26), UIFactory.GreenColor);

            UIFactory.CreateText(hud, "FuelLabel", "FUEL", 26, UIFactory.TextColor,
                new Vector2(-760, 968), new Vector2(170, 36), TextAnchor.MiddleLeft, FontStyle.Bold);
            fuelBar = UIFactory.CreateBar(hud, "FuelBar", new Vector2(-350, 970), new Vector2(480, 32), new Color(1f, 0.62f, 0.2f, 1f));

            UIFactory.CreateText(hud, "HintText", "HOLD Space / Left Mouse / Touch to thrust", 22, UIFactory.DimColor,
                new Vector2(260, 1012), new Vector2(760, 30), TextAnchor.MiddleCenter);

            UIFactory.CreateButton(hud, "PauseButton", "II", new Vector2(850, 22), new Vector2(110, 58),
                OnPauseClicked, UIFactory.ButtonQuiet, 30);

            // ---------------- Pause overlay ----------------
            Image pauseDim = UIFactory.CreateFullScreen(canvas.transform, "PausePanel", new Color(0.02f, 0.03f, 0.08f, 0.82f), true);
            pausePanel = pauseDim.gameObject;
            UIFactory.CreateText(pausePanel.transform, "PauseTitle", "PAUSED", 72, UIFactory.TitleColor,
                new Vector2(0, 250), new Vector2(900, 96), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.CreateButton(pausePanel.transform, "ResumeButton", "Resume", new Vector2(0, 400), new Vector2(460, 80),
                OnResumeClicked, UIFactory.ButtonColor, 32);
            UIFactory.CreateButton(pausePanel.transform, "PauseRestartButton", "Restart Zone", new Vector2(0, 500), new Vector2(460, 80),
                OnRetryClicked, UIFactory.ButtonQuiet, 32);
            UIFactory.CreateButton(pausePanel.transform, "PauseMenuButton", "Main Menu", new Vector2(0, 600), new Vector2(460, 80),
                OnMainMenuClicked, UIFactory.ButtonQuiet, 32);
            UIFactory.CreateButton(pausePanel.transform, "PauseSettingsButton", "Settings", new Vector2(0, 700), new Vector2(460, 80),
                () => { if (settings != null) settings.Show(true); }, UIFactory.ButtonQuiet, 32);
            pausePanel.SetActive(false);

            // ---------------- Result overlay ----------------
            Image resultDim = UIFactory.CreateFullScreen(canvas.transform, "ResultPanel", new Color(0.02f, 0.03f, 0.08f, 0.88f), true);
            resultPanel = resultDim.gameObject;
            resultTitle = UIFactory.CreateText(resultPanel.transform, "ResultTitle", "ZONE CLEAR!", 76, UIFactory.TitleColor,
                new Vector2(0, 96), new Vector2(1200, 96), TextAnchor.MiddleCenter, FontStyle.Bold);
            resultSummary = UIFactory.CreateText(resultPanel.transform, "ResultSummary", "", 34, UIFactory.TextColor,
                new Vector2(0, 210), new Vector2(1300, 210), TextAnchor.UpperCenter);
            submitStatusText = UIFactory.CreateText(resultPanel.transform, "SubmitStatusText", "", 26, UIFactory.GoldColor,
                new Vector2(0, 440), new Vector2(1300, 60), TextAnchor.MiddleCenter);

            submitButton = UIFactory.CreateButton(resultPanel.transform, "SubmitButton", "Submit Score to Leaderboard",
                new Vector2(0, 520), new Vector2(620, 72), OnSubmitClicked, UIFactory.ButtonAccent, 28);
            nextButton = UIFactory.CreateButton(resultPanel.transform, "NextButton", "Next Zone",
                new Vector2(0, 612), new Vector2(620, 72), OnNextClicked, UIFactory.ButtonColor, 30);
            retryButton = UIFactory.CreateButton(resultPanel.transform, "RetryButton", "Retry Zone",
                new Vector2(0, 704), new Vector2(620, 72), OnRetryClicked, UIFactory.ButtonQuiet, 30);
            levelSelectButton = UIFactory.CreateButton(resultPanel.transform, "LevelSelectButton", "Level Select",
                new Vector2(0, 796), new Vector2(620, 72), OnLevelSelectClicked, UIFactory.ButtonQuiet, 30);
            mainMenuButton = UIFactory.CreateButton(resultPanel.transform, "MainMenuButton", "Main Menu",
                new Vector2(0, 888), new Vector2(620, 72), OnMainMenuClicked, UIFactory.ButtonQuiet, 30);
            resultPanel.SetActive(false);

            // Settings overlay is created last so it always renders on top of pause / result.
            settings = SettingsPanel.Create(canvas.transform);
        }

        /// <summary>Called by LevelManager.Start after the level has been built.</summary>
        public void Bind(LevelManager levelManager, LevelData data)
        {
            manager = levelManager;
            level = data;
            lastHp = -1;
            lastCoins = -1;
            lastPercent = -1;
            lastAnimState = "";
            zoneText.text = "ZONE " + data.levelNumber + " - " + data.displayName.ToUpper();
            if (settings != null) settings.Show(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (hpText != null) hpText.text = "HULL  " + manager.PlayerHealth.CurrentHp + " / " + manager.PlayerHealth.MaxHp;
            if (coinText != null) coinText.text = "COINS  0";
            if (altitudeText != null) altitudeText.text = "ALTITUDE 0%";
            if (fuelBar != null) fuelBar.Set(1f);
            if (progressBar != null) progressBar.Set(0f);
        }

        void Update()
        {
            if (manager == null || manager.Player == null) return;
            if (manager.State == RunState.Won || manager.State == RunState.Lost) return;

            fuelBar.Set(manager.Player.FuelNormalized);
            progressBar.Set(manager.Progress01);

            int percent = Mathf.RoundToInt(manager.Progress01 * 100f);
            if (percent != lastPercent)
            {
                lastPercent = percent;
                altitudeText.text = "ALTITUDE " + percent + "%";
            }

            int hp = manager.PlayerHealth.CurrentHp;
            if (hp != lastHp)
            {
                lastHp = hp;
                hpText.text = "HULL  " + hp + " / " + manager.PlayerHealth.MaxHp;
            }

            if (manager.CoinsCollected != lastCoins)
            {
                lastCoins = manager.CoinsCollected;
                coinText.text = "COINS  " + lastCoins;
            }

            string stateName = manager.PlayerAnimator != null ? manager.PlayerAnimator.CurrentStateName() : "-";
            if (stateName != lastAnimState)
            {
                lastAnimState = stateName;
                animStateText.text = "ANIM STATE  " + stateName;
            }
        }

        public void ShowPause(bool show)
        {
            if (settings != null) settings.Show(false);
            if (pausePanel != null) pausePanel.SetActive(show);
        }

        public void ShowResult(bool won, int earnedCoins, int score, bool hasNextLevel)
        {
            if (resultPanel == null) return;
            resultPanel.SetActive(true);

            if (won)
            {
                resultTitle.text = "ZONE CLEAR!";
                resultTitle.color = UIFactory.TitleColor;
                resultSummary.text = "Zone " + level.levelNumber + " - " + level.displayName +
                    "\nScore: " + score +
                    "\nCoins earned: " + earnedCoins + "   (total " + SaveSystem.Current.coins + ")";
                submitStatusText.text = "Send your score to the global leaderboard?";
            }
            else
            {
                resultTitle.text = "RUN FAILED";
                resultTitle.color = new Color(1f, 0.45f, 0.45f, 1f);
                resultSummary.text = "Zone " + level.levelNumber + " - " + level.displayName +
                    "\nYour jetpack ran out of hull." +
                    "\nScore: " + score + "   (clear the zone to earn coins)";
                submitStatusText.text = "";
            }

            submitButton.gameObject.SetActive(won);
            nextButton.gameObject.SetActive(won && hasNextLevel);

            int slot = 0;
            if (won)
            {
                Place(submitButton, 520 + 92 * slot);
                slot++;
                if (hasNextLevel)
                {
                    Place(nextButton, 520 + 92 * slot);
                    slot++;
                }
            }
            Place(retryButton, 520 + 92 * slot);
            slot++;
            Place(levelSelectButton, 520 + 92 * slot);
            slot++;
            Place(mainMenuButton, 520 + 92 * slot);
        }

        private static void Place(Button button, float yFromTop)
        {
            RectTransform rt = (RectTransform)button.transform;
            rt.anchoredPosition = new Vector2(0f, -yFromTop);
        }

        public void SetSubmitStatus(string message)
        {
            if (submitStatusText != null) submitStatusText.text = message;
        }

        // ---------------- button handlers ----------------

        private void OnPauseClicked()
        {
            if (manager != null) manager.Pause();
        }

        private void OnResumeClicked()
        {
            if (manager != null) manager.Resume();
        }

        private void OnRetryClicked()
        {
            if (manager != null) manager.RestartLevel();
        }

        private void OnNextClicked()
        {
            if (manager != null) manager.GoToNextLevel();
        }

        private void OnLevelSelectClicked()
        {
            if (manager != null) manager.GoToLevelSelect();
        }

        private void OnMainMenuClicked()
        {
            if (manager != null) manager.GoToMainMenu();
        }

        private void OnSubmitClicked()
        {
            if (manager != null) manager.SubmitScore();
        }
    }
}
