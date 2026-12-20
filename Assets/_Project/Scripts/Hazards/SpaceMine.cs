using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>Static floating hazard that pulses in size and colour to warn the player.</summary>
    public class SpaceMine : MonoBehaviour
    {
        public float pulseAmplitude = 0.15f;
        public float pulseSpeed = 4f;
        public Color calmColor = new Color(1f, 0.45f, 0.5f, 1f);
        public Color alertColor = new Color(1f, 1f, 0.55f, 1f);

        private Vector3 baseScale;
        private SpriteRenderer spriteRenderer;
        private float phase;
        private int playerLayer;
        private float lastBoomAt = -10f;

        void Awake()
        {
            baseScale = transform.localScale;
            spriteRenderer = GetComponent<SpriteRenderer>();
            phase = transform.position.x * 0.37f + transform.position.y * 0.21f;
            playerLayer = LayerMask.NameToLayer("Player");
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other.gameObject.layer != playerLayer) return;
            if (Time.time - lastBoomAt < 0.5f) return;
            lastBoomAt = Time.time;
            AudioManager.PlaySfx(AudioId.MineExplosion, transform.position, 0.9f, Random.Range(0.94f, 1.06f));
        }

        void Update()
        {
            if (LevelManager.Instance != null && !LevelManager.Instance.IsPlaying) return;
            float t = (Mathf.Sin(Time.time * pulseSpeed + phase) + 1f) * 0.5f;
            transform.localScale = baseScale * (1f + t * pulseAmplitude);
            if (spriteRenderer != null) spriteRenderer.color = Color.Lerp(calmColor, alertColor, t);
        }
    }
}
