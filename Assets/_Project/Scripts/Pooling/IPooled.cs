namespace SpaceAdventure
{
    /// <summary>
    /// Implemented by pooled objects (coins, bullets, asteroids, explosion effects).
    /// PoolManager calls these when an object is taken from / returned to its pool.
    /// </summary>
    public interface IPooled
    {
        void OnSpawned();
        void OnDespawned();
    }
}
