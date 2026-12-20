using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Flying enemy with a four-state FSM:
    /// Patrol (ping-pong along a lane) -> Chase (player inside chaseRange) -> Attack (short lunge)
    /// -> Return (back to home lane) -> Patrol.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PatrolDrone : EnemyBase
    {
        [Header("Tuning")]
        public float patrolSpeed = 1.5f;
        public float chaseSpeed = 2.6f;
        public float attackSpeed = 5.5f;
        public float returnSpeed = 2.4f;
        public float chaseRange = 4.5f;
        public float attackRange = 1.6f;
        public float loseRange = 6.5f;
        public float attackDuration = 0.55f;
        public float verticalRange = 2.2f;

        public Vector2 Home { get; private set; }
        public float MinX { get; private set; }
        public float MaxX { get; private set; }

        private Rigidbody2D body;
        private Transform player;
        private int moveDirection = 1;

        public Rigidbody2D Body { get { return body; } }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            Home = transform.position;
            MinX = Home.x - 3.5f;
            MaxX = Home.x + 3.5f;
        }

        public void Init(Vector2 home, float minX, float maxX)
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            Home = home;
            MinX = minX;
            MaxX = maxX;
            body.position = home;
            transform.position = home;
        }

        void Start()
        {
            if (LevelManager.Instance != null && LevelManager.Instance.Player != null)
                player = LevelManager.Instance.Player.transform;
            ChangeState(new PatrolState(this));
        }

        public float DistanceToPlayer()
        {
            if (player == null) return float.MaxValue;
            return Vector2.Distance(body.position, player.position);
        }

        public void PlayAttackSound()
        {
            AudioManager.PlaySfx(AudioId.DroneAttack, transform.position, 0.8f, Random.Range(0.95f, 1.06f));
        }

        // ---------------- FSM states ----------------

        private class PatrolState : IEnemyState
        {
            private readonly PatrolDrone drone;
            public PatrolState(PatrolDrone d) { drone = d; }
            public void Enter() { }
            public void Exit() { }

            public void Tick()
            {
                Vector2 pos = drone.body.position;
                if (pos.x <= drone.MinX) drone.moveDirection = 1;
                else if (pos.x >= drone.MaxX) drone.moveDirection = -1;

                // Horizontal sweep plus a gentle spring back to the home height.
                drone.body.linearVelocity = new Vector2(
                    drone.moveDirection * drone.patrolSpeed,
                    (drone.Home.y - pos.y) * 2f);

                if (drone.DistanceToPlayer() < drone.chaseRange)
                    drone.ChangeState(new ChaseState(drone));
            }
        }

        private class ChaseState : IEnemyState
        {
            private readonly PatrolDrone drone;
            public ChaseState(PatrolDrone d) { drone = d; }
            public void Enter() { }
            public void Exit() { }

            public void Tick()
            {
                if (drone.player == null) { drone.ChangeState(new ReturnState(drone)); return; }

                Vector2 pos = drone.body.position;
                float distance = drone.DistanceToPlayer();

                if (distance > drone.loseRange) { drone.ChangeState(new ReturnState(drone)); return; }
                if (distance <= drone.attackRange) { drone.ChangeState(new AttackState(drone)); return; }

                // Steer toward the player but stay near the patrol lane vertically.
                Vector2 target = drone.player.position;
                target.y = Mathf.Clamp(target.y, drone.Home.y - drone.verticalRange, drone.Home.y + drone.verticalRange);
                Vector2 direction = (target - pos).normalized;
                drone.body.linearVelocity = direction * drone.chaseSpeed;
            }
        }

        private class AttackState : IEnemyState
        {
            private readonly PatrolDrone drone;
            private Vector2 lungeDirection;
            private float timer;

            public AttackState(PatrolDrone d) { drone = d; }

            public void Enter()
            {
                timer = 0f;
                lungeDirection = drone.player != null
                    ? ((Vector2)drone.player.position - drone.body.position).normalized
                    : Vector2.down;
                drone.PlayAttackSound();
            }

            public void Exit() { }

            public void Tick()
            {
                timer += Time.deltaTime;
                drone.body.linearVelocity = lungeDirection * drone.attackSpeed;

                if (timer >= drone.attackDuration)
                {
                    if (drone.DistanceToPlayer() < drone.chaseRange)
                        drone.ChangeState(new ChaseState(drone));
                    else
                        drone.ChangeState(new ReturnState(drone));
                }
            }
        }

        private class ReturnState : IEnemyState
        {
            private readonly PatrolDrone drone;
            public ReturnState(PatrolDrone d) { drone = d; }
            public void Enter() { }
            public void Exit() { }

            public void Tick()
            {
                // The player came back into range while returning: chase again.
                if (drone.DistanceToPlayer() < drone.chaseRange)
                {
                    drone.ChangeState(new ChaseState(drone));
                    return;
                }

                Vector2 toHome = drone.Home - drone.body.position;
                if (toHome.magnitude < 0.25f)
                {
                    drone.body.linearVelocity = Vector2.zero;
                    drone.ChangeState(new PatrolState(drone));
                    return;
                }
                drone.body.linearVelocity = toHome.normalized * drone.returnSpeed;
            }
        }
    }
}
