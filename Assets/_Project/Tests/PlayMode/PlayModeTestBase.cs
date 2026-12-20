using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SpaceAdventure.Tests
{
    /// <summary>
    /// Shared helpers for the PlayMode tests. Every test starts from a clean save file and
    /// normal time scale so tests do not leak state into each other.
    /// </summary>
    public abstract class PlayModeTestBase
    {
        private static GameDatabase cachedDatabase;

        public static GameDatabase Db
        {
            get
            {
#if UNITY_EDITOR
                if (cachedDatabase == null)
                    cachedDatabase = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/_Project/Data/GameDatabase.asset");
#endif
                return cachedDatabase;
            }
        }

        [SetUp]
        public virtual void SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.ResetAll();
            AudioManager.ResetForTests();
            GameSession.SelectedLevelIndex = 0;
            GameSession.OpenLevelSelectOnLoad = false;
            GameSession.LastRunWon = false;
            GameSession.LastEarnedCoins = 0;
            GameSession.LastScore = 0;
            PlayerPrefs.DeleteKey("test_lb_cache_nocache");
            PlayerPrefs.DeleteKey("test_lb_cache_cached");
            PlayerPrefs.DeleteKey("test_lb_cache_unreachable");
            Assert.IsNotNull(Db, "GameDatabase asset is missing. Run Space Adventure > Emergency Build first.");
        }

        [UnityTearDown]
        public virtual IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return null;
        }

        /// <summary>Loads one of the two game scenes and waits until Awake/Start have finished.</summary>
        public static IEnumerator LoadSceneAndWait(string sceneName)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            yield return null;                       // scene activates at the end of this frame
            yield return null;                       // Awake/Start run here
            yield return new WaitForSecondsRealtime(0.1f);
        }
    }
}
