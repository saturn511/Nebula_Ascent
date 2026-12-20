using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpaceAdventure
{
    /// <summary>
    /// Builds and runs the whole main menu flow in one scene: Home, Level Select, Shop (upgrades),
    /// Hangar (jetpacks) and Leaderboard (online with offline fallback). All panels are code-built uGUI.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        public GameDatabase database;

        private Canvas canvas;
        private GameObject homePanel;
        private GameObject levelSelectPanel;
        private GameObject shopPanel;
        private GameObject hangarPanel;
        private GameObject leaderboardPanel;

        private Text homeCoinsText;
        private Text levelCoinsText;
        private Text shopCoinsText;
        private Text shopMessageText;
        private Text hangarCoinsText;
        private Text hangarMessageText;

        private readonly List<Button> levelButtons = new List<Button>();
        private readonly List<Text> shopInfoTexts = new List<Text>();
        private readonly List<Button> shopBuyButtons = new List<Button>();

        private readonly List<Image> hangarIcons = new List<Image>();
        private readonly List<Text> hangarNameTexts = new List<Text>();
        private readonly List<Text> hangarDescTexts = new List<Text>();
        private readonly List<Text> hangarStatusTexts = new List<Text>();
        private readonly List<Button> hangarActionButtons = new List<Button>();

        private InputField nameField;
        private Text leaderboardListText;
        private Text leaderboardStatusText;
        private bool leaderboardBusy;

        private Button resetButton;
        private bool resetArmed;
        private float resetArmedUntil;
        private SettingsPanel settings;

        void Start()
        {
            Time.timeScale = 1f;
            SaveSystem.EnsureLoaded();

            if (database == null)
            {
                Debug.LogError("MainMenuUI: GameDatabase is missing. Run Space Adventure > Emergency Build.");
                return;
            }

            canvas = UIFactory.CreateCanvas("MainMenuCanvas");
            UIFactory.CreateFullScreen(canvas.transform, "Background", new Color(0.035f, 0.045f, 0.12f, 1f), false);

            BuildHome();
            BuildLevelSelect();
            BuildShop();
            BuildHangar();
            BuildLeaderboard();
            settings = SettingsPanel.Create(canvas.transform);

            if (GameSession.OpenLevelSelectOnLoad)
            {
                GameSession.OpenLevelSelectOnLoad = false;
                ShowPanel(levelSelectPanel);
            }
            else
            {
                ShowPanel(homePanel);
            }
        }

        void Update()
        {
            if (resetArmed && Time.unscaledTime > resetArmedUntil)
            {
                resetArmed = false;
                UIFactory.SetLabel(resetButton, "Reset Save");
            }

            if (settings != null && settings.IsOpen &&
                Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                settings.Show(false);
            }
        }

        // ============================================================
        //  HOME
        // ============================================================
        private void BuildHome()
        {
            homePanel = UIFactory.CreateFullScreen(canvas.transform, "HomePanel", new Color(0f, 0f, 0f, 0f), false).gameObject;

            UIFactory.CreateText(homePanel.transform, "Title", "NEBULA ASCENT", 92, UIFactory.TitleColor,
                new Vector2(0, 96), new Vector2(1500, 110), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.CreateText(homePanel.transform, "Subtitle", "A jetpack climb through 10 zones of deep space", 30, UIFactory.DimColor,
                new Vector2(0, 210), new Vector2(1400, 44));
            homeCoinsText = UIFactory.CreateText(homePanel.transform, "HomeCoins", "Coins: 0", 36, UIFactory.GoldColor,
                new Vector2(0, 282), new Vector2(800, 48), TextAnchor.MiddleCenter, FontStyle.Bold);

            UIFactory.CreateButton(homePanel.transform, "PlayButton", "PLAY", new Vector2(0, 362), new Vector2(520, 82),
                () => ShowPanel(levelSelectPanel), UIFactory.ButtonColor, 38);
            UIFactory.CreateButton(homePanel.transform, "ShopButton", "SHOP - UPGRADES", new Vector2(0, 458), new Vector2(520, 74),
                () => ShowPanel(shopPanel), UIFactory.ButtonColor, 30);
            UIFactory.CreateButton(homePanel.transform, "HangarButton", "HANGAR - JETPACKS", new Vector2(0, 546), new Vector2(520, 74),
                () => ShowPanel(hangarPanel), UIFactory.ButtonColor, 30);
            UIFactory.CreateButton(homePanel.transform, "LeaderboardButton", "LEADERBOARD", new Vector2(0, 634), new Vector2(520, 74),
                () => ShowPanel(leaderboardPanel), UIFactory.ButtonAccent, 30);

            resetButton = UIFactory.CreateButton(homePanel.transform, "ResetButton", "Reset Save", new Vector2(0, 720), new Vector2(420, 56),
                OnResetSaveClicked, UIFactory.ButtonDanger, 24);
            UIFactory.CreateButton(homePanel.transform, "QuitButton", "Quit Game", new Vector2(0, 788), new Vector2(420, 56),
                OnQuitClicked, UIFactory.ButtonQuiet, 24);
            UIFactory.CreateButton(homePanel.transform, "SettingsButton", "SETTINGS - AUDIO", new Vector2(0, 864), new Vector2(420, 56),
                () => { if (settings != null) settings.Show(true); }, UIFactory.ButtonQuiet, 24);

            UIFactory.CreateText(homePanel.transform, "Help", "Hold Space / Left Mouse / Touch to fly  |  Escape pauses  |  F3 shows performance", 22, UIFactory.DimColor,
                new Vector2(0, 1008), new Vector2(1600, 34));
        }

        private void OnResetSaveClicked()
        {
            if (!resetArmed)
            {
                resetArmed = true;
                resetArmedUntil = Time.unscaledTime + 3f;
                UIFactory.SetLabel(resetButton, "Click again to erase all progress");
                return;
            }
            resetArmed = false;
            UIFactory.SetLabel(resetButton, "Reset Save");
            SaveSystem.ResetAll();
            if (nameField != null) nameField.text = SaveSystem.Current.playerName;
            leaderboardListText.text = "";
            leaderboardStatusText.text = "Press Refresh to load the leaderboard.";
            RefreshAll();
        }

        private void OnQuitClicked()
        {
            Application.Quit();
        }

        // ============================================================
        //  LEVEL SELECT
        // ============================================================
        private void BuildLevelSelect()
        {
            levelSelectPanel = UIFactory.CreateFullScreen(canvas.transform, "LevelSelectPanel", new Color(0f, 0f, 0f, 0f), false).gameObject;

            UIFactory.CreateText(levelSelectPanel.transform, "Title", "SELECT ZONE", 64, UIFactory.TitleColor,
                new Vector2(0, 36), new Vector2(1200, 80), TextAnchor.MiddleCenter, FontStyle.Bold);
            levelCoinsText = UIFactory.CreateText(levelSelectPanel.transform, "LevelCoins", "Coins: 0", 30, UIFactory.GoldColor,
                new Vector2(0, 116), new Vector2(1200, 42));

            levelButtons.Clear();
            for (int i = 0; i < 10; i++)
            {
                int index = i;
                float x = i % 2 == 0 ? -370f : 370f;
                float y = 176f + (i / 2) * 128f;
                Button button = UIFactory.CreateButton(levelSelectPanel.transform, "LevelButton_" + (i + 1), "Zone " + (i + 1),
                    new Vector2(x, y), new Vector2(690, 106), () => OnLevelClicked(index), UIFactory.ButtonColor, 26);
                levelButtons.Add(button);
            }

            UIFactory.CreateButton(levelSelectPanel.transform, "LevelSelectBackButton", "Back", new Vector2(0, 924), new Vector2(360, 68),
                () => ShowPanel(homePanel), UIFactory.ButtonQuiet, 30);
        }

        private void OnLevelClicked(int index)
        {
            SaveData save = SaveSystem.Current;
            if (index >= save.unlockedLevelCount)
            {
                AudioManager.PlayUi(AudioId.UiLocked);
                levelCoinsText.text = "Zone " + (index + 1) + " is locked - clear the previous zone first.";
                return;
            }

            AudioManager.PlayUi(AudioId.UiLevelSelect);
            GameSession.SelectedLevelIndex = index;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Gameplay");
        }

        private void RefreshLevels()
        {
            SaveData save = SaveSystem.Current;
            levelCoinsText.text = "Coins: " + save.coins + "   |   Clear a zone to unlock the next one";

            int count = Mathf.Min(levelButtons.Count, database.levels.Count);
            for (int i = 0; i < levelButtons.Count; i++)
            {
                Button button = levelButtons[i];
                if (i >= count)
                {
                    button.gameObject.SetActive(false);
                    continue;
                }
                LevelData data = database.levels[i];
                bool unlocked = i < save.unlockedLevelCount;
                button.interactable = unlocked;
                button.image.color = unlocked ? UIFactory.ButtonColor : UIFactory.ButtonQuiet;
                string label = unlocked
                    ? (i + 1) + ". " + data.displayName + "\nBest score: " + save.bestScores[i] + "   |   Reward: " + data.rewardCoins + " coins"
                    : "ZONE " + (i + 1) + " - LOCKED\nClear the previous zone to unlock";
                UIFactory.SetLabel(button, label);
            }
        }

        // ============================================================
        //  SHOP (4 ScriptableObject upgrades)
        // ============================================================
        private void BuildShop()
        {
            shopPanel = UIFactory.CreateFullScreen(canvas.transform, "ShopPanel", new Color(0f, 0f, 0f, 0f), false).gameObject;

            UIFactory.CreateText(shopPanel.transform, "Title", "SHOP - UPGRADES", 64, UIFactory.TitleColor,
                new Vector2(0, 36), new Vector2(1200, 80), TextAnchor.MiddleCenter, FontStyle.Bold);
            shopCoinsText = UIFactory.CreateText(shopPanel.transform, "ShopCoins", "Coins: 0", 32, UIFactory.GoldColor,
                new Vector2(0, 116), new Vector2(1200, 44));

            shopInfoTexts.Clear();
            shopBuyButtons.Clear();
            for (int i = 0; i < database.upgrades.Count && i < 4; i++)
            {
                int index = i;
                Image row = UIFactory.CreateImage(shopPanel.transform, "UpgradeRow_" + (i + 1), UIFactory.RowColor,
                    new Vector2(0, 180 + i * 150), new Vector2(1220, 132));
                Text info = UIFactory.CreateText(row.transform, "Info", "", 27, UIFactory.TextColor,
                    new Vector2(-200, 18), new Vector2(740, 96), TextAnchor.MiddleLeft);
                Button buy = UIFactory.CreateButton(row.transform, "BuyButton", "Buy", new Vector2(410, 32), new Vector2(330, 68),
                    () => OnBuyUpgrade(index), UIFactory.ButtonAccent, 26, AudioId.UiInsufficient,
                    () => ShopService.GetUpgradeLevel(index) >= database.upgrades[index].maxLevel ? AudioId.UiLocked : AudioId.UiInsufficient);
                shopInfoTexts.Add(info);
                shopBuyButtons.Add(buy);
            }

            shopMessageText = UIFactory.CreateText(shopPanel.transform, "ShopMessage", "", 28, UIFactory.GoldColor,
                new Vector2(0, 800), new Vector2(1220, 44));
            UIFactory.CreateButton(shopPanel.transform, "ShopBackButton", "Back", new Vector2(0, 880), new Vector2(360, 68),
                () => ShowPanel(homePanel), UIFactory.ButtonQuiet, 30);
        }

        private void OnBuyUpgrade(int index)
        {
            bool maxed = index >= 0 && index < database.upgrades.Count &&
                ShopService.GetUpgradeLevel(index) >= database.upgrades[index].maxLevel;

            string message;
            bool bought = ShopService.TryBuyUpgrade(index, database, out message);
            shopMessageText.text = message;

            if (bought) AudioManager.PlayUi(AudioId.UiPurchase);
            else if (maxed) AudioManager.PlayUi(AudioId.UiLocked);
            else AudioManager.PlayUi(AudioId.UiInsufficient);

            RefreshAll();
        }

        private void RefreshShop()
        {
            SaveData save = SaveSystem.Current;
            shopCoinsText.text = "Coins: " + save.coins;

            for (int i = 0; i < shopInfoTexts.Count; i++)
            {
                UpgradeData upgrade = database.upgrades[i];
                int level = ShopService.GetUpgradeLevel(i);
                bool isMax = level >= upgrade.maxLevel;
                shopInfoTexts[i].text = upgrade.displayName + "   (Level " + level + " / " + upgrade.maxLevel + ")\n" + upgrade.effectText;

                Button buy = shopBuyButtons[i];
                if (isMax)
                {
                    UIFactory.SetLabel(buy, "MAX LEVEL");
                    buy.interactable = false;
                }
                else
                {
                    int cost = upgrade.GetCost(level);
                    UIFactory.SetLabel(buy, "Buy  " + cost + " coins");
                    buy.interactable = save.coins >= cost;
                }
            }
        }

        // ============================================================
        //  HANGAR (3 ScriptableObject jetpack designs)
        // ============================================================
        private void BuildHangar()
        {
            hangarPanel = UIFactory.CreateFullScreen(canvas.transform, "HangarPanel", new Color(0f, 0f, 0f, 0f), false).gameObject;

            UIFactory.CreateText(hangarPanel.transform, "Title", "JETPACK HANGAR", 64, UIFactory.TitleColor,
                new Vector2(0, 36), new Vector2(1200, 80), TextAnchor.MiddleCenter, FontStyle.Bold);
            hangarCoinsText = UIFactory.CreateText(hangarPanel.transform, "HangarCoins", "Coins: 0", 32, UIFactory.GoldColor,
                new Vector2(0, 116), new Vector2(1200, 44));

            hangarIcons.Clear();
            hangarNameTexts.Clear();
            hangarDescTexts.Clear();
            hangarStatusTexts.Clear();
            hangarActionButtons.Clear();

            int count = Mathf.Min(3, database.jetpacks.Count);
            for (int i = 0; i < count; i++)
            {
                int index = i;
                float x = count == 1 ? 0f : Mathf.Lerp(-430f, 430f, (float)i / (count - 1));
                Image card = UIFactory.CreateImage(hangarPanel.transform, "JetpackCard_" + (i + 1), UIFactory.RowColor,
                    new Vector2(x, 184), new Vector2(390, 560));

                Image icon = UIFactory.CreateSpriteImage(card.transform, "Icon", null, Color.white, new Vector2(0, 36), new Vector2(170, 140));
                Text nameText = UIFactory.CreateText(card.transform, "Name", "Jetpack", 32, UIFactory.TextColor,
                    new Vector2(0, 196), new Vector2(350, 44), TextAnchor.MiddleCenter, FontStyle.Bold);
                Text descText = UIFactory.CreateText(card.transform, "Description", "", 22, UIFactory.DimColor,
                    new Vector2(0, 244), new Vector2(340, 100), TextAnchor.UpperCenter);
                Text statusText = UIFactory.CreateText(card.transform, "Status", "", 24, UIFactory.GoldColor,
                    new Vector2(0, 356), new Vector2(350, 40), TextAnchor.MiddleCenter, FontStyle.Bold);
                Button action = UIFactory.CreateButton(card.transform, "ActionButton", "Equip", new Vector2(0, 420), new Vector2(330, 70),
                    () => OnHangarAction(index), UIFactory.ButtonAccent, 26, AudioId.UiLocked,
                    () =>
                    {
                        JetpackData jp = database.jetpacks[index];
                        return !ShopService.IsJetpackUnlocked(jp, SaveSystem.Current, database) &&
                               jp.unlockType == JetpackUnlockType.Coins
                            ? AudioId.UiInsufficient
                            : AudioId.UiLocked;
                    });

                hangarIcons.Add(icon);
                hangarNameTexts.Add(nameText);
                hangarDescTexts.Add(descText);
                hangarStatusTexts.Add(statusText);
                hangarActionButtons.Add(action);
            }

            hangarMessageText = UIFactory.CreateText(hangarPanel.transform, "HangarMessage", "", 28, UIFactory.GoldColor,
                new Vector2(0, 790), new Vector2(1300, 44));
            UIFactory.CreateButton(hangarPanel.transform, "HangarBackButton", "Back", new Vector2(0, 880), new Vector2(360, 68),
                () => ShowPanel(homePanel), UIFactory.ButtonQuiet, 30);
        }

        private void OnHangarAction(int index)
        {
            if (index < 0 || index >= database.jetpacks.Count) return;
            SaveData save = SaveSystem.Current;
            JetpackData jetpack = database.jetpacks[index];
            bool unlockedBefore = ShopService.IsJetpackUnlocked(jetpack, save, database);
            bool success;
            string message;

            if (unlockedBefore)
            {
                success = ShopService.EquipJetpack(jetpack, database);
                message = success ? jetpack.displayName + " equipped!" : "Could not equip " + jetpack.displayName + ".";
            }
            else if (ShopService.TryUnlockJetpack(jetpack, database, out message))
            {
                success = ShopService.EquipJetpack(jetpack, database);
                if (success) message = jetpack.displayName + " unlocked and equipped!";
            }
            else
            {
                success = false;
            }

            hangarMessageText.text = message;

            if (success)
                AudioManager.PlayUi(unlockedBefore ? AudioId.UiLevelSelect : AudioId.UiUnlock);
            else
                AudioManager.PlayUi(jetpack.unlockType == JetpackUnlockType.Coins ? AudioId.UiInsufficient : AudioId.UiLocked);

            RefreshAll();
        }

        private void RefreshHangar()
        {
            SaveData save = SaveSystem.Current;
            hangarCoinsText.text = "Coins: " + save.coins;

            for (int i = 0; i < hangarNameTexts.Count && i < database.jetpacks.Count; i++)
            {
                JetpackData jetpack = database.jetpacks[i];
                bool unlocked = ShopService.IsJetpackUnlocked(jetpack, save, database);
                bool equipped = save.selectedJetpackId == jetpack.id;

                hangarIcons[i].sprite = jetpack.worldSprite;
                hangarIcons[i].color = jetpack.tintColor;
                hangarNameTexts[i].text = jetpack.displayName;
                hangarDescTexts[i].text = jetpack.description;

                Button action = hangarActionButtons[i];
                if (equipped)
                {
                    hangarStatusTexts[i].text = "EQUIPPED";
                    hangarStatusTexts[i].color = UIFactory.GreenColor;
                    UIFactory.SetLabel(action, "Equipped");
                    action.interactable = false;
                }
                else if (unlocked)
                {
                    hangarStatusTexts[i].text = "Unlocked";
                    hangarStatusTexts[i].color = UIFactory.GreenColor;
                    UIFactory.SetLabel(action, "Equip");
                    action.interactable = true;
                }
                else if (jetpack.unlockType == JetpackUnlockType.Coins)
                {
                    hangarStatusTexts[i].text = "Price: " + jetpack.price + " coins";
                    hangarStatusTexts[i].color = UIFactory.GoldColor;
                    UIFactory.SetLabel(action, "Buy  " + jetpack.price + " coins");
                    action.interactable = save.coins >= jetpack.price;
                }
                else
                {
                    hangarStatusTexts[i].text = "Reward: clear Zone " + jetpack.requiredLevelNumber;
                    hangarStatusTexts[i].color = UIFactory.GoldColor;
                    UIFactory.SetLabel(action, "Locked");
                    action.interactable = false;
                }
            }
        }

        // ============================================================
        //  LEADERBOARD (online + offline fallback)
        // ============================================================
        private void BuildLeaderboard()
        {
            leaderboardPanel = UIFactory.CreateFullScreen(canvas.transform, "LeaderboardPanel", new Color(0f, 0f, 0f, 0f), false).gameObject;

            UIFactory.CreateText(leaderboardPanel.transform, "Title", "GLOBAL LEADERBOARD", 64, UIFactory.TitleColor,
                new Vector2(0, 36), new Vector2(1200, 80), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.CreateText(leaderboardPanel.transform, "Subtitle", "Live online scores - offline mode shows the last saved board", 26, UIFactory.DimColor,
                new Vector2(0, 116), new Vector2(1400, 40));

            UIFactory.CreateText(leaderboardPanel.transform, "NameLabel", "Pilot name:", 28, UIFactory.TextColor,
                new Vector2(-250, 172), new Vector2(240, 50), TextAnchor.MiddleRight);
            nameField = UIFactory.CreateInputField(leaderboardPanel.transform, "NameField", new Vector2(30, 172), new Vector2(320, 50));
            nameField.text = SaveSystem.Current.playerName;
            UIFactory.CreateButton(leaderboardPanel.transform, "SaveNameButton", "Save Name", new Vector2(310, 172), new Vector2(220, 50),
                OnSaveNameClicked, UIFactory.ButtonQuiet, 24);

            leaderboardListText = UIFactory.CreateText(leaderboardPanel.transform, "LeaderboardList", "", 32, UIFactory.TextColor,
                new Vector2(0, 246), new Vector2(1200, 420), TextAnchor.UpperCenter);
            leaderboardListText.lineSpacing = 1.15f;

            leaderboardStatusText = UIFactory.CreateText(leaderboardPanel.transform, "LeaderboardStatus", "Press Refresh to load the leaderboard.", 26, UIFactory.GoldColor,
                new Vector2(0, 676), new Vector2(1500, 64), TextAnchor.MiddleCenter);

            UIFactory.CreateButton(leaderboardPanel.transform, "RefreshButton", "Refresh", new Vector2(-420, 776), new Vector2(340, 72),
                OnRefreshLeaderboardClicked, UIFactory.ButtonColor, 28);
            UIFactory.CreateButton(leaderboardPanel.transform, "SubmitBestButton", "Submit My Best", new Vector2(0, 776), new Vector2(380, 72),
                OnSubmitBestClicked, UIFactory.ButtonAccent, 28);
            UIFactory.CreateButton(leaderboardPanel.transform, "LeaderboardBackButton", "Back", new Vector2(420, 776), new Vector2(340, 72),
                () => ShowPanel(homePanel), UIFactory.ButtonQuiet, 28);

            leaderboardListText.text = "Press Refresh to load the global leaderboard.";
        }

        private void OnSaveNameClicked()
        {
            string cleaned = LeaderboardService.CleanName(nameField.text);
            nameField.text = cleaned;
            SaveSystem.Current.playerName = cleaned;
            SaveSystem.Save();
            leaderboardStatusText.text = "Pilot name saved: " + cleaned;
        }

        private void OnRefreshLeaderboardClicked()
        {
            RefreshLeaderboard();
        }

        private void OnSubmitBestClicked()
        {
            if (leaderboardBusy) return;

            string cleaned = LeaderboardService.CleanName(nameField.text);
            nameField.text = cleaned;
            SaveSystem.Current.playerName = cleaned;
            SaveSystem.Save();

            int best = 0;
            for (int i = 0; i < SaveSystem.Current.bestScores.Length; i++)
                best = Mathf.Max(best, SaveSystem.Current.bestScores[i]);

            if (best <= 0)
            {
                leaderboardStatusText.text = "No score yet - clear at least one zone first!";
                return;
            }

            leaderboardBusy = true;
            leaderboardStatusText.text = "Submitting best score (" + best + ") as " + cleaned + "...";
            LeaderboardService.SubmitScore(this, database.onlineConfig, cleaned, best, result =>
            {
                leaderboardStatusText.text = result.message;
                leaderboardBusy = false;
                if (result.success) RefreshLeaderboard();
            });
        }

        private void RefreshLeaderboard()
        {
            if (leaderboardBusy) return;
            leaderboardBusy = true;
            leaderboardStatusText.text = "Loading leaderboard...";

            LeaderboardService.Fetch(this, database.onlineConfig, result =>
            {
                ShowLeaderboardResult(result);

                // After fetching, try to upload any scores that were saved while offline.
                LeaderboardService.SyncPending(this, database.onlineConfig, synced =>
                {
                    leaderboardBusy = false;
                    if (synced > 0)
                    {
                        leaderboardStatusText.text = "Uploaded " + synced + " queued score(s). Refreshing...";
                        RefreshLeaderboard();
                    }
                });
            });
        }

        private void ShowLeaderboardResult(OnlineResult result)
        {
            leaderboardStatusText.text = result.message;

            if (result.entries == null || result.entries.Count == 0)
            {
                leaderboardListText.text = "(no scores to show yet)";
                return;
            }

            int max = database.onlineConfig != null ? database.onlineConfig.maxEntriesShown : 10;
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < result.entries.Count && i < max; i++)
            {
                ScoreEntry entry = result.entries[i];
                builder.Append((i + 1).ToString().PadLeft(2)).Append(".   ").Append(entry.name).Append("   -   ").Append(entry.score).Append('\n');
            }
            leaderboardListText.text = builder.ToString();

            int pending = SaveSystem.Current.pendingScores.Count;
            if (pending > 0 && !result.success)
                leaderboardStatusText.text = result.message + " | " + pending + " score(s) waiting to upload";
        }

        // ============================================================
        //  Shared refresh / panel switching
        // ============================================================
        private void ShowPanel(GameObject target)
        {
            homePanel.SetActive(target == homePanel);
            levelSelectPanel.SetActive(target == levelSelectPanel);
            shopPanel.SetActive(target == shopPanel);
            hangarPanel.SetActive(target == hangarPanel);
            leaderboardPanel.SetActive(target == leaderboardPanel);
            shopMessageText.text = "";
            hangarMessageText.text = "";
            AudioManager.PlayMusic(target == shopPanel || target == hangarPanel ? MusicTrack.Shop : MusicTrack.Menu);
            RefreshAll();
            if (target == leaderboardPanel) RefreshLeaderboard();
        }

        private void RefreshAll()
        {
            SaveData save = SaveSystem.Current;
            homeCoinsText.text = "Coins: " + save.coins;
            RefreshLevels();
            RefreshShop();
            RefreshHangar();
        }
    }
}
