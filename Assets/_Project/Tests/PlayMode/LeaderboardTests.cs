using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpaceAdventure.Tests
{
    /// <summary>
    /// Tests the REST leaderboard service: offline cache, offline submission queue,
    /// failure fallback through a real UnityWebRequest, and the live restful-api.dev board.
    /// </summary>
    public class LeaderboardTests : PlayModeTestBase
    {
        private class RoutineRunner : MonoBehaviour { }

        private sealed class ResultBox
        {
            public OnlineResult result;
            public bool done;
        }

        private static OnlineConfig MakeConfig(string url, string cacheKey, bool simulateOffline, int timeoutSeconds = 3)
        {
            OnlineConfig config = ScriptableObject.CreateInstance<OnlineConfig>();
            config.apiUrl = url;
            config.cacheKey = cacheKey;
            config.simulateOffline = simulateOffline;
            config.timeoutSeconds = timeoutSeconds;
            config.maxEntriesShown = 10;
            config.maxEntriesStored = 25;
            config.documentName = "spaceadventure-test-board";
            return config;
        }

        private static IEnumerator Fetch(OnlineConfig config, ResultBox box)
        {
            GameObject go = new GameObject("LeaderboardTestRunner");
            RoutineRunner runner = go.AddComponent<RoutineRunner>();
            box.done = false;
            box.result = null;
            LeaderboardService.Fetch(runner, config, result => { box.result = result; box.done = true; });

            float deadline = Time.realtimeSinceStartup + config.timeoutSeconds + 10f;
            while (!box.done && Time.realtimeSinceStartup < deadline) yield return null;
            UnityEngine.Object.Destroy(go);
            Assert.IsTrue(box.done, "Leaderboard Fetch did not call back in time");
        }

        private static IEnumerator Submit(OnlineConfig config, string playerName, int score, ResultBox box)
        {
            GameObject go = new GameObject("LeaderboardTestRunner");
            RoutineRunner runner = go.AddComponent<RoutineRunner>();
            box.done = false;
            box.result = null;
            LeaderboardService.SubmitScore(runner, config, playerName, score, result => { box.result = result; box.done = true; });

            float deadline = Time.realtimeSinceStartup + config.timeoutSeconds * 2f + 12f;
            while (!box.done && Time.realtimeSinceStartup < deadline) yield return null;
            UnityEngine.Object.Destroy(go);
            Assert.IsTrue(box.done, "Leaderboard SubmitScore did not call back in time");
        }

        [Test]
        public void CleanName_DefaultsTrimsAndLimitsLength()
        {
            Assert.AreEqual("Cadet", LeaderboardService.CleanName(null));
            Assert.AreEqual("Cadet", LeaderboardService.CleanName("   "));
            Assert.AreEqual("Nova Seven", LeaderboardService.CleanName("  Nova   Seven  "));
            Assert.AreEqual(14, LeaderboardService.CleanName("Abcdefghijklmnopqrstuvwxyz").Length);
            Assert.AreEqual("Abcdefghijklmn", LeaderboardService.CleanName("Abcdefghijklmnopqrstuvwxyz"));
        }

        [UnityTest]
        public IEnumerator Offline_WithoutCache_ReportsNoCachedBoard()
        {
            OnlineConfig config = MakeConfig("https://example.invalid/board", "test_lb_cache_nocache", true);
            ResultBox box = new ResultBox();
            yield return Fetch(config, box);

            Assert.IsFalse(box.result.success);
            Assert.IsFalse(box.result.fromCache);
            Assert.AreEqual(0, box.result.entries.Count);
            StringAssert.Contains("no cached leaderboard", box.result.message.ToLowerInvariant());
            UnityEngine.Object.Destroy(config);
        }

        [UnityTest]
        public IEnumerator Offline_WithCache_ReturnsSortedCachedEntries()
        {
            const string key = "test_lb_cache_cached";
            LeaderboardPayload payload = new LeaderboardPayload();
            payload.scores.Add(new ScoreEntry { name = "Alpha", score = 10 });
            payload.scores.Add(new ScoreEntry { name = "Beta", score = 90 });
            payload.scores.Add(new ScoreEntry { name = "Gamma", score = 50 });
            PlayerPrefs.SetString(key, JsonUtility.ToJson(payload));
            PlayerPrefs.Save();

            OnlineConfig config = MakeConfig("https://example.invalid/board", key, true);
            ResultBox box = new ResultBox();
            yield return Fetch(config, box);

            Assert.IsFalse(box.result.success, "A cached result is not a live success");
            Assert.IsTrue(box.result.fromCache, "Offline mode should serve the cached board");
            Assert.AreEqual(3, box.result.entries.Count);
            Assert.AreEqual("Beta", box.result.entries[0].name);
            Assert.AreEqual("Gamma", box.result.entries[1].name);
            Assert.AreEqual("Alpha", box.result.entries[2].name);
            StringAssert.Contains("Offline", box.result.message);
            UnityEngine.Object.Destroy(config);
        }

        [UnityTest]
        public IEnumerator Offline_Submit_QueuesPendingScores_AndSkipsDuplicates()
        {
            OnlineConfig config = MakeConfig("https://example.invalid/board", "test_lb_cache_nocache", true);
            ResultBox box = new ResultBox();

            yield return Submit(config, "  Nova   Seven ", 321, box);
            Assert.IsFalse(box.result.success);
            Assert.IsTrue(box.result.queued, "Offline submission should be queued");
            Assert.AreEqual(1, SaveSystem.Current.pendingScores.Count);
            Assert.AreEqual("Nova Seven", SaveSystem.Current.pendingScores[0].playerName, "Name should be cleaned before queuing");
            Assert.AreEqual(321, SaveSystem.Current.pendingScores[0].score);
            StringAssert.Contains("saved locally", box.result.message);

            yield return Submit(config, "Nova Seven", 321, box);
            Assert.AreEqual(1, SaveSystem.Current.pendingScores.Count, "The same score must not be queued twice");

            yield return Submit(config, "Nova Seven", 500, box);
            Assert.AreEqual(2, SaveSystem.Current.pendingScores.Count, "A new score should be queued");

            // A fresh Load() reads from PlayerPrefs, proving the queue was persisted in the save.
            SaveData reloaded = SaveSystem.Load();
            Assert.AreEqual(2, reloaded.pendingScores.Count, "Queued scores must be persisted via PlayerPrefs");

            // Zero scores are rejected rather than queued.
            yield return Submit(config, "Nova Seven", 0, box);
            Assert.IsFalse(box.result.queued);
            Assert.AreEqual(2, SaveSystem.Current.pendingScores.Count);
            UnityEngine.Object.Destroy(config);
        }

        [UnityTest]
        public IEnumerator UnreachableServer_FallsBackToCache_AndQueuesSubmission()
        {
            const string key = "test_lb_cache_unreachable";
            LeaderboardPayload payload = new LeaderboardPayload();
            payload.scores.Add(new ScoreEntry { name = "Nova", score = 120 });
            payload.scores.Add(new ScoreEntry { name = "Orion", score = 450 });
            PlayerPrefs.SetString(key, JsonUtility.ToJson(payload));
            PlayerPrefs.Save();

            // Port 9 (discard) on localhost refuses connections, so this exercises the real failure path.
            OnlineConfig config = MakeConfig("http://127.0.0.1:9/objects/offline-test", key, false, 2);
            ResultBox box = new ResultBox();

            yield return Fetch(config, box);
            Assert.IsFalse(box.result.success, "Connecting to 127.0.0.1:9 must not succeed");
            Assert.IsTrue(box.result.fromCache, "A failed request should fall back to the cached board");
            Assert.AreEqual(2, box.result.entries.Count);
            Assert.AreEqual("Orion", box.result.entries[0].name, "Cached board must be sorted high-to-low");
            StringAssert.Contains("cached", box.result.message.ToLowerInvariant());

            yield return Submit(config, "OfflinePilot", 222, box);
            Assert.IsTrue(box.result.queued, "A submission against an unreachable server should be queued");
            Assert.AreEqual(1, SaveSystem.Current.pendingScores.Count);
            Assert.AreEqual("OfflinePilot", SaveSystem.Current.pendingScores[0].playerName);
            Assert.AreEqual(222, SaveSystem.Current.pendingScores[0].score);
            UnityEngine.Object.Destroy(config);
        }

        [UnityTest]
        public IEnumerator LiveLeaderboard_FetchAndSubmit_RoundTrip()
        {
            OnlineConfig config = Db.onlineConfig;
            Assert.IsNotNull(config, "GameDatabase.onlineConfig is missing");
            bool wasOffline = config.simulateOffline;
            if (wasOffline)
                Assert.Ignore("OnlineConfig.simulateOffline is true; live leaderboard test skipped.");

            ResultBox box = new ResultBox();

            // 1. Fetch the live board.
            yield return Fetch(config, box);
            Assert.IsTrue(box.result.success, "Live fetch failed: " + box.result.message);
            Assert.IsFalse(box.result.fromCache, "Live fetch must not come from cache");
            Assert.Greater(box.result.entries.Count, 0, "Live leaderboard should not be empty");
            for (int i = 1; i < box.result.entries.Count; i++)
                Assert.GreaterOrEqual(box.result.entries[i - 1].score, box.result.entries[i].score,
                    "Live entries must be sorted high-to-low");

            // 2. Submit a unique low score so the round trip can be observed without disturbing the top scores.
            const string pilot = "VivaBot";
            const int score = 88;
            yield return Submit(config, pilot, score, box);
            Assert.IsTrue(box.result.success, "Live submit failed: " + box.result.message);
            Assert.AreEqual(0, SaveSystem.Current.pendingScores.Count, "A successful submit must not queue anything locally");

            // 3. Fetch again and confirm the entry is stored on the server.
            yield return Fetch(config, box);
            Assert.IsTrue(box.result.success, "Live re-fetch failed: " + box.result.message);
            bool found = false;
            foreach (ScoreEntry entry in box.result.entries)
                if (entry.name == pilot && entry.score == score) found = true;
            Assert.IsTrue(found, "The submitted score (" + pilot + " " + score + ") should be visible on the live board");
        }
    }
}
