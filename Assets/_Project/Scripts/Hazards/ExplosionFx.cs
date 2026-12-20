using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>Pooled one-shot sprite burst used when the player is hit or clears a zone.</summary>
    public class ExplosionFx : MonoBehaviour, IPooled
    {
        public float duration = 0.35f;
        public float startScale = 0.4f;
        public float endScale = 1.7f;

        private SpriteRenderer spriteRenderer;
        private float elapsed;
        private bool playing;

        void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void OnSpawned()
        {
            elapsed = 0f;
            playing = true;
            transform.localScale = Vector3.one * startScale;
            if (spriteRenderer != null) spriteRenderer.color = Color.white;
        }

        public void OnDespawned()
        {
            playing = false;
        }

        void Update()
        {
            if (!playing) return;
            elapsed += Time.unscaledDeltaTime; // keeps animating on the frozen win screen
            float t = Mathf.Clamp01(elapsed / duration);
            transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, t);
            if (spriteRenderer != null) spriteRenderer.color = new Color(1f, 1f, 1f, 1f - t);
            if (t >= 1f)
            {
                playing = false;
                if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
            }
        }
    }
}
