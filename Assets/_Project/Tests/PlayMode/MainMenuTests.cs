using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceAdventure.Tests
{
    /// <summary>Clicks the real runtime-built menu buttons to prove the UI is wired.</summary>
    public class MainMenuTests : PlayModeTestBase
    {
        private static Button FindButton(string name)
        {
            GameObject go = GameObject.Find(name);
            Assert.IsNotNull(go, "Button '" + name + "' not found (is its panel active?)");
            Button button = go.GetComponent<Button>();
            Assert.IsNotNull(button, "'" + name + "' has no Button component");
            return button;
        }

        private static Button ChildButton(string parentName, string childName)
        {
            GameObject parent = GameObject.Find(parentName);
            Assert.IsNotNull(parent, "Parent '" + parentName + "' not found");
            Transform child = parent.transform.Find(childName);
            Assert.IsNotNull(child, "'" + parentName + "/" + childName + "' not found");
            return child.GetComponent<Button>();
        }

        [UnityTest]
        public IEnumerator MainMenu_BuildsAllPanels_AndNavigatesBetweenThem()
        {
            yield return LoadSceneAndWait("MainMenu");

            Assert.IsNotNull(Object.FindAnyObjectByType<MainMenuUI>(), "MainMenuUI should exist in the scene");
            Assert.IsNotNull(GameObject.Find("HomePanel"), "Home panel should be visible first");
            Assert.IsNull(GameObject.Find("ShopPanel"), "Shop panel should be hidden first");

            // Home -> Play -> Level Select
            FindButton("PlayButton").onClick.Invoke();
            yield return null;
            Assert.IsNotNull(GameObject.Find("LevelSelectPanel"), "Play should open Level Select");
            Assert.IsNull(GameObject.Find("HomePanel"), "Home should hide when Level Select opens");

            int levelButtons = 0;
            int interactable = 0;
            for (int i = 1; i <= 10; i++)
            {
                GameObject go = GameObject.Find("LevelButton_" + i);
                if (go == null) continue;
                levelButtons++;
                if (go.GetComponent<Button>().interactable) interactable++;
            }
            Assert.AreEqual(10, levelButtons, "Level Select should show 10 zone buttons");
            Assert.AreEqual(1, interactable, "Fresh save should only unlock Zone 1");

            // Back -> Home
            FindButton("LevelSelectBackButton").onClick.Invoke();
            yield return null;
            Assert.IsNotNull(GameObject.Find("HomePanel"), "Back should return to Home");

            // Home -> Shop -> 4 upgrade rows -> Back
            FindButton("ShopButton").onClick.Invoke();
            yield return null;
            Assert.IsNotNull(GameObject.Find("ShopPanel"), "Shop button should open the Shop");
            for (int i = 1; i <= 4; i++)
                Assert.IsNotNull(GameObject.Find("UpgradeRow_" + i), "Upgrade row " + i + " is missing");
            Assert.IsNotNull(GameObject.Find("ShopMessage"), "Shop message line is missing");
            FindButton("ShopBackButton").onClick.Invoke();
            yield return null;
            Assert.IsNotNull(GameObject.Find("HomePanel"));

            // Home -> Hangar -> 3 jetpack cards -> Back
            FindButton("HangarButton").onClick.Invoke();
            yield return null;
            Assert.IsNotNull(GameObject.Find("HangarPanel"), "Hangar button should open the Hangar");
            for (int i = 1; i <= 3; i++)
                Assert.IsNotNull(GameObject.Find("JetpackCard_" + i), "Jetpack card " + i + " is missing");
            FindButton("HangarBackButton").onClick.Invoke();
            yield return null;
            Assert.IsNotNull(GameObject.Find("HomePanel"));

            // Home -> Leaderboard panel (the network flow itself is covered in LeaderboardTests)
            FindButton("LeaderboardButton").onClick.Invoke();
            yield return null;
            Assert.IsNotNull(GameObject.Find("LeaderboardPanel"), "Leaderboard button should open the Leaderboard");
            Assert.IsNotNull(GameObject.Find("NameField"), "Pilot name field is missing");
            Assert.IsNotNull(GameObject.Find("RefreshButton"));
            Assert.IsNotNull(GameObject.Find("SubmitBestButton"));
            Assert.IsNotNull(GameObject.Find("LeaderboardBackButton"));
            Assert.IsNotNull(GameObject.Find("LeaderboardList"));
        }

        [UnityTest]
        public IEnumerator MainMenu_ShopBuyButton_UpgradesAndPersists()
        {
            SaveSystem.Current.coins = 100;
            SaveSystem.Save();
            yield return LoadSceneAndWait("MainMenu");

            FindButton("ShopButton").onClick.Invoke();
            yield return null;

            Button buy = ChildButton("UpgradeRow_1", "BuyButton");
            Assert.IsTrue(buy.interactable, "Fuel Tank costs 30 and we have 100 coins");
            buy.onClick.Invoke();
            yield return null;

            Assert.AreEqual(1, SaveSystem.Current.upgradeLevels[0], "Clicking Buy should raise Fuel Tank to level 1");
            Assert.AreEqual(70, SaveSystem.Current.coins, "30 coins should be deducted");
            Assert.IsTrue(buy.interactable, "Level 2 costs 50 and 70 coins remain");

            buy.onClick.Invoke();
            yield return null;
            Assert.AreEqual(2, SaveSystem.Current.upgradeLevels[0]);
            Assert.AreEqual(20, SaveSystem.Current.coins, "50 more coins should be deducted");
            Assert.IsFalse(buy.interactable, "Level 3 costs 70 and only 20 coins remain");

            SaveData reloaded = SaveSystem.Load();
            Assert.AreEqual(2, reloaded.upgradeLevels[0], "The purchase must be persisted in PlayerPrefs");
            Assert.AreEqual(20, reloaded.coins);
        }

        [UnityTest]
        public IEnumerator MainMenu_Hangar_ButtonsFollowUnlockRules()
        {
            SaveSystem.Current.coins = 40;
            SaveSystem.Save();
            yield return LoadSceneAndWait("MainMenu");

            FindButton("HangarButton").onClick.Invoke();
            yield return null;

            Assert.IsFalse(ChildButton("JetpackCard_1", "ActionButton").interactable, "Scout is already equipped");
            Assert.IsFalse(ChildButton("JetpackCard_2", "ActionButton").interactable, "Comet costs 150 coins, only 40 owned");
            Assert.IsFalse(ChildButton("JetpackCard_3", "ActionButton").interactable, "Void is locked until Zone 10 is cleared");

            // Give enough coins, reopen the panel so the buttons refresh.
            SaveSystem.Current.coins = 200;
            SaveSystem.Save();
            FindButton("HangarBackButton").onClick.Invoke();
            yield return null;
            FindButton("HangarButton").onClick.Invoke();
            yield return null;

            Button comet = ChildButton("JetpackCard_2", "ActionButton");
            Assert.IsTrue(comet.interactable, "Comet should be buyable with 200 coins");
            comet.onClick.Invoke();
            yield return null;

            Assert.AreEqual(50, SaveSystem.Current.coins, "Comet should cost 150 coins");
            Assert.AreEqual("comet", SaveSystem.Current.selectedJetpackId, "The bought jetpack should be equipped");
            Assert.IsTrue(SaveSystem.Current.unlockedJetpacks.Contains("comet"));

            Assert.IsFalse(ChildButton("JetpackCard_2", "ActionButton").interactable, "Comet is now equipped");
            Button scout = ChildButton("JetpackCard_1", "ActionButton");
            Assert.IsTrue(scout.interactable, "Scout can be re-equipped for free");
            scout.onClick.Invoke();
            yield return null;
            Assert.AreEqual("scout", SaveSystem.Current.selectedJetpackId, "Clicking Scout should equip it again");
        }

        [UnityTest]
        public IEnumerator MainMenu_SelectUnlockedZone_LoadsGameplayWithThatZone()
        {
            SaveSystem.Current.unlockedLevelCount = 3;
            SaveSystem.Save();
            yield return LoadSceneAndWait("MainMenu");

            FindButton("PlayButton").onClick.Invoke();
            yield return null;

            Button zone3 = FindButton("LevelButton_3");
            Assert.IsTrue(zone3.interactable, "Zone 3 should be unlocked");
            GameSession.SelectedLevelIndex = -1;
            zone3.onClick.Invoke();

            // SceneManager.LoadScene activates the new scene at the end of the frame.
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.1f);

            Assert.AreEqual("Gameplay", SceneManager.GetActiveScene().name, "Clicking a zone should load Gameplay");
            Assert.IsNotNull(LevelManager.Instance, "Gameplay scene should have an active LevelManager");
            Assert.AreEqual(2, LevelManager.Instance.LevelIndex, "Zone 3 (index 2) should be running");
            Assert.AreEqual(3, LevelManager.Instance.CurrentLevel.levelNumber);
            Assert.AreEqual(RunState.Playing, LevelManager.Instance.State);
        }
    }
}
