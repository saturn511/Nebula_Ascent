using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>Pooled pick-up. Triggered by the player's collider or magnet radius.</summary>
    public class Coin : MonoBehaviour, IPooled
    {
        public float bobAmplitude = 0.12f;
        public float bobSpeed = 3f;

        private int playerLayer;
        private Vector3 basePosition;
        private float phase;
        private bool collected;

        void Awake()
        {
            playerLayer = LayerMask.NameToLayer("Player");
        }

        public void OnSpawned()
        {
            collected = false;
            basePosition = transform.position;
            phase = (basePosition.x + basePosition.y) * 0.7f;
        }

        public void OnDespawned()
        {
            // Keep 'collected' as-is here. When a coin overlaps both the player capsule and the
            // magnet trigger, Unity can deliver a second OnTriggerEnter2D in the same physics step;
            // OnSpawned resets the flag for the next pooled use, so the second callback cannot
            // award (or sound) the same coin twice.
        }

        void Update()
        {
            if (collected) return;
            transform.position = new Vector3(
                basePosition.x,
                basePosition.y + Mathf.Sin(Time.time * bobSpeed + phase) * bobAmplitude,
                0f);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (collected) return;
            if (other.gameObject.layer != playerLayer) return;
            // Do not collect coins after the zone has been won, lost or paused.
            if (LevelManager.Instance != null && !LevelManager.Instance.IsPlaying) return;

            collected = true;
            if (LevelManager.Instance != null) LevelManager.Instance.CollectCoin(transform.position);
            if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
        }
    }
}
