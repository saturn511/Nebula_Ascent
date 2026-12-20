using UnityEngine;
using UnityEngine.Audio;

namespace SpaceAdventure
{
    /// <summary>
    /// Inspector-friendly list of every clip used by the game, grouped by purpose.
    /// The asset lives in Assets/Audio/Resources so the persistent AudioManager can load it
    /// without any scene wiring. All clips are original, procedurally synthesised assets
    /// (see Assets/Audio/AUDIO_CREDITS.md).
    /// </summary>
    [CreateAssetMenu(menuName = "Space Adventure/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrary : ScriptableObject
    {
        [Header("Mixer")]
        public AudioMixer mixer;

        [Header("Music (loops except Victory / Defeat)")]
        public AudioClip menuMusic;
        public AudioClip gameplayMusic;
        public AudioClip shopMusic;
        public AudioClip victoryMusic;
        public AudioClip defeatMusic;

        [Header("Player")]
        public AudioClip playerIgnition;
        public AudioClip playerThrustLoop;
        public AudioClip playerShutdown;
        public AudioClip playerLaunch;
        public AudioClip playerLanding;
        public AudioClip playerRefuel;
        public AudioClip playerDamage;
        public AudioClip playerDeath;
        public AudioClip playerRespawn;

        [Header("Pickups and run events")]
        public AudioClip coinPickup;
        public AudioClip beaconActivate;
        public AudioClip levelComplete;
        public AudioClip levelFailure;

        [Header("Hazards and enemies (spatial)")]
        public AudioClip asteroidCollision;
        public AudioClip mineExplosion;
        public AudioClip turretFire;
        public AudioClip projectileImpact;
        public AudioClip droneAttack;
        public AudioClip playerCollision;
        public AudioClip enemyDestroyed;

        [Header("UI (2D)")]
        public AudioClip uiClick;
        public AudioClip uiHover;
        public AudioClip uiPause;
        public AudioClip uiResume;
        public AudioClip uiPurchase;
        public AudioClip uiInsufficient;
        public AudioClip uiUnlock;
        public AudioClip uiLevelSelect;
        public AudioClip uiLocked;

        public AudioClip Get(AudioId id)
        {
            switch (id)
            {
                case AudioId.PlayerIgnition: return playerIgnition;
                case AudioId.PlayerThrustLoop: return playerThrustLoop;
                case AudioId.PlayerShutdown: return playerShutdown;
                case AudioId.PlayerLaunch: return playerLaunch;
                case AudioId.PlayerLanding: return playerLanding;
                case AudioId.PlayerRefuel: return playerRefuel;
                case AudioId.PlayerDamage: return playerDamage;
                case AudioId.PlayerDeath: return playerDeath;
                case AudioId.PlayerRespawn: return playerRespawn;

                case AudioId.CoinPickup: return coinPickup;
                case AudioId.BeaconActivate: return beaconActivate;
                case AudioId.LevelComplete: return levelComplete;
                case AudioId.LevelFailure: return levelFailure;

                case AudioId.AsteroidCollision: return asteroidCollision;
                case AudioId.MineExplosion: return mineExplosion;
                case AudioId.TurretFire: return turretFire;
                case AudioId.ProjectileImpact: return projectileImpact;
                case AudioId.DroneAttack: return droneAttack;
                case AudioId.PlayerCollision: return playerCollision;
                case AudioId.EnemyDestroyed: return enemyDestroyed;

                case AudioId.UiClick: return uiClick;
                case AudioId.UiHover: return uiHover;
                case AudioId.UiPause: return uiPause;
                case AudioId.UiResume: return uiResume;
                case AudioId.UiPurchase: return uiPurchase;
                case AudioId.UiInsufficient: return uiInsufficient;
                case AudioId.UiUnlock: return uiUnlock;
                case AudioId.UiLevelSelect: return uiLevelSelect;
                case AudioId.UiLocked: return uiLocked;
                default: return null;
            }
        }

        public AudioClip GetMusic(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.Menu: return menuMusic;
                case MusicTrack.Gameplay: return gameplayMusic;
                case MusicTrack.Shop: return shopMusic;
                case MusicTrack.Victory: return victoryMusic;
                case MusicTrack.Defeat: return defeatMusic;
                default: return null;
            }
        }
    }
}
