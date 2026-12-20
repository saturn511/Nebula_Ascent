using System;
using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Player hit points. Hazards call TakeDamage through contact triggers; a short
    /// invulnerability window prevents losing several hearts from one collision.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerHealth : MonoBehaviour
    {
        [Header("Tuning")]
        public int baseMaxHp = 3;
        public float invulnerabilityDuration = 1.2f;

        public int MaxHp { get; private set; }
        public int CurrentHp { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsInvulnerable { get { return Time.time < invulnerableUntil; } }

        public event Action<int, int> OnHealthChanged;
        public event Action OnDied;

        private float invulnerableUntil;
        private Rigidbody2D body;
        private Animator animator;
        private SpriteRenderer bodyRenderer;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            animator = GetComponent<Animator>();
            bodyRenderer = GetComponent<SpriteRenderer>();
            MaxHp = baseMaxHp;
            CurrentHp = MaxHp;
        }

        public void ApplyStats(PlayerStats stats)
        {
            MaxHp = Mathf.Max(1, stats.maxHp);
            CurrentHp = MaxHp;
            IsDead = false;
            invulnerableUntil = 0f;
            if (OnHealthChanged != null) OnHealthChanged(CurrentHp, MaxHp);
        }

        public bool TakeDamage(int amount, Vector2 knockback, bool ignoreInvulnerability = false)
        {
            if (IsDead) return false;
            if (LevelManager.Instance != null && !LevelManager.Instance.IsPlaying) return false;
            if (!ignoreInvulnerability && IsInvulnerable) return false;

            CurrentHp = Mathf.Max(0, CurrentHp - amount);
            invulnerableUntil = Time.time + invulnerabilityDuration;

            if (knockback != Vector2.zero && body != null) body.linearVelocity = knockback;
            if (animator != null) animator.SetTrigger("Hurt");
            if (OnHealthChanged != null) OnHealthChanged(CurrentHp, MaxHp);

            if (CurrentHp <= 0)
            {
                IsDead = true;
                AudioManager.PlaySfx(AudioId.PlayerDeath, transform.position, 0.9f);
                if (OnDied != null) OnDied();
            }
            else
            {
                AudioManager.PlaySfx(AudioId.PlayerDamage, transform.position, 0.8f);
            }
            return true;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            DamageOnContact hazard = other.GetComponent<DamageOnContact>();
            if (hazard == null) return;

            // Knock the player away from the hazard (sideways + a little upward).
            float side = transform.position.x - other.transform.position.x;
            side = Mathf.Abs(side) < 0.05f ? 1f : Mathf.Sign(side);
            Vector2 knockback = new Vector2(side * hazard.knockback, Mathf.Max(3.5f, hazard.knockback * 0.7f));
            bool applied = TakeDamage(hazard.damage, knockback);
            if (!applied) return;

            // Hazards with their own impact sound (asteroid, mine, bullet) already played it.
            // Anything else that only has DamageOnContact gets a generic hull thud here.
            bool hasOwnImpactSound =
                other.GetComponent<Asteroid>() != null ||
                other.GetComponent<SpaceMine>() != null ||
                other.GetComponent<Projectile>() != null;
            if (!hasOwnImpactSound)
                AudioManager.PlaySfx(AudioId.PlayerCollision, transform.position, 0.65f);
        }

        void Update()
        {
            if (bodyRenderer == null) return;
            if (IsDead)
            {
                bodyRenderer.color = new Color(1f, 0.4f, 0.4f, 1f);
            }
            else if (IsInvulnerable)
            {
                float blink = Mathf.PingPong(Time.time * 10f, 1f);
                bodyRenderer.color = new Color(1f, 1f, 1f, 0.35f + 0.65f * blink);
            }
            else
            {
                bodyRenderer.color = Color.white;
            }
        }
    }
}
