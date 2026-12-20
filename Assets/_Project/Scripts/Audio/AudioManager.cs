using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace SpaceAdventure
{
    /// <summary>
    /// One persistent audio service for the whole game. It is created automatically before the
    /// first scene loads, survives scene changes, and exposes simple static helpers so gameplay
    /// code never has to find or wire AudioSources.
    ///
    /// - Two music sources crossfade between menu / gameplay / shop / victory / defeat tracks.
    /// - A small pool of 2D/3D one-shot sources plays SFX with per-sound cooldowns and a cap on
    ///   identical simultaneous voices, so collisions cannot machine-gun the same clip.
    /// - A dedicated looping source follows the player while the jetpack burns.
    /// - Master / Music / SFX volumes are stored in PlayerPrefs and applied to the AudioMixer.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class AudioManager : MonoBehaviour
    {
        public const string PrefMaster = "audio_master";
        public const string PrefMusic = "audio_music";
        public const string PrefSfx = "audio_sfx";
        public const string PrefMuted = "audio_muted";

        public const float DefaultMaster = 0.8f;
        public const float DefaultMusic = 0.6f;
        public const float DefaultSfx = 0.85f;

        private const int SfxVoices = 14;
        private const int MaxIdenticalVoices = 3;
        private const float MusicFadeSeconds = 0.4f;

        public static AudioManager Instance { get; private set; }
        public static bool Exists { get { return Instance != null; } }

        public AudioLibrary Library { get; private set; }
        public AudioMixer Mixer { get; private set; }
        public MusicTrack CurrentMusic { get; private set; }
        public bool MusicPaused { get; private set; }
        public bool IsThrustLoopPlaying { get { return thrustSource != null && thrustSource.isPlaying; } }
        public bool IsMusicPlaying { get { return activeMusic != null && (activeMusic.isPlaying || MusicPaused); } }
        public bool ActiveMusicIsPlaying { get { return activeMusic != null && activeMusic.isPlaying; } }
        public bool ActiveMusicLoop { get { return activeMusic != null && activeMusic.loop; } }
        public float ActiveMusicTime { get { return activeMusic != null ? activeMusic.time : 0f; } }
        public AudioId LastSfx { get; private set; }

        public static float MasterVolume { get { return Instance != null ? Instance.masterVolume : DefaultMaster; } }
        public static float MusicVolume { get { return Instance != null ? Instance.musicVolume : DefaultMusic; } }
        public static float SfxVolume { get { return Instance != null ? Instance.sfxVolume : DefaultSfx; } }
        public static bool Muted { get { return Instance != null && Instance.muted; } }

        private AudioSource musicA;
        private AudioSource musicB;
        private AudioSource activeMusic;
        private AudioSource inactiveMusic;
        private AudioSource[] sfxPool;
        private AudioSource thrustSource;
        private AudioMixerGroup musicGroup;
        private AudioMixerGroup sfxGroup;

        private int nextSfxVoice;
        private Coroutine musicRoutine;
        private Coroutine thrustRoutine;
        private Transform thrustAnchor;
        private bool thrustPaused;
        private bool thrustStopping;

        private readonly float[] lastPlayedAt = new float[(int)AudioId.Count];
        private readonly int[] playCounts = new int[(int)AudioId.Count];
        private readonly bool[] warnedMissing = new bool[(int)AudioId.Count];

        private float masterVolume = DefaultMaster;
        private float musicVolume = DefaultMusic;
        private float sfxVolume = DefaultSfx;
        private bool muted;
        private bool initialized;
        private bool settingsDirty;
        private float lastSettingsSave;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<AudioManager>() != null) return;
            GameObject go = new GameObject("AudioManager (Persistent)");
            go.AddComponent<AudioManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            Initialize();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Instance = null;
        }

        // ============================================================
        //  Initialisation
        // ============================================================
        private void Initialize()
        {
            Library = Resources.Load<AudioLibrary>("AudioLibrary");
            if (Library == null)
            {
                Debug.LogWarning("[AudioManager] Resources/AudioLibrary is missing. Run Space Adventure > 1. Run Emergency Build.");
            }

            Mixer = Library != null && Library.mixer != null
                ? Library.mixer
                : Resources.Load<AudioMixer>("AudioMixer");

            musicGroup = FindGroup("Music");
            sfxGroup = FindGroup("SFX");

            musicA = CreateSource("Music Source A", true);
            musicB = CreateSource("Music Source B", true);
            activeMusic = musicA;
            inactiveMusic = musicB;

            sfxPool = new AudioSource[SfxVoices];
            for (int i = 0; i < sfxPool.Length; i++)
                sfxPool[i] = CreateSource("SFX Source " + (i + 1), false);

            // Route everything through the mixer groups (null-safe if the mixer asset is missing).
            if (musicGroup != null)
            {
                musicA.outputAudioMixerGroup = musicGroup;
                musicB.outputAudioMixerGroup = musicGroup;
            }
            if (sfxGroup != null)
            {
                for (int i = 0; i < sfxPool.Length; i++) sfxPool[i].outputAudioMixerGroup = sfxGroup;
            }

            // The camera (and its AudioListener) sits 10 units behind the play plane, so the near-field
            // radius must cover that offset or nearby world sounds would be attenuated by ~20 dB.
            thrustSource = CreateSource("Jetpack Loop", true);
            thrustSource.spatialBlend = 0.85f;
            thrustSource.minDistance = 8f;
            thrustSource.maxDistance = 30f;
            thrustSource.rolloffMode = AudioRolloffMode.Logarithmic;
            thrustSource.outputAudioMixerGroup = sfxGroup;

            LoadSettings();
            ApplyVolumes();
            initialized = true;
        }

        private AudioMixerGroup FindGroup(string groupName)
        {
            if (Mixer == null) return null;
            AudioMixerGroup[] groups = Mixer.FindMatchingGroups(groupName);
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }

        private AudioSource CreateSource(string name, bool loop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.volume = 1f;
            return source;
        }

        // ============================================================
        //  Music
        // ============================================================
        public static void PlayMusic(MusicTrack track)
        {
            if (Instance != null) Instance.PlayMusicInternal(track);
        }

        public static void StopMusic(float fadeSeconds = 0.4f)
        {
            if (Instance != null) Instance.StopMusicInternal(fadeSeconds);
        }

        public static void PauseMusic(bool paused)
        {
            if (Instance != null) Instance.PauseMusicInternal(paused);
        }

        /// <summary>Pauses both the music and the jetpack loop (used by the pause menu).</summary>
        public static void SetPaused(bool paused)
        {
            if (Instance == null) return;
            Instance.PauseMusicInternal(paused);
            Instance.PauseThrustInternal(paused);
        }

        private void PlayMusicInternal(MusicTrack track)
        {
            if (!initialized) return;

            if (track == MusicTrack.None)
            {
                StopMusicInternal(MusicFadeSeconds);
                return;
            }

            AudioClip clip = Library != null ? Library.GetMusic(track) : null;
            if (clip == null)
            {
                CurrentMusic = track;
                return;
            }

            // Never restart the same track: keep the current playback position.
            if (CurrentMusic == track && activeMusic != null && activeMusic.clip == clip)
            {
                if (MusicPaused || activeMusic.isPlaying) return;
            }

            MusicPaused = false;
            if (musicRoutine != null)
            {
                StopCoroutine(musicRoutine);
                musicRoutine = null;
            }
            musicRoutine = StartCoroutine(CrossfadeTo(clip, track, MusicFadeSeconds));
        }

        private IEnumerator CrossfadeTo(AudioClip clip, MusicTrack track, float duration)
        {
            AudioSource from = activeMusic;
            AudioSource to = inactiveMusic;
            float fromStart = from != null && from.isPlaying ? from.volume : 0f;

            to.clip = clip;
            to.loop = track != MusicTrack.Victory && track != MusicTrack.Defeat;
            to.time = 0f;
            to.volume = 0f;
            to.Play();
            if (MusicPaused) to.Pause();
            CurrentMusic = track;

            float targetGain = MusicGain;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                if (from != null) from.volume = Mathf.Lerp(fromStart, 0f, k);
                to.volume = Mathf.Lerp(0f, targetGain, k);
                yield return null;
            }

            if (from != null)
            {
                from.Stop();
                from.clip = null;
                from.volume = 0f;
            }
            to.volume = targetGain;
            activeMusic = to;
            inactiveMusic = from;
            musicRoutine = null;
        }

        private void StopMusicInternal(float fadeSeconds)
        {
            bool wasPaused = MusicPaused;
            CurrentMusic = MusicTrack.None;
            MusicPaused = false;
            if (musicRoutine != null)
            {
                StopCoroutine(musicRoutine);
                musicRoutine = null;
            }
            if (activeMusic == null) return;

            // A paused source has isPlaying == false, so remember the flag before clearing it.
            if (!activeMusic.isPlaying && !wasPaused) return;
            musicRoutine = StartCoroutine(FadeOutAndStop(activeMusic, fadeSeconds));
        }

        private IEnumerator FadeOutAndStop(AudioSource source, float duration)
        {
            float start = source.volume;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(start, 0f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            source.Stop();
            source.clip = null;
            source.volume = 0f;
            musicRoutine = null;
        }

        private void PauseMusicInternal(bool paused)
        {
            if (paused)
            {
                if (musicA != null && musicA.isPlaying) musicA.Pause();
                if (musicB != null && musicB.isPlaying) musicB.Pause();
                MusicPaused = true;
            }
            else if (MusicPaused)
            {
                if (musicA != null) musicA.UnPause();
                if (musicB != null) musicB.UnPause();
                MusicPaused = false;
            }
        }

        private float MusicGain { get { return Mixer != null ? 1f : musicVolume; } }

        // ============================================================
        //  Jetpack loop
        // ============================================================
        public static void StartThrust(Transform anchor)
        {
            if (Instance != null) Instance.StartThrustInternal(anchor);
        }

        public static void StopThrust()
        {
            if (Instance != null) Instance.StopThrustInternal(true);
        }

        private void StartThrustInternal(Transform anchor)
        {
            if (!initialized || thrustSource == null) return;

            AudioClip clip = Library != null ? Library.playerThrustLoop : null;
            if (clip == null)
            {
                WarnMissing(AudioId.PlayerThrustLoop);
                return;
            }

            // Already looping steadily: keep it going without restarting or replaying ignition.
            if (thrustSource.isPlaying && !thrustStopping && !thrustPaused && thrustSource.clip == clip)
            {
                thrustAnchor = anchor;
                return;
            }

            // Cancel a pending fade-in or shutdown fade so a quick re-press restarts cleanly.
            if (thrustRoutine != null)
            {
                StopCoroutine(thrustRoutine);
                thrustRoutine = null;
            }

            thrustAnchor = anchor;
            thrustPaused = false;
            thrustStopping = false;
            thrustSource.Stop();
            thrustSource.clip = clip;
            thrustSource.volume = 0f;
            thrustSource.Play();
            thrustRoutine = StartCoroutine(FadeSourceTo(thrustSource, 0.9f * SfxGain, 0.1f));
            PlaySfx(AudioId.PlayerIgnition, anchor != null ? anchor.position : (Vector3?)null, 0.8f);
        }

        private void StopThrustInternal(bool playShutdown)
        {
            bool wasActive = thrustSource != null && (thrustSource.isPlaying || thrustPaused) && !thrustStopping;
            Transform anchor = thrustAnchor;
            thrustAnchor = null;
            thrustPaused = false;

            if (!wasActive || thrustSource == null) return;

            if (thrustRoutine != null)
            {
                StopCoroutine(thrustRoutine);
                thrustRoutine = null;
            }

            thrustStopping = true;
            thrustRoutine = StartCoroutine(FadeOutThrust(thrustSource, 0.12f));
            if (playShutdown)
                PlaySfx(AudioId.PlayerShutdown, anchor != null ? anchor.position : (Vector3?)null, 0.75f);
        }

        private IEnumerator FadeOutThrust(AudioSource source, float duration)
        {
            float start = source.volume;
            float elapsed = 0f;
            while (elapsed < duration && source != null)
            {
                elapsed += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(start, 0f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            if (source != null)
            {
                source.Stop();
                source.clip = null;
                source.volume = 0f;
            }
            thrustStopping = false;
            thrustRoutine = null;
        }

        private void PauseThrustInternal(bool paused)
        {
            if (thrustSource == null) return;
            if (paused)
            {
                if (thrustSource.isPlaying)
                {
                    thrustSource.Pause();
                    thrustPaused = true;
                }
            }
            else if (thrustPaused)
            {
                thrustSource.UnPause();
                thrustPaused = false;
            }
        }

        private IEnumerator FadeSourceTo(AudioSource source, float targetVolume, float duration)
        {
            float start = source.volume;
            float elapsed = 0f;
            while (elapsed < duration && source != null)
            {
                elapsed += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(start, targetVolume, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            if (source != null) source.volume = targetVolume;
        }

        // ============================================================
        //  One-shot SFX
        // ============================================================
        public static void PlaySfx(AudioId id, Vector3? position = null, float volumeScale = 1f, float pitch = 1f)
        {
            if (Instance == null) return;
            Instance.PlayInternal(id, position.HasValue, position ?? Vector3.zero, volumeScale, pitch);
        }

        public static void PlayUi(AudioId id, float volumeScale = 1f, float pitch = 1f)
        {
            if (Instance == null) return;
            Instance.PlayInternal(id, false, Vector3.zero, volumeScale, pitch);
        }

        private void PlayInternal(AudioId id, bool spatial, Vector3 position, float volumeScale, float pitch)
        {
            if (!initialized || id < 0 || id >= AudioId.Count) return;

            AudioClip clip = Library != null ? Library.Get(id) : null;
            if (clip == null)
            {
                if (Library != null) WarnMissing(id);
                return;
            }

            int index = (int)id;
            float now = Time.unscaledTime;
            if (now - lastPlayedAt[index] < MinInterval(id)) return;
            if (CountVoices(clip) >= MaxIdenticalVoices) return;

            AudioSource source = GetVoice();
            if (source == null) return;

            lastPlayedAt[index] = now;
            playCounts[index]++;
            LastSfx = id;

            source.transform.position = spatial ? position : Vector3.zero;
            source.clip = clip;
            source.loop = false;
            if (spatial)
            {
                // 3D blend gives distance falloff + stereo pan; minDistance covers the camera's 10-unit
                // z-offset so on-screen events stay at full level and far events fall off smoothly.
                source.spatialBlend = 0.85f;
                source.minDistance = 8f;
                source.maxDistance = 32f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
            }
            else
            {
                source.spatialBlend = 0f;
            }
            source.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            source.volume = Mathf.Clamp01(volumeScale) * SfxGain;
            source.Play();
        }

        private float SfxGain { get { return Mixer != null ? 1f : sfxVolume * (muted ? 0f : 1f); } }

        private int CountVoices(AudioClip clip)
        {
            int count = 0;
            for (int i = 0; i < sfxPool.Length; i++)
            {
                AudioSource source = sfxPool[i];
                if (source != null && source.isPlaying && source.clip == clip) count++;
            }
            return count;
        }

        private AudioSource GetVoice()
        {
            for (int i = 0; i < sfxPool.Length; i++)
            {
                if (!sfxPool[i].isPlaying) return sfxPool[i];
            }

            // Every voice is busy: recycle the next one in round-robin order.
            AudioSource voice = sfxPool[nextSfxVoice];
            nextSfxVoice = (nextSfxVoice + 1) % sfxPool.Length;
            voice.Stop();
            return voice;
        }

        private static float MinInterval(AudioId id)
        {
            switch (id)
            {
                case AudioId.UiHover: return 0.04f;
                case AudioId.CoinPickup: return 0.045f;
                case AudioId.TurretFire: return 0.04f;
                case AudioId.AsteroidCollision:
                case AudioId.MineExplosion:
                case AudioId.ProjectileImpact:
                case AudioId.PlayerCollision:
                case AudioId.PlayerDamage:
                case AudioId.DroneAttack: return 0.12f;
                default: return 0.05f;
            }
        }

        private void WarnMissing(AudioId id)
        {
            int index = (int)id;
            if (warnedMissing[index]) return;
            warnedMissing[index] = true;
            Debug.LogWarning("[AudioManager] No clip assigned for " + id + " in the AudioLibrary.");
        }

        public static int GetPlayCount(AudioId id)
        {
            if (Instance == null || id < 0 || id >= AudioId.Count) return 0;
            return Instance.playCounts[(int)id];
        }

        // ============================================================
        //  Volume settings (PlayerPrefs + AudioMixer)
        // ============================================================
        public static void SetMasterVolume(float value)
        {
            if (Instance != null) Instance.SetMasterVolumeInternal(value);
        }

        public static void SetMusicVolume(float value)
        {
            if (Instance != null) Instance.SetMusicVolumeInternal(value);
        }

        public static void SetSfxVolume(float value)
        {
            if (Instance != null) Instance.SetSfxVolumeInternal(value);
        }

        public static void SetMuted(bool value)
        {
            if (Instance != null) Instance.SetMutedInternal(value);
        }

        public static void ToggleMuted()
        {
            if (Instance != null) Instance.SetMutedInternal(!Instance.muted);
        }

        private void SetMasterVolumeInternal(float value)
        {
            masterVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefMaster, masterVolume);
            ApplyVolumes();
            MarkSettingsDirty();
        }

        private void SetMusicVolumeInternal(float value)
        {
            musicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefMusic, musicVolume);
            ApplyVolumes();
            MarkSettingsDirty();
        }

        private void SetSfxVolumeInternal(float value)
        {
            sfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefSfx, sfxVolume);
            ApplyVolumes();
            MarkSettingsDirty();
        }

        private void SetMutedInternal(bool value)
        {
            muted = value;
            PlayerPrefs.SetInt(PrefMuted, muted ? 1 : 0);
            ApplyVolumes();
            MarkSettingsDirty();
            FlushSettings();
        }

        public static void ReloadSettings()
        {
            if (Instance == null) return;
            Instance.LoadSettings();
            Instance.ApplyVolumes();
        }

        public static void FlushSettings()
        {
            if (Instance == null) return;
            PlayerPrefs.Save();
            Instance.settingsDirty = false;
            Instance.lastSettingsSave = Time.unscaledTime;
        }

        private void LoadSettings()
        {
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMaster, DefaultMaster));
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusic, DefaultMusic));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfx, DefaultSfx));
            muted = PlayerPrefs.GetInt(PrefMuted, 0) != 0;
        }

        private void ApplyVolumes()
        {
            if (Mixer != null)
            {
                SetMixerFloat(Mixer, "MasterVolume", muted ? -80f : ToDecibels(masterVolume));
                SetMixerFloat(Mixer, "MusicVolume", ToDecibels(musicVolume));
                SetMixerFloat(Mixer, "SfxVolume", ToDecibels(sfxVolume));
            }
            else
            {
                // Fallback when the mixer asset is unavailable: keep the game audible but quieter.
                AudioListener.volume = muted ? 0f : masterVolume;
                if (activeMusic != null) activeMusic.volume = musicVolume;
                if (inactiveMusic != null) inactiveMusic.volume = musicVolume;
            }
        }

        private static void SetMixerFloat(AudioMixer mixer, string parameter, float value)
        {
            float unused;
            if (!mixer.GetFloat(parameter, out unused)) return;
            mixer.SetFloat(parameter, value);
        }

        public static float ToDecibels(float linear)
        {
            return linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
        }

        private void MarkSettingsDirty()
        {
            settingsDirty = true;
        }

        // ============================================================
        //  Scene / lifetime handling
        // ============================================================
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Pause state belongs to the old scene. Clear it so Restart / Main Menu from the pause
            // overlay can never leave the music (or thrust loop) stuck paused in the new scene.
            if (MusicPaused) PauseMusicInternal(false);
            if (thrustPaused) PauseThrustInternal(false);
            StopThrustInternal(false);

            if (scene.name == "Gameplay") PlayMusicInternal(MusicTrack.Gameplay);
            else if (scene.name == "MainMenu") PlayMusicInternal(MusicTrack.Menu);
        }

        void Update()
        {
            if (thrustAnchor != null && thrustSource != null && thrustSource.isPlaying)
                thrustSource.transform.position = thrustAnchor.position;

            if (settingsDirty && Time.unscaledTime - lastSettingsSave > 0.5f)
                FlushSettings();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) FlushSettings();
        }

        void OnApplicationQuit()
        {
            FlushSettings();
        }

        /// <summary>Restores defaults and clears counters. Used by PlayMode tests between cases.</summary>
        public static void ResetForTests()
        {
            if (Instance == null) return;
            Instance.ResetForTestsInternal();
        }

        private void ResetForTestsInternal()
        {
            StopAllCoroutines();
            musicRoutine = null;
            thrustRoutine = null;

            if (musicA != null) { musicA.Stop(); musicA.clip = null; musicA.volume = 0f; }
            if (musicB != null) { musicB.Stop(); musicB.clip = null; musicB.volume = 0f; }
            if (thrustSource != null) { thrustSource.Stop(); thrustSource.clip = null; thrustSource.volume = 0f; }
            if (sfxPool != null)
            {
                for (int i = 0; i < sfxPool.Length; i++)
                {
                    if (sfxPool[i] == null) continue;
                    sfxPool[i].Stop();
                    sfxPool[i].clip = null;
                }
            }

            activeMusic = musicA;
            inactiveMusic = musicB;
            CurrentMusic = MusicTrack.None;
            MusicPaused = false;
            thrustPaused = false;
            thrustStopping = false;
            thrustAnchor = null;
            LastSfx = AudioId.Count;

            for (int i = 0; i < (int)AudioId.Count; i++)
            {
                lastPlayedAt[i] = 0f;
                playCounts[i] = 0;
                warnedMissing[i] = false;
            }

            masterVolume = DefaultMaster;
            musicVolume = DefaultMusic;
            sfxVolume = DefaultSfx;
            muted = false;
            PlayerPrefs.DeleteKey(PrefMaster);
            PlayerPrefs.DeleteKey(PrefMusic);
            PlayerPrefs.DeleteKey(PrefSfx);
            PlayerPrefs.DeleteKey(PrefMuted);
            settingsDirty = false;
            ApplyVolumes();
        }
    }
}
