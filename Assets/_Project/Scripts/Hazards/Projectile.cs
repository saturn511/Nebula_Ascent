using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Pooled kinematic bullet fired by the Sentry Turret. Moves with Rigidbody2D velocity and
    /// returns to the pool after its lifetime or one frame after touching the player.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Projectile : MonoBehaviour, IPooled
    {
        public float maxLifeTime = 3.5f;

        private Rigidbody2D body;
        private int playerLayer;
        private float elapsed;
        private bool pendingDespawn;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            playerLayer = LayerMask.NameToLayer("Player");
        }

        public void OnSpawned()
        {
            elapsed = 0f;
            pendingDespawn = false;
        }

        public void OnDespawned()
        {
            pendingDespawn = false;
            if (body != null) body.linearVelocity = Vector2.zero;
        }

        public void Init(Vector2 velocity)
        {
            body.linearVelocity = velocity;
        }

        void Update()
        {
            if (pendingDespawn)
            {
                Despawn();
                return;
            }
            if (LevelManager.Instance != null && !LevelManager.Instance.IsPlaying) return;
            elapsed += Time.deltaTime;
            if (elapsed >= maxLifeTime) Despawn();
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            // Despawn next frame so PlayerHealth still receives the same trigger callback.
            if (other.gameObject.layer == playerLayer)
            {
                AudioManager.PlaySfx(AudioId.ProjectileImpact, transform.position, 0.75f, 0.95f);
                pendingDespawn = true;
            }
        }

        private void Despawn()
        {
            if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
        }
    }
}
