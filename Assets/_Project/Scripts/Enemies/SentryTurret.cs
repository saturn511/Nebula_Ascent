using System.Collections.Generic;
using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Stationary enemy with a four-state FSM:
    /// Idle (scan for player) -> Aim (brief telegraph) -> Fire (shoot one pooled bullet)
    /// -> Cooldown (wait before aiming again).
    /// </summary>
    public class SentryTurret : EnemyBase
    {
        [Header("Tuning")]
        public float detectRange = 9f;
        public float aimDuration = 0.5f;
        public float fireFlashDuration = 0.15f;
        public float fireCooldown = 1.8f;
        public float bulletSpeed = 5.5f;

        [Header("References")]
        public GameObject bulletPrefab;
        public Transform firePoint;
        public SpriteRenderer muzzleRenderer;
        public Color idleColor = new Color(0.75f, 0.8f, 0.95f, 1f);
        public Color aimColor = new Color(1f, 0.85f, 0.3f, 1f);
        public Color fireColor = new Color(1f, 0.35f, 0.35f, 1f);

        private Transform player;

        void Start()
        {
            if (firePoint == null) firePoint = transform;
            if (LevelManager.Instance != null && LevelManager.Instance.Player != null)
                player = LevelManager.Instance.Player.transform;
            ChangeState(new IdleState(this));
        }

        public bool PlayerInRange()
        {
            if (player == null) return false;
            return Vector2.Distance(transform.position, player.position) <= detectRange;
        }

        public void SetTint(Color color)
        {
            if (muzzleRenderer != null) muzzleRenderer.color = color;
        }

        public void FireBullet()
        {
            if (bulletPrefab == null || PoolManager.Instance == null || player == null) return;
            Vector2 direction = ((Vector2)player.position - (Vector2)firePoint.position).normalized;
            AudioManager.PlaySfx(AudioId.TurretFire, firePoint.position, 0.75f, Random.Range(0.95f, 1.05f));
            GameObject bullet = PoolManager.Instance.Spawn(bulletPrefab, firePoint.position, Quaternion.identity);
            if (bullet == null) return;
            Projectile projectile = bullet.GetComponent<Projectile>();
            if (projectile != null) projectile.Init(direction * bulletSpeed);
        }

        // ---------------- FSM states ----------------

        private class IdleState : IEnemyState
        {
            private readonly SentryTurret turret;
            public IdleState(SentryTurret t) { turret = t; }
            public void Enter() { turret.SetTint(turret.idleColor); }
            public void Exit() { }
            public void Tick()
            {
                if (turret.PlayerInRange()) turret.ChangeState(new AimState(turret));
            }
        }

        private class AimState : IEnemyState
        {
            private readonly SentryTurret turret;
            private float timer;
            public AimState(SentryTurret t) { turret = t; }
            public void Enter() { timer = 0f; turret.SetTint(turret.aimColor); }
            public void Exit() { }
            public void Tick()
            {
                if (!turret.PlayerInRange()) { turret.ChangeState(new IdleState(turret)); return; }
                timer += Time.deltaTime;
                if (timer >= turret.aimDuration) turret.ChangeState(new FireState(turret));
            }
        }

        private class FireState : IEnemyState
        {
            private readonly SentryTurret turret;
            private float timer;
            public FireState(SentryTurret t) { turret = t; }
            public void Enter()
            {
                timer = 0f;
                turret.SetTint(turret.fireColor);
                turret.FireBullet();
            }
            public void Exit() { }
            public void Tick()
            {
                timer += Time.deltaTime;
                if (timer >= turret.fireFlashDuration) turret.ChangeState(new CooldownState(turret));
            }
        }

        private class CooldownState : IEnemyState
        {
            private readonly SentryTurret turret;
            private float timer;
            public CooldownState(SentryTurret t) { turret = t; }
            public void Enter() { timer = 0f; turret.SetTint(turret.idleColor); }
            public void Exit() { }
            public void Tick()
            {
                timer += Time.deltaTime;
                if (timer >= turret.fireCooldown)
                {
                    if (turret.PlayerInRange()) turret.ChangeState(new AimState(turret));
                    else turret.ChangeState(new IdleState(turret));
                }
            }
        }
    }
}
