using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace SpaceAdventure
{
    /// <summary>
    /// Online leaderboard over a simple REST JSON document (GET to read, PUT to replace).
    /// Offline handling: last successful board is cached in PlayerPrefs; failed submissions are
    /// queued in the save file and uploaded automatically the next time the server is reachable.
    /// </summary>
    public static class LeaderboardService
    {
        public static void Fetch(MonoBehaviour runner, OnlineConfig config, Action<OnlineResult> onDone)
        {
            if (runner == null)
            {
                if (onDone != null) onDone(Failure("Leaderboard runner missing."));
                return;
            }
            runner.StartCoroutine(FetchRoutine(config, onDone));
        }

        public static void SubmitScore(MonoBehaviour runner, OnlineConfig config, string playerName, int score, Action<OnlineResult> onDone)
        {
            if (runner == null)
            {
                if (onDone != null) onDone(Failure("Leaderboard runner missing."));
                return;
            }
            runner.StartCoroutine(SubmitRoutine(config, CleanName(playerName), score, onDone));
        }

        /// <summary>Tries to upload scores that were queued while offline. Calls onDone(uploadedCount).</summary>
        public static void SyncPending(MonoBehaviour runner, OnlineConfig config, Action<int> onDone)
        {
            if (runner == null)
            {
                if (onDone != null) onDone(0);
                return;
            }
            runner.StartCoroutine(SyncPendingRoutine(config, onDone));
        }

        // ---------------- coroutines ----------------

        private static IEnumerator FetchRoutine(OnlineConfig config, Action<OnlineResult> onDone)
        {
            OnlineResult result = null;

            if (config == null)
            {
                result = Failure("Leaderboard is not configured.");
            }
            else if (IsOffline(config))
            {
                result = CachedResult(config, "Offline - showing cached leaderboard");
            }
            else
            {
                using (UnityWebRequest request = UnityWebRequest.Get(config.apiUrl))
                {
                    request.timeout = TimeoutOf(config);
                    request.SetRequestHeader("Accept", "application/json");
                    yield return request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        LeaderboardDocument document = null;
                        try
                        {
                            document = JsonUtility.FromJson<LeaderboardDocument>(request.downloadHandler.text);
                        }
                        catch (Exception)
                        {
                            document = null;
                        }

                        if (document != null && document.data != null && document.data.scores != null)
                        {
                            SortDescending(document.data.scores);
                            CacheEntries(config, document.data.scores);
                            result = new OnlineResult
                            {
                                success = true,
                                fromCache = false,
                                message = "Live leaderboard (" + document.data.scores.Count + " entries)",
                                entries = document.data.scores
                            };
                        }
                        else
                        {
                            result = CachedResult(config, "Server reply was not understood - showing cached leaderboard");
                        }
                    }
                    else
                    {
                        result = CachedResult(config, "Offline or server unreachable - showing cached leaderboard");
                    }
                }
            }

            if (onDone != null) onDone(result);
        }

        private static IEnumerator SubmitRoutine(OnlineConfig config, string playerName, int score, Action<OnlineResult> onDone)
        {
            OnlineResult result = null;

            if (score <= 0)
            {
                result = Failure("Clear a zone first to get a score.");
            }
            else if (config == null)
            {
                result = Failure("Leaderboard is not configured.");
            }
            else if (IsOffline(config))
            {
                QueuePending(playerName, score);
                result = Queued("Offline - score saved locally and will upload automatically.");
            }
            else
            {
                bool uploaded = false;
                yield return UploadRoutine(config, playerName, score, (ok, message) => { uploaded = ok; });

                if (uploaded)
                {
                    result = new OnlineResult
                    {
                        success = true,
                        message = "Score " + score + " submitted for " + playerName + "!"
                    };
                }
                else
                {
                    QueuePending(playerName, score);
                    result = Queued("Server unreachable - score saved locally and will upload automatically.");
                }
            }

            if (onDone != null) onDone(result);
        }

        private static IEnumerator UploadRoutine(OnlineConfig config, string playerName, int score, Action<bool, string> onDone)
        {
            // 1. Download the current document.
            List<ScoreEntry> entries = null;
            using (UnityWebRequest get = UnityWebRequest.Get(config.apiUrl))
            {
                get.timeout = TimeoutOf(config);
                get.SetRequestHeader("Accept", "application/json");
                yield return get.SendWebRequest();

                if (get.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        LeaderboardDocument document = JsonUtility.FromJson<LeaderboardDocument>(get.downloadHandler.text);
                        if (document != null && document.data != null && document.data.scores != null)
                            entries = document.data.scores;
                    }
                    catch (Exception)
                    {
                        entries = null;
                    }
                }
            }

            if (entries == null)
            {
                if (onDone != null) onDone(false, "Could not read the leaderboard.");
                yield break;
            }

            // 2. Add the new score, sort and keep only the best entries.
            entries.Add(new ScoreEntry { name = playerName, score = score });
            SortDescending(entries);
            if (entries.Count > config.maxEntriesStored)
                entries.RemoveRange(config.maxEntriesStored, entries.Count - config.maxEntriesStored);

            // 3. Upload the updated document.
            LeaderboardDocument outgoing = new LeaderboardDocument
            {
                name = config.documentName,
                data = new LeaderboardPayload { scores = entries }
            };
            bool uploaded = false;
            using (UnityWebRequest put = UnityWebRequest.Put(config.apiUrl, JsonUtility.ToJson(outgoing)))
            {
                put.timeout = TimeoutOf(config);
                put.SetRequestHeader("Content-Type", "application/json");
                put.SetRequestHeader("Accept", "application/json");
                yield return put.SendWebRequest();
                uploaded = put.result == UnityWebRequest.Result.Success;
            }

            if (uploaded) CacheEntries(config, entries);
            if (onDone != null) onDone(uploaded, uploaded ? "Uploaded." : "Upload failed.");
        }

        private static IEnumerator SyncPendingRoutine(OnlineConfig config, Action<int> onDone)
        {
            int synced = 0;

            if (config != null && !IsOffline(config))
            {
                SaveData save = SaveSystem.EnsureLoaded();
                while (save.pendingScores.Count > 0)
                {
                    PendingScore pending = save.pendingScores[0];
                    bool uploaded = false;
                    yield return UploadRoutine(config, pending.playerName, pending.score, (ok, message) => { uploaded = ok; });
                    if (!uploaded) break;

                    save.pendingScores.RemoveAt(0);
                    SaveSystem.Save();
                    synced++;
                }
            }

            if (onDone != null) onDone(synced);
        }

        // ---------------- helpers ----------------

        private static bool IsOffline(OnlineConfig config)
        {
            if (config.simulateOffline) return true;
            return Application.internetReachability == NetworkReachability.NotReachable;
        }

        private static int TimeoutOf(OnlineConfig config)
        {
            return Mathf.Max(1, config.timeoutSeconds);
        }

        private static void QueuePending(string playerName, int score)
        {
            SaveData save = SaveSystem.EnsureLoaded();
            for (int i = 0; i < save.pendingScores.Count; i++)
            {
                if (save.pendingScores[i].playerName == playerName && save.pendingScores[i].score == score)
                    return; // already queued
            }
            save.pendingScores.Add(new PendingScore { playerName = playerName, score = score });
            SaveSystem.Save();
        }

        private static void CacheEntries(OnlineConfig config, List<ScoreEntry> entries)
        {
            LeaderboardPayload payload = new LeaderboardPayload { scores = entries };
            PlayerPrefs.SetString(config.cacheKey, JsonUtility.ToJson(payload));
            PlayerPrefs.SetString(config.cacheKey + "_time", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'"));
            PlayerPrefs.Save();
        }

        private static OnlineResult CachedResult(OnlineConfig config, string message)
        {
            if (PlayerPrefs.HasKey(config.cacheKey))
            {
                try
                {
                    LeaderboardPayload payload = JsonUtility.FromJson<LeaderboardPayload>(PlayerPrefs.GetString(config.cacheKey));
                    if (payload != null && payload.scores != null)
                    {
                        SortDescending(payload.scores);
                        string savedAt = PlayerPrefs.GetString(config.cacheKey + "_time", "");
                        string suffix = string.IsNullOrEmpty(savedAt) ? "" : " (cached " + savedAt + ")";
                        return new OnlineResult
                        {
                            success = false,
                            fromCache = true,
                            message = message + suffix,
                            entries = payload.scores
                        };
                    }
                }
                catch (Exception)
                {
                    // Fall through to the "no cache" result below.
                }
            }

            return new OnlineResult
            {
                success = false,
                fromCache = false,
                message = "Offline - no cached leaderboard yet. Connect once to download it.",
                entries = new List<ScoreEntry>()
            };
        }

        private static OnlineResult Failure(string message)
        {
            return new OnlineResult { success = false, message = message, entries = new List<ScoreEntry>() };
        }

        private static OnlineResult Queued(string message)
        {
            return new OnlineResult { success = false, queued = true, message = message, entries = new List<ScoreEntry>() };
        }

        private static void SortDescending(List<ScoreEntry> entries)
        {
            entries.Sort((a, b) => b.score.CompareTo(a.score));
        }

        public static string CleanName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Cadet";
            string[] parts = raw.Trim().Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            string cleaned = string.Join(" ", parts);
            if (cleaned.Length > 14) cleaned = cleaned.Substring(0, 14);
            return string.IsNullOrEmpty(cleaned) ? "Cadet" : cleaned;
        }
    }
}
