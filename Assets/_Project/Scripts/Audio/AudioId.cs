namespace SpaceAdventure
{
    /// <summary>
    /// Every sound the game can play. The enum is the single key used by <see cref="AudioLibrary"/>
    /// and <see cref="AudioManager"/>, so call sites never pass raw AudioClips around.
    /// </summary>
    public enum AudioId
    {
        PlayerIgnition = 0,
        PlayerThrustLoop,
        PlayerShutdown,
        PlayerLaunch,
        PlayerLanding,
        PlayerRefuel,
        PlayerDamage,
        PlayerDeath,
        PlayerRespawn,

        CoinPickup,
        BeaconActivate,
        LevelComplete,
        LevelFailure,

        AsteroidCollision,
        MineExplosion,
        TurretFire,
        ProjectileImpact,
        DroneAttack,
        PlayerCollision,
        EnemyDestroyed,

        UiClick,
        UiHover,
        UiPause,
        UiResume,
        UiPurchase,
        UiInsufficient,
        UiUnlock,
        UiLevelSelect,
        UiLocked,

        /// <summary>Not a sound: array size sentinel.</summary>
        Count
    }

    /// <summary>Background music states. Victory and defeat stings do not loop.</summary>
    public enum MusicTrack
    {
        None = 0,
        Menu,
        Gameplay,
        Shop,
        Victory,
        Defeat
    }
}
