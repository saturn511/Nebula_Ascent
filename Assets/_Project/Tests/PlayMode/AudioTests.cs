using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceAdventure.Tests
{
    /// <summary>
    /// Covers the persistent audio service end to end: library wiring, singleton lifetime, music
    /// switching and pause behaviour, player / pickup / hazard / UI feedback, collision dedup and
    /// saved volume settings.
    /// </summary>
    public class AudioTests : PlayModeTestBase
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

        private static EventTrigger.Entry FindTrigger(GameObject go, EventTriggerType type)
        {
            EventTrigger trigger = go.GetComponent<EventTrigger>();
            Assert.IsNotNull(trigger, go.name + " should have an EventTrigger for pointer audio feedback");
            for (int i = 0; i < trigger.triggers.Count; i++)
                if (trigger.triggers[i].eventID == type) return trigger.triggers[i];
            Assert.Fail(go.name + " has no " + type + " trigger entry");
            return null;
        }

        private static void FirePointerClick(GameObject go)
        {
            EventTrigger.Entry entry = FindTrigger(go, EventTriggerType.PointerClick);
            entry.callback.Invoke(new BaseEventData(EventSystem.current));
        }

        private static void FirePointerEnter(GameObject go)
        {
            EventTrigger.Entry entry = FindTrigger(go, EventTriggerType.PointerEnter);
            entry.callback.Invoke(new BaseEventData(EventSystem.current));
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        // ============================================================
        //  Library / persistence
        // ============================================================

        [UnityTest]
        public IEnumerator AudioLibrary_HasEveryClipAndMixerParameterAssigned()
        {
            yield return LoadSceneAndWait("MainMenu");

            AudioLibrary library = Resources.Load<AudioLibrary>("AudioLibrary");
            Assert.IsNotNull(library, "Resources/AudioLibrary is missing. Run Space Adventure > Audio > Regenerate All Audio.");
            Assert.IsNotNull(AudioManager.Instance, "AudioManager should exist after scene load");
            Assert.IsNotNull(library.mixer, "AudioLibrary.mixer is not assigned");

            for (int i = 0; i < (int)AudioId.Count; i++)
            {
                AudioId id = (AudioId)i;
                AudioClip clip = library.Get(id);
                Assert.IsNotNull(clip, "AudioLibrary has no clip for " + id);
                Assert.Greater(clip.length, 0.04f, id + " clip is suspiciously short");
            }

            MusicTrack[] tracks =
            {
                MusicTrack.Menu, MusicTrack.Gameplay, MusicTrack.Shop, MusicTrack.Victory, MusicTrack.Defeat
            };
            for (int i = 0; i < tracks.Length; i++)
            {
                AudioClip clip = library.GetMusic(tracks[i]);
                Assert.IsNotNull(clip, "AudioLibrary has no music for " + tracks[i]);
                Assert.Greater(clip.length, 1.5f, tracks[i] + " music is suspiciously short");
            }

            AudioMixer mixer = library.mixer;
            AudioMixerGroup[] groups = mixer.FindMatchingGroups("Master");
            bool hasMaster = false, hasMusic = false, hasSfx = false;
            for (int i = 0; i < groups.Length; i++)
            {
                string name = groups[i].name;
                if (name == "Master") hasMaster = true;
                if (name == "Music") hasMusic = true;
                if (name == "SFX") hasSfx = true;
            }
            Assert.IsTrue(hasMaster, "Mixer needs a Master group");
            Assert.IsTrue(hasMusic, "Mixer needs a Music group");
            Assert.IsTrue(hasSfx, "Mixer needs an SFX group");

            float value;
            Assert.IsTrue(mixer.GetFloat("MasterVolume", out value), "Mixer parameter MasterVolume is not exposed");
            Assert.IsTrue(mixer.GetFloat("MusicVolume", out value), "Mixer parameter MusicVolume is not exposed");
            Assert.IsTrue(mixer.GetFloat("SfxVolume", out value), "Mixer parameter SfxVolume is not exposed");

            // Every runtime source must be routed through a mixer group.
            AudioSource[] sources = AudioManager.Instance.GetComponentsInChildren<AudioSource>(true);
            Assert.GreaterOrEqual(sources.Length, 17, "Expected 2 music, 14 SFX and 1 thrust source");
            for (int i = 0; i < sources.Length; i++)
                Assert.IsNotNull(sources[i].outputAudioMixerGroup, sources[i].name + " is not routed to the AudioMixer");
        }

        [UnityTest]
        public IEnumerator AudioManager_IsUnique_AndSurvivesSceneChanges()
        {
            yield return LoadSceneAndWait("MainMenu");

            AudioManager first = AudioManager.Instance;
            Assert.IsNotNull(first, "AudioManager should be created automatically");
            Assert.AreEqual("DontDestroyOnLoad", first.gameObject.scene.name, "AudioManager must live in DontDestroyOnLoad");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioManager>(FindObjectsInactive.Include).Length,
                "There must be exactly one AudioManager");
            int sourceCount = first.GetComponentsInChildren<AudioSource>(true).Length;

            yield return LoadSceneAndWait("Gameplay");
            Assert.AreSame(first, AudioManager.Instance, "The same AudioManager instance should survive the scene change");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioManager>(FindObjectsInactive.Include).Length,
                "A second AudioManager must not be created on scene load");
            Assert.AreEqual(sourceCount, first.GetComponentsInChildren<AudioSource>(true).Length,
                "Scene loads must not create extra AudioSources");

            yield return LoadSceneAndWait("MainMenu");
            Assert.AreSame(first, AudioManager.Instance);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioManager>(FindObjectsInactive.Include).Length);
            Assert.AreEqual(sourceCount, first.GetComponentsInChildren<AudioSource>(true).Length);
        }

        // ============================================================
        //  Music
        // ============================================================

        [UnityTest]
        public IEnumerator Music_MenuShopMenu_SwitchesAndNeverRestartsTheSameTrack()
        {
            yield return LoadSceneAndWait("MainMenu");
            yield return new WaitForSecondsRealtime(0.55f);

            AudioManager audio = AudioManager.Instance;
            Assert.AreEqual(MusicTrack.Menu, audio.CurrentMusic, "Menu scene should play menu music");
            Assert.IsTrue(audio.ActiveMusicIsPlaying, "Menu music should be audible");
            Assert.IsTrue(audio.ActiveMusicLoop, "Menu music should loop");

            // Asking for the track that is already playing must not rewind it.
            float timeBefore = audio.ActiveMusicTime;
            yield return new WaitForSecondsRealtime(0.12f);
            float advanced = audio.ActiveMusicTime;
            Assert.Greater(advanced, timeBefore + 0.04f, "Menu music should be advancing");
            AudioManager.PlayMusic(MusicTrack.Menu);
            yield return null;
            Assert.GreaterOrEqual(audio.ActiveMusicTime, advanced - 0.01f, "Repeating PlayMusic(Menu) must not restart the clip");

            FindButton("ShopButton").onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.55f);
            Assert.AreEqual(MusicTrack.Shop, audio.CurrentMusic, "Shop should switch to shop music");
            Assert.IsTrue(audio.ActiveMusicIsPlaying, "Shop music should be audible");
            Assert.IsTrue(audio.ActiveMusicLoop, "Shop music should loop");

            FindButton("ShopBackButton").onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.55f);
            Assert.AreEqual(MusicTrack.Menu, audio.CurrentMusic, "Leaving the shop should bring menu music back");
            Assert.IsTrue(audio.ActiveMusicIsPlaying, "Menu music should be audible again");
        }

        [UnityTest]
        public IEnumerator Music_GameplayPausesOnPauseMenu_AndResumesWithThrustLoop()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSecondsRealtime(0.55f);

            LevelManager level = LevelManager.Instance;
            AudioManager audio = AudioManager.Instance;
            Assert.AreEqual(MusicTrack.Gameplay, audio.CurrentMusic, "Gameplay should play gameplay music");
            Assert.IsTrue(audio.ActiveMusicIsPlaying);
            Assert.IsTrue(audio.ActiveMusicLoop, "Gameplay music should loop");

            level.PlayerInput.debugHoldThrust = true;
            yield return new WaitForSeconds(0.25f);
            Assert.IsTrue(level.Player.IsThrusting, "Player should be thrusting with debug input");
            Assert.IsTrue(audio.IsThrustLoopPlaying, "Thrust loop should play while flying");

            level.Pause();
            yield return null;
            Assert.AreEqual(RunState.Paused, level.State);
            Assert.IsTrue(audio.MusicPaused, "Pause should mark music as paused");
            Assert.IsFalse(audio.ActiveMusicIsPlaying, "Gameplay music source must be paused");
            Assert.IsFalse(audio.IsThrustLoopPlaying, "Thrust loop must be paused too");
            Assert.AreEqual(MusicTrack.Gameplay, audio.CurrentMusic, "Pausing must not forget the current track");

            float pausedTime = audio.ActiveMusicTime;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(pausedTime, audio.ActiveMusicTime, 0.02f, "Paused music must not advance");

            level.Resume();
            yield return null;
            Assert.AreEqual(RunState.Playing, level.State);
            Assert.IsFalse(audio.MusicPaused);
            Assert.IsTrue(audio.ActiveMusicIsPlaying, "Gameplay music should resume with the run");
            Assert.AreEqual(MusicTrack.Gameplay, audio.CurrentMusic);
            yield return new WaitForSeconds(0.15f);
            Assert.IsTrue(audio.IsThrustLoopPlaying, "Thrust loop should resume while the thrust input is still held");

            level.PlayerInput.debugHoldThrust = false;
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(audio.IsThrustLoopPlaying, "Thrust loop should stop when thrust is released");
            Assert.IsTrue(audio.ActiveMusicIsPlaying, "Gameplay music must keep playing after thrust stops");
        }

        [UnityTest]
        public IEnumerator Music_RetryFromPause_ClearsPausedStateInTheReloadedScene()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSecondsRealtime(0.55f);

            LevelManager first = LevelManager.Instance;
            first.Pause();
            yield return null;
            Assert.AreEqual(RunState.Paused, first.State);
            Assert.IsTrue(AudioManager.Instance.MusicPaused);

            first.RestartLevel();
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.2f);

            LevelManager second = LevelManager.Instance;
            Assert.IsNotNull(second);
            Assert.AreNotSame(first, second, "RestartLevel should reload the Gameplay scene");
            Assert.AreEqual(RunState.Playing, second.State);
            Assert.AreEqual(1f, Time.timeScale);

            AudioManager audio = AudioManager.Instance;
            Assert.IsFalse(audio.MusicPaused, "Reloading from pause must clear the paused flag");
            Assert.AreEqual(MusicTrack.Gameplay, audio.CurrentMusic, "Gameplay music should still be selected");
            Assert.IsTrue(audio.ActiveMusicIsPlaying, "Gameplay music must be audible after retrying from pause");
        }

        [UnityTest]
        public IEnumerator Victory_PlaysBeaconAndCompleteSounds_WithNonLoopingVictoryMusic()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.55f);
            Assert.AreEqual(MusicTrack.Gameplay, AudioManager.Instance.CurrentMusic);

            LevelManager level = LevelManager.Instance;
            level.Player.Teleport(level.Built.beaconPosition);
            yield return WaitUntil(() => level.State != RunState.Playing, 3f);
            yield return null;

            Assert.AreEqual(RunState.Won, level.State);
            AudioManager audio = AudioManager.Instance;
            Assert.AreEqual(MusicTrack.Victory, audio.CurrentMusic, "Winning should play the victory music");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.BeaconActivate), "Beacon activation should sound once");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.LevelComplete), "Level-complete sound should play once");

            yield return new WaitForSecondsRealtime(0.55f);
            Assert.AreEqual(MusicTrack.Victory, audio.CurrentMusic);
            Assert.IsTrue(audio.ActiveMusicIsPlaying, "Victory music should be audible");
            Assert.IsFalse(audio.ActiveMusicLoop, "The victory sting must not loop");
        }

        [UnityTest]
        public IEnumerator Defeat_PlaysDeathAndFailureSounds_WithNonLoopingDefeatMusic()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.1f);

            LevelManager level = LevelManager.Instance;
            level.PlayerHealth.TakeDamage(3, Vector2.zero, true);
            yield return null;

            Assert.AreEqual(RunState.Lost, level.State);
            AudioManager audio = AudioManager.Instance;
            Assert.AreEqual(MusicTrack.Defeat, audio.CurrentMusic, "Losing should play the defeat music");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerDeath), "Player death should sound once");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.LevelFailure), "Level-failure sound should play once");

            yield return new WaitForSecondsRealtime(0.55f);
            Assert.AreEqual(MusicTrack.Defeat, audio.CurrentMusic);
            Assert.IsTrue(audio.ActiveMusicIsPlaying, "Defeat music should be audible");
            Assert.IsFalse(audio.ActiveMusicLoop, "The defeat sting must not loop");
        }

        // ============================================================
        //  Player sounds
        // ============================================================

        [UnityTest]
        public IEnumerator Player_ThrustLoop_PlaysOncePerIgnition_AndStopsWithShutdown()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.55f);

            LevelManager level = LevelManager.Instance;
            AudioManager audio = AudioManager.Instance;
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerLaunch), "Run start should play the launch sound");

            level.PlayerInput.debugHoldThrust = true;
            yield return new WaitForSeconds(0.35f);
            Assert.IsTrue(level.Player.IsThrusting);
            Assert.IsTrue(audio.IsThrustLoopPlaying, "Thrust loop should be playing");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerIgnition), "Ignition should sound once when thrust starts");
            Assert.AreEqual(0, AudioManager.GetPlayCount(AudioId.PlayerShutdown));

            // Keep holding: the loop must not restart or replay ignition.
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(audio.IsThrustLoopPlaying);
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerIgnition), "Holding thrust must not replay ignition");
            Assert.AreEqual(0, AudioManager.GetPlayCount(AudioId.PlayerShutdown));

            level.PlayerInput.debugHoldThrust = false;
            yield return new WaitForSeconds(0.35f);
            Assert.IsFalse(audio.IsThrustLoopPlaying, "Thrust loop should stop after release");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerShutdown), "Shutdown should sound once when thrust ends");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerIgnition));
        }

        [UnityTest]
        public IEnumerator ThrustLoop_QuickReleaseAndRepressDuringShutdownFade_RestartsCleanly()
        {
            yield return LoadSceneAndWait("MainMenu");
            AudioManager audio = AudioManager.Instance;
            GameObject anchorGo = new GameObject("Thrust Anchor Test");

            AudioManager.StartThrust(anchorGo.transform);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsTrue(audio.IsThrustLoopPlaying, "Thrust loop should be playing");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerIgnition));

            AudioManager.StopThrust();
            yield return new WaitForSecondsRealtime(0.04f); // inside the 0.12 s shutdown fade
            Assert.IsTrue(audio.IsThrustLoopPlaying, "The loop should still be fading out");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerShutdown));

            // Press again before the fade finishes: the old fade must not cut the new loop short.
            AudioManager.StartThrust(anchorGo.transform);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.IsTrue(audio.IsThrustLoopPlaying, "Re-pressing during the shutdown fade should restart the thrust loop");
            Assert.AreEqual(2, AudioManager.GetPlayCount(AudioId.PlayerIgnition), "The new take-off should play ignition again");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerShutdown));

            AudioManager.StopThrust();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsFalse(audio.IsThrustLoopPlaying, "Releasing again should stop the loop");
            Assert.AreEqual(2, AudioManager.GetPlayCount(AudioId.PlayerShutdown));
            Object.Destroy(anchorGo);
        }

        [UnityTest]
        public IEnumerator Player_LandingAndRefuel_SoundOncePerTouchdown_NotAtSpawn()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.55f);

            LevelManager level = LevelManager.Instance;
            PlayerController player = level.Player;
            Assert.IsTrue(player.IsGrounded, "Player should start grounded on the spawn pad");
            Assert.AreEqual(0, AudioManager.GetPlayCount(AudioId.PlayerLanding), "The initial spawn touchdown must be silent");
            Assert.AreEqual(0, AudioManager.GetPlayCount(AudioId.PlayerRefuel));

            level.PlayerInput.debugHoldThrust = true;
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(player.IsGrounded, "Player should leave the pad while thrusting");
            level.PlayerInput.debugHoldThrust = false;
            player.Fuel = 20f; // low tank: landing now also refuels

            yield return WaitUntil(() => player.IsGrounded, 4f);
            Assert.IsTrue(player.IsGrounded, "Player should fall back onto the start pad");
            // Landing is detected in FixedUpdate, which may tick a frame after the physics callback.
            yield return WaitUntil(() =>
                AudioManager.GetPlayCount(AudioId.PlayerLanding) >= 1 &&
                AudioManager.GetPlayCount(AudioId.PlayerRefuel) >= 1, 1.5f);

            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerLanding), "Landing should play exactly one thud");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerRefuel), "Low-fuel landing should play the refuel chime once");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerIgnition), "Ignition should play once for the take-off");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerShutdown));
        }

        [UnityTest]
        public IEnumerator Player_DamageAndDeath_SoundsMatchHealthEvents()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.1f);

            LevelManager level = LevelManager.Instance;
            level.PlayerHealth.TakeDamage(1, Vector2.zero, true);
            yield return null;
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerDamage), "Non-lethal hit should play the damage sound");
            Assert.AreEqual(0, AudioManager.GetPlayCount(AudioId.PlayerDeath));

            yield return new WaitForSeconds(0.15f); // damage feedback has a short anti-spam cooldown
            level.PlayerHealth.TakeDamage(1, Vector2.zero, true);
            yield return null;
            Assert.AreEqual(2, AudioManager.GetPlayCount(AudioId.PlayerDamage), "Second non-lethal hit should play the damage sound again");
            Assert.AreEqual(0, AudioManager.GetPlayCount(AudioId.PlayerDeath));

            yield return new WaitForSeconds(0.15f);
            level.PlayerHealth.TakeDamage(1, Vector2.zero, true);
            yield return null;
            Assert.AreEqual(2, AudioManager.GetPlayCount(AudioId.PlayerDamage), "Lethal hit uses the death sound, not damage");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerDeath), "Death should play once");
        }

        [UnityTest]
        public IEnumerator Player_FallRespawn_PlaysRespawnAndLosesOneHp()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.5f);

            LevelManager level = LevelManager.Instance;
            int hpBefore = level.PlayerHealth.CurrentHp;
            level.Player.Teleport(new Vector2(0f, -40f));
            yield return new WaitForSeconds(0.35f);

            Assert.Greater(level.Player.transform.position.y, -5f, "Player should respawn on a platform");
            Assert.AreEqual(hpBefore - 1, level.PlayerHealth.CurrentHp, "Falling out costs one hull point");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerRespawn), "Respawn should play its sound once");
            Assert.AreEqual(1, AudioManager.GetPlayCount(AudioId.PlayerDamage), "Fall damage should play the damage sound");
        }

        // ============================================================
        //  Pickups and hazards
        // ============================================================

        [UnityTest]
        public IEnumerator Coin_PlaysPickupSound_OnlyWhenActuallyCollected()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.6f);

            LevelManager level = LevelManager.Instance;
            GameDatabase db = Db;

            // Remove the level's own coins so only the two spawned test coins can be collected.
            Coin[] existing = Object.FindObjectsByType<Coin>(FindObjectsInactive.Exclude);
            for (int i = 0; i < existing.Length; i++) level.poolManager.Despawn(existing[i].gameObject);
            yield return new WaitForSeconds(0.1f);

            int coinsBefore = level.CoinsCollected;
            int pickupSoundsBefore = AudioManager.GetPlayCount(AudioId.CoinPickup);

            // A coin far away is not collected and must stay silent.
            GameObject farCoin = level.poolManager.Spawn(db.coinPrefab,
                level.Player.transform.position + new Vector3(25f, 8f, 0f), Quaternion.identity);
            Assert.IsNotNull(farCoin);
            yield return new WaitForSeconds(0.35f);
            Assert.AreEqual(coinsBefore, level.CoinsCollected, "A far coin must not be collected");
            Assert.AreEqual(pickupSoundsBefore, AudioManager.GetPlayCount(AudioId.CoinPickup), "Uncollected coin must be silent");
            Assert.IsTrue(farCoin.activeSelf);

            // A coin next to the player (inside the magnet reach) is collected and sounds once.
            GameObject nearCoin = level.poolManager.Spawn(db.coinPrefab,
                level.Player.transform.position + new Vector3(0.55f, 0f, 0f), Quaternion.identity);
            Assert.IsNotNull(nearCoin);
            yield return WaitUntil(() => level.CoinsCollected > coinsBefore, 2f);
            yield return null;

            Assert.AreEqual(coinsBefore + 1, level.CoinsCollected, "Nearby coin should be collected");
            Assert.AreEqual(pickupSoundsBefore + 1, AudioManager.GetPlayCount(AudioId.CoinPickup), "Collected coin should play exactly one sound");
            Assert.IsFalse(nearCoin.activeSelf, "Collected coin should return to the pool");
        }

        [UnityTest]
        public IEnumerator CollisionSounds_AreDeduplicated_DuringRapidSpam()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.1f);

            // Same sound fired many times inside one frame (like several contact callbacks).
            int before = AudioManager.GetPlayCount(AudioId.AsteroidCollision);
            for (int i = 0; i < 20; i++)
                AudioManager.PlaySfx(AudioId.AsteroidCollision, new Vector3(i * 0.1f, 0f, 0f), 0.8f);
            yield return null;
            Assert.AreEqual(before + 1, AudioManager.GetPlayCount(AudioId.AsteroidCollision),
                "Identical collision sound must be collapsed to one voice inside its cooldown");

            // After the cooldown passes a new burst is allowed, but still only once.
            yield return new WaitForSeconds(0.2f);
            for (int i = 0; i < 20; i++)
                AudioManager.PlaySfx(AudioId.AsteroidCollision, new Vector3(i * 0.1f, 0f, 0f), 0.8f);
            yield return null;
            Assert.AreEqual(before + 2, AudioManager.GetPlayCount(AudioId.AsteroidCollision));

            // A different sound is not blocked by the collision cooldown.
            int mineBefore = AudioManager.GetPlayCount(AudioId.MineExplosion);
            AudioManager.PlaySfx(AudioId.MineExplosion, Vector3.zero, 0.8f);
            yield return null;
            Assert.AreEqual(mineBefore + 1, AudioManager.GetPlayCount(AudioId.MineExplosion));
        }

        [UnityTest]
        public IEnumerator WorldHazard_MineContact_PlaysSpatialExplosionSound()
        {
            GameSession.SelectedLevelIndex = 7; // Zone 8 "Crossfire": mines + turrets
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.3f);

            LevelManager level = LevelManager.Instance;
            SpaceMine[] mines = Object.FindObjectsByType<SpaceMine>(FindObjectsInactive.Exclude);
            Assert.GreaterOrEqual(mines.Length, 1, "Zone 8 should contain mines");

            int explosionsBefore = AudioManager.GetPlayCount(AudioId.MineExplosion);
            level.Player.Teleport(mines[0].transform.position);
            yield return new WaitForSeconds(0.25f);

            Assert.GreaterOrEqual(AudioManager.GetPlayCount(AudioId.MineExplosion), explosionsBefore + 1,
                "Touching a mine should play the explosion sound");

            // Rapid re-entry during the invulnerability window must not stack explosion sounds.
            int afterFirst = AudioManager.GetPlayCount(AudioId.MineExplosion);
            level.Player.Teleport(mines[0].transform.position);
            yield return new WaitForSeconds(0.05f);
            Assert.LessOrEqual(AudioManager.GetPlayCount(AudioId.MineExplosion), afterFirst + 1,
                "Mine contact spam must be capped");
        }

        // ============================================================
        //  UI feedback
        // ============================================================

        [UnityTest]
        public IEnumerator UiButtons_PlayClickHoverAndLockedFeedback()
        {
            yield return LoadSceneAndWait("MainMenu");
            yield return new WaitForSeconds(0.1f);

            // Enabled button click.
            int clickBefore = AudioManager.GetPlayCount(AudioId.UiClick);
            FindButton("PlayButton").onClick.Invoke();
            yield return null;
            Assert.AreEqual(clickBefore + 1, AudioManager.GetPlayCount(AudioId.UiClick), "Clicking a button should play the click sound");
            Assert.IsNotNull(GameObject.Find("LevelSelectPanel"));

            // Hovering an enabled button.
            int hoverBefore = AudioManager.GetPlayCount(AudioId.UiHover);
            FirePointerEnter(GameObject.Find("LevelButton_1"));
            yield return null;
            Assert.AreEqual(hoverBefore + 1, AudioManager.GetPlayCount(AudioId.UiHover), "Hovering a button should play the hover sound");

            // Clicking a locked (non-interactable) level button.
            Button locked = FindButton("LevelButton_2");
            Assert.IsFalse(locked.interactable, "Zone 2 should be locked on a fresh save");
            int lockedBefore = AudioManager.GetPlayCount(AudioId.UiLocked);
            FirePointerClick(locked.gameObject);
            yield return null;
            Assert.AreEqual(lockedBefore + 1, AudioManager.GetPlayCount(AudioId.UiLocked), "Locked button should play the locked sound");

            // Clicking an interactable button once: the enabled branch must not play the locked sound.
            Button unlocked = FindButton("LevelButton_1");
            Assert.IsTrue(unlocked.interactable);
            lockedBefore = AudioManager.GetPlayCount(AudioId.UiLocked);
            FirePointerClick(unlocked.gameObject);
            yield return null;
            Assert.AreEqual(lockedBefore, AudioManager.GetPlayCount(AudioId.UiLocked));
        }

        [UnityTest]
        public IEnumerator ShopAndHangar_PlayPurchaseInsufficientUnlockAndEquipSounds()
        {
            SaveSystem.Current.coins = 60;
            SaveSystem.Save();
            yield return LoadSceneAndWait("MainMenu");
            yield return new WaitForSeconds(0.1f);

            FindButton("ShopButton").onClick.Invoke();
            yield return null;

            // Buy Fuel Tank level 1 (30 coins): 60 -> 30, next level costs 50 so the button disables.
            Button buy = ChildButton("UpgradeRow_1", "BuyButton");
            Assert.IsTrue(buy.interactable);
            int purchaseBefore = AudioManager.GetPlayCount(AudioId.UiPurchase);
            buy.onClick.Invoke();
            yield return null;
            Assert.AreEqual(purchaseBefore + 1, AudioManager.GetPlayCount(AudioId.UiPurchase), "Successful purchase should play the purchase sound");
            Assert.AreEqual(1, SaveSystem.Current.upgradeLevels[0]);
            Assert.IsFalse(buy.interactable);

            // Clicking the now-unaffordable Buy button gives the insufficient-coins cue.
            int insufficientBefore = AudioManager.GetPlayCount(AudioId.UiInsufficient);
            FirePointerClick(buy.gameObject);
            yield return null;
            Assert.AreEqual(insufficientBefore + 1, AudioManager.GetPlayCount(AudioId.UiInsufficient),
                "Clicking a disabled Buy button should play the insufficient-coins sound");
            Assert.AreEqual(1, SaveSystem.Current.upgradeLevels[0], "No purchase may happen while the button is disabled");

            // Back to Home, then Hangar with enough coins for Comet.
            FindButton("ShopBackButton").onClick.Invoke();
            yield return null;
            SaveSystem.Current.coins = 200;
            SaveSystem.Save();
            FindButton("HangarButton").onClick.Invoke();
            yield return null;

            // Void is a zone-clear reward: locked, and its disabled click plays the locked cue.
            Button voidCard = ChildButton("JetpackCard_3", "ActionButton");
            Assert.IsFalse(voidCard.interactable);
            int lockedBefore = AudioManager.GetPlayCount(AudioId.UiLocked);
            FirePointerClick(voidCard.gameObject);
            yield return null;
            Assert.AreEqual(lockedBefore + 1, AudioManager.GetPlayCount(AudioId.UiLocked), "Locked jetpack should play the locked sound");

            // Buying Comet plays the unlock sound and equips it.
            Button comet = ChildButton("JetpackCard_2", "ActionButton");
            Assert.IsTrue(comet.interactable);
            int unlockBefore = AudioManager.GetPlayCount(AudioId.UiUnlock);
            comet.onClick.Invoke();
            yield return null;
            Assert.AreEqual(unlockBefore + 1, AudioManager.GetPlayCount(AudioId.UiUnlock), "Unlocking a jetpack should play the unlock sound");
            Assert.AreEqual("comet", SaveSystem.Current.selectedJetpackId);

            // Re-equipping Scout (already owned) uses the equip/level-select cue, not unlock.
            Button scout = ChildButton("JetpackCard_1", "ActionButton");
            Assert.IsTrue(scout.interactable);
            int equipBefore = AudioManager.GetPlayCount(AudioId.UiLevelSelect);
            int unlockBefore2 = AudioManager.GetPlayCount(AudioId.UiUnlock);
            scout.onClick.Invoke();
            yield return null;
            Assert.AreEqual(equipBefore + 1, AudioManager.GetPlayCount(AudioId.UiLevelSelect), "Equipping an owned jetpack should play the equip sound");
            Assert.AreEqual(unlockBefore2, AudioManager.GetPlayCount(AudioId.UiUnlock), "Equipping must not replay the unlock sound");
            Assert.AreEqual("scout", SaveSystem.Current.selectedJetpackId);
        }

        [UnityTest]
        public IEnumerator LevelSelect_UnlockedZone_PlaysLevelSelectSound()
        {
            SaveSystem.Current.unlockedLevelCount = 3;
            SaveSystem.Save();
            yield return LoadSceneAndWait("MainMenu");
            yield return new WaitForSeconds(0.1f);

            FindButton("PlayButton").onClick.Invoke();
            yield return null;
            yield return new WaitForSecondsRealtime(0.06f); // let the click cooldown pass before the next click
            Button zone3 = FindButton("LevelButton_3");
            int before = AudioManager.GetPlayCount(AudioId.UiLevelSelect);
            int clicksBefore = AudioManager.GetPlayCount(AudioId.UiClick);
            zone3.onClick.Invoke();
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(before + 1, AudioManager.GetPlayCount(AudioId.UiLevelSelect), "Starting an unlocked zone should play the level-select sound");
            Assert.AreEqual(clicksBefore + 1, AudioManager.GetPlayCount(AudioId.UiClick));
            Assert.AreEqual("Gameplay", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            Assert.AreEqual(2, LevelManager.Instance.LevelIndex);
        }

        // ============================================================
        //  Settings overlay, mixer and persistence
        // ============================================================

        [UnityTest]
        public IEnumerator SettingsOverlay_SlidersControlMixerGroups_AndMuteSilencesMaster()
        {
            yield return LoadSceneAndWait("MainMenu");

            Button settingsButton = FindButton("SettingsButton");
            Assert.IsNotNull(settingsButton, "Home should have a Settings button");
            settingsButton.onClick.Invoke();
            yield return null;

            Assert.IsNotNull(GameObject.Find("SettingsOverlay"), "Settings overlay should open");
            Slider master = GameObject.Find("MasterSlider").GetComponent<Slider>();
            Slider music = GameObject.Find("MusicSlider").GetComponent<Slider>();
            Slider sfx = GameObject.Find("SfxSlider").GetComponent<Slider>();
            Assert.IsNotNull(master);
            Assert.IsNotNull(music);
            Assert.IsNotNull(sfx);
            Assert.AreEqual(AudioManager.DefaultMaster, master.value, 0.001f, "Master default should be 80%");
            Assert.AreEqual(AudioManager.DefaultMusic, music.value, 0.001f, "Music default should be 60%");
            Assert.AreEqual(AudioManager.DefaultSfx, sfx.value, 0.001f, "SFX default should be 85%");
            Assert.AreEqual("80%", GameObject.Find("MasterValue").GetComponent<Text>().text);
            Assert.AreEqual("60%", GameObject.Find("MusicValue").GetComponent<Text>().text);
            Assert.AreEqual("85%", GameObject.Find("SfxValue").GetComponent<Text>().text);

            AudioMixer mixer = AudioManager.Instance.Mixer;
            Assert.IsNotNull(mixer);
            float db;

            master.value = 0.35f;
            music.value = 0.25f;
            sfx.value = 0.5f;
            yield return null;

            Assert.AreEqual(0.35f, AudioManager.MasterVolume, 0.001f);
            Assert.AreEqual(0.25f, AudioManager.MusicVolume, 0.001f);
            Assert.AreEqual(0.5f, AudioManager.SfxVolume, 0.001f);
            Assert.AreEqual("35%", GameObject.Find("MasterValue").GetComponent<Text>().text);
            Assert.AreEqual("25%", GameObject.Find("MusicValue").GetComponent<Text>().text);
            Assert.AreEqual("50%", GameObject.Find("SfxValue").GetComponent<Text>().text);

            Assert.IsTrue(mixer.GetFloat("MasterVolume", out db));
            Assert.AreEqual(AudioManager.ToDecibels(0.35f), db, 0.05f, "Master slider should drive the Master mixer group");
            Assert.IsTrue(mixer.GetFloat("MusicVolume", out db));
            Assert.AreEqual(AudioManager.ToDecibels(0.25f), db, 0.05f, "Music slider should drive the Music mixer group");
            Assert.IsTrue(mixer.GetFloat("SfxVolume", out db));
            Assert.AreEqual(AudioManager.ToDecibels(0.5f), db, 0.05f, "SFX slider should drive the SFX mixer group");

            Assert.AreEqual(0.35f, PlayerPrefs.GetFloat(AudioManager.PrefMaster, -1f), 0.001f, "Master volume should be stored in PlayerPrefs");
            Assert.AreEqual(0.25f, PlayerPrefs.GetFloat(AudioManager.PrefMusic, -1f), 0.001f, "Music volume should be stored in PlayerPrefs");
            Assert.AreEqual(0.5f, PlayerPrefs.GetFloat(AudioManager.PrefSfx, -1f), 0.001f, "SFX volume should be stored in PlayerPrefs");

            // Mute / unmute.
            Button mute = FindButton("MuteButton");
            mute.onClick.Invoke();
            yield return null;
            Assert.IsTrue(AudioManager.Muted, "Mute button should mute");
            Assert.AreEqual(1, PlayerPrefs.GetInt(AudioManager.PrefMuted, 0));
            Assert.AreEqual("SOUND: MUTED", UIFactory.LabelOf(mute).text);
            Assert.IsTrue(mixer.GetFloat("MasterVolume", out db));
            Assert.LessOrEqual(db, -79.9f, "Muted Master group should be silent");

            mute.onClick.Invoke();
            yield return null;
            Assert.IsFalse(AudioManager.Muted, "Second click should unmute");
            Assert.AreEqual(0, PlayerPrefs.GetInt(AudioManager.PrefMuted, 1));
            Assert.AreEqual("SOUND: ON", UIFactory.LabelOf(mute).text);
            Assert.IsTrue(mixer.GetFloat("MasterVolume", out db));
            Assert.AreEqual(AudioManager.ToDecibels(0.35f), db, 0.05f, "Unmuting should restore the saved master volume");

            // Close the overlay with its Back button.
            FindButton("SettingsBackButton").onClick.Invoke();
            yield return null;
            Assert.IsNull(GameObject.Find("SettingsOverlay"), "Back should close the settings overlay");
        }

        [UnityTest]
        public IEnumerator Settings_SurviveManagerRestart_AndPersistAcrossScenes()
        {
            yield return LoadSceneAndWait("MainMenu");
            FindButton("SettingsButton").onClick.Invoke();
            yield return null;

            GameObject.Find("MasterSlider").GetComponent<Slider>().value = 0.4f;
            GameObject.Find("MusicSlider").GetComponent<Slider>().value = 0.3f;
            GameObject.Find("SfxSlider").GetComponent<Slider>().value = 0.65f;
            yield return null;
            FindButton("MuteButton").onClick.Invoke();
            yield return null;
            Assert.IsTrue(AudioManager.Muted);
            AudioManager.FlushSettings();

            // Destroy the persistent manager and create a fresh one: it must reload the saved values.
            Object.Destroy(AudioManager.Instance.gameObject);
            yield return null;
            yield return null;
            Assert.IsFalse(AudioManager.Exists, "Old manager should be gone");

            GameObject fresh = new GameObject("AudioManager (Reload Test)");
            fresh.AddComponent<AudioManager>();
            yield return null;

            AudioManager reloaded = AudioManager.Instance;
            Assert.IsNotNull(reloaded);
            Assert.AreEqual(0.4f, AudioManager.MasterVolume, 0.001f, "Master volume should survive a restart");
            Assert.AreEqual(0.3f, AudioManager.MusicVolume, 0.001f, "Music volume should survive a restart");
            Assert.AreEqual(0.65f, AudioManager.SfxVolume, 0.001f, "SFX volume should survive a restart");
            Assert.IsTrue(AudioManager.Muted, "Mute should survive a restart");

            float db;
            Assert.IsTrue(reloaded.Mixer.GetFloat("MasterVolume", out db));
            Assert.LessOrEqual(db, -79.9f, "Fresh manager should start muted");
            Assert.IsTrue(reloaded.Mixer.GetFloat("MusicVolume", out db));
            Assert.AreEqual(AudioManager.ToDecibels(0.3f), db, 0.05f);
            Assert.IsTrue(reloaded.Mixer.GetFloat("SfxVolume", out db));
            Assert.AreEqual(AudioManager.ToDecibels(0.65f), db, 0.05f);

            AudioManager.ToggleMuted();
            yield return null;
            Assert.IsFalse(AudioManager.Muted);
            Assert.IsTrue(reloaded.Mixer.GetFloat("MasterVolume", out db));
            Assert.AreEqual(AudioManager.ToDecibels(0.4f), db, 0.05f, "Unmuting after restart should use the saved master volume");

            // The values also persist into the next scene.
            yield return LoadSceneAndWait("Gameplay");
            Assert.AreEqual(0.4f, AudioManager.MasterVolume, 0.001f);
            Assert.AreEqual(0.3f, AudioManager.MusicVolume, 0.001f);
            Assert.AreEqual(0.65f, AudioManager.SfxVolume, 0.001f);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioManager>(FindObjectsInactive.Include).Length);
        }

        [UnityTest]
        public IEnumerator PauseMenu_SettingsOverlay_EscapeClosesSettingsBeforeResuming()
        {
            GameSession.SelectedLevelIndex = 0;
            yield return LoadSceneAndWait("Gameplay");
            yield return new WaitForSeconds(0.1f);

            LevelManager level = LevelManager.Instance;
            level.Pause();
            yield return null;
            Assert.AreEqual(RunState.Paused, level.State);

            Button pauseSettings = FindButton("PauseSettingsButton");
            pauseSettings.onClick.Invoke();
            yield return null;
            Assert.IsNotNull(GameObject.Find("SettingsOverlay"), "Pause menu should open the same settings overlay");
            Assert.IsTrue(SettingsPanel.AnyOpen);

            // Sliders work while paused.
            Slider master = GameObject.Find("MasterSlider").GetComponent<Slider>();
            master.value = 0.55f;
            yield return null;
            Assert.AreEqual(0.55f, AudioManager.MasterVolume, 0.001f, "Master slider should work from the pause menu");
            Assert.AreEqual(RunState.Paused, level.State, "Changing volume must not resume the game");

            // First Escape closes settings but stays paused.
            level.HandleEscapePressed();
            yield return null;
            Assert.IsFalse(SettingsPanel.AnyOpen, "First Escape should close the settings overlay");
            Assert.IsNull(GameObject.Find("SettingsOverlay"));
            Assert.AreEqual(RunState.Paused, level.State, "First Escape must not resume while closing settings");
            Assert.IsNotNull(GameObject.Find("PausePanel"), "Pause menu should still be visible");

            // Second Escape resumes the run.
            level.HandleEscapePressed();
            yield return null;
            Assert.AreEqual(RunState.Playing, level.State, "Second Escape should resume the run");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsNull(GameObject.Find("PausePanel"), "Pause menu should close after resuming");
            Assert.IsFalse(AudioManager.Instance.MusicPaused);
            Assert.IsTrue(AudioManager.Instance.ActiveMusicIsPlaying, "Gameplay music should resume after Escape");
        }
    }
}
