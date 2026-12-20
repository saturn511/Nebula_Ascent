using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Jetpack flight using Rigidbody2D physics. Hold to apply an upward force (burns fuel),
    /// release to fall, land on a platform to refill fuel and set a respawn checkpoint.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Flight tuning")]
        public float maxRiseSpeed = 9f;
        public float maxFallSpeed = -13f;
        public float fuelDrainPerSecond = 18f;
        public float fuelRefillPerSecond = 90f;
        public float maxHorizontalSpeed = 6.5f;
        public float horizontalAcceleration = 30f;
        public float horizontalBrake = 35f;

        [Header("Runtime state (read only)")]
        public float MaxFuel = 100f;
        public float Fuel = 100f;
        public bool IsGrounded;
        public bool IsThrusting;

        [Header("Stats from upgrades (set by ApplyStats)")]
        public float ThrustForce = 32f;

        public float FuelNormalized
        {
            get { return MaxFuel <= 0f ? 0f : Mathf.Clamp01(Fuel / MaxFuel); }
        }

        public Rigidbody2D Body { get; private set; }
        public Vector2 Checkpoint { get; private set; }
        public bool HasCheckpoint { get; private set; }

        private PlayerInputReader input;
        private PlayerHealth health;
        private int groundLayer;
        private float killY = -1000f;
        private bool wasThrusting;
        private bool wasGrounded;
        private bool landedOnce;

        void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            input = GetComponent<PlayerInputReader>();
            health = GetComponent<PlayerHealth>();
            groundLayer = LayerMask.NameToLayer("Ground");
        }

        public void ApplyStats(PlayerStats stats)
        {
            ThrustForce = stats.thrustForce;
            MaxFuel = stats.maxFuel;
            Fuel = MaxFuel;
        }

        public void SetKillY(float y) { killY = y; }

        public void SetCheckpoint(Vector2 position)
        {
            Checkpoint = position;
            HasCheckpoint = true;
        }

        public void Teleport(Vector2 position)
        {
            Body.position = position;
            Body.linearVelocity = Vector2.zero;
            IsGrounded = false;
        }

        private bool IsLevelPlaying
        {
            get { return LevelManager.Instance != null && LevelManager.Instance.IsPlaying; }
        }

        void FixedUpdate()
        {
            if (health != null && health.IsDead)
            {
                IsThrusting = false;
                UpdateThrustAudio();
                wasGrounded = false;
                return;
            }
            if (!IsLevelPlaying)
            {
                // Keep wasGrounded intact: resuming from pause while standing on a pad must not
                // replay the landing sound.
                IsThrusting = false;
                UpdateThrustAudio();
                return;
            }

            bool wantsThrust = input != null && input.ThrustHeld;
            IsThrusting = wantsThrust && Fuel > 0f;
            UpdateThrustAudio();

            // Landing is the refuel moment in this game: play the touch-down thud and, if the
            // tank was running low, the refuel chime once per landing (never every frame).
            bool groundedNow = IsGrounded;
            if (groundedNow && !wasGrounded) OnLanded();
            wasGrounded = groundedNow;

            if (IsThrusting)
            {
                Body.AddForce(Vector2.up * ThrustForce, ForceMode2D.Force);
                Fuel -= fuelDrainPerSecond * Time.fixedDeltaTime;
                if (Fuel < 0f) Fuel = 0f;
            }
            else if (IsGrounded)
            {
                Fuel += fuelRefillPerSecond * Time.fixedDeltaTime;
                if (Fuel > MaxFuel) Fuel = MaxFuel;
            }

            // Steering (A / D or arrow keys) + vertical speed limits, so flight feels controlled.
            // Steering is done by setting velocity directly because the platforms are frictionless.
            float horizontalInput = input != null ? input.Horizontal : 0f;
            float targetVelocityX = horizontalInput * maxHorizontalSpeed;
            float changeRate = Mathf.Abs(horizontalInput) > 0.01f ? horizontalAcceleration : horizontalBrake;

            Vector2 velocity = Body.linearVelocity;
            velocity.x = Mathf.MoveTowards(velocity.x, targetVelocityX, changeRate * Time.fixedDeltaTime);
            if (velocity.y > maxRiseSpeed) velocity.y = maxRiseSpeed;
            if (velocity.y < maxFallSpeed) velocity.y = maxFallSpeed;
            Body.linearVelocity = velocity;

            // Fell off the bottom of the zone: respawn at the last landing spot and lose 1 HP.
            if (Body.position.y < killY)
            {
                Vector2 respawn = HasCheckpoint ? Checkpoint : new Vector2(0f, 1.5f);
                Teleport(respawn + new Vector2(0f, 0.3f));
                AudioManager.PlaySfx(AudioId.PlayerRespawn, respawn, 0.8f);
                if (health != null) health.TakeDamage(1, Vector2.zero, true);
            }
        }

        private void UpdateThrustAudio()
        {
            if (IsThrusting == wasThrusting) return;
            wasThrusting = IsThrusting;
            if (IsThrusting) AudioManager.StartThrust(transform);
            else AudioManager.StopThrust();
        }

        private void OnLanded()
        {
            // The first touchdown is just the player settling onto the start pad at spawn.
            if (!landedOnce)
            {
                landedOnce = true;
                return;
            }

            AudioManager.PlaySfx(AudioId.PlayerLanding, transform.position, 0.7f);
            if (Fuel < MaxFuel * 0.6f)
                AudioManager.PlaySfx(AudioId.PlayerRefuel, transform.position, 0.75f);
        }

        void OnCollisionStay2D(Collision2D collision)
        {
            if (collision.collider.gameObject.layer != groundLayer) return;

            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.y > 0.5f)
                {
                    IsGrounded = true;
                    if (IsLevelPlaying) SetCheckpoint(Body.position);
                    return;
                }
            }
        }

        void OnCollisionExit2D(Collision2D collision)
        {
            if (collision.collider.gameObject.layer == groundLayer) IsGrounded = false;
        }
    }
}
