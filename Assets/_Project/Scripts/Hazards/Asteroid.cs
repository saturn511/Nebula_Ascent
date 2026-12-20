using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Pooled kinematic drifting rock. It damages the player through its trigger collider
    /// (DamageOnContact) and removes itself after a lifetime so the pool recycles it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Asteroid : MonoBehaviour, IPooled
    {
        public float lifeTime = 14f;

        private Rigidbody2D body;
        private float elapsed;
        private float spinDegreesPerSecond;
        private int playerLayer;
        private float lastImpactAt = -10f;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            playerLayer = LayerMask.NameToLayer("Player");
        }

        public void OnSpawned()
        {
            elapsed = 0f;
            spinDegreesPerSecond = 0f;
            lastImpactAt = -10f;
        }

        public void OnDespawned()
        {
            if (body != null) body.linearVelocity = Vector2.zero;
        }

        public void Init(Vector2 velocity, float spin)
        {
            body.linearVelocity = velocity;
            spinDegreesPerSecond = spin;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other.gameObject.layer != playerLayer) return;
            if (Time.time - lastImpactAt < 0.25f) return;
            lastImpactAt = Time.time;
            AudioManager.PlaySfx(AudioId.AsteroidCollision, transform.position, 0.85f, Random.Range(0.9f, 1.08f));
        }

        void Update()
        {
            if (LevelManager.Instance != null && !LevelManager.Instance.IsPlaying) return;
            elapsed += Time.deltaTime;
            transform.Rotate(0f, 0f, spinDegreesPerSecond * Time.deltaTime);
            if (elapsed >= lifeTime)
            {
                if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
            }
        }
    }
}
