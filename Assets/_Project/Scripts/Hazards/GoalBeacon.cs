using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>Reach this beacon at the top of the zone to complete the level.</summary>
    public class GoalBeacon : MonoBehaviour
    {
        public Transform visual;
        public float bobAmplitude = 0.18f;
        public float bobSpeed = 2f;

        private Vector3 baseLocalPosition;
        private float phase;
        private int playerLayer;
        private bool triggered;

        void Awake()
        {
            if (visual == null) visual = transform;
            baseLocalPosition = visual.localPosition;
            phase = transform.position.x + transform.position.y;
            playerLayer = LayerMask.NameToLayer("Player");
            triggered = false;
        }

        void Update()
        {
            if (visual == null) return;
            if (LevelManager.Instance != null && !LevelManager.Instance.IsPlaying) return;
            visual.localPosition = baseLocalPosition +
                new Vector3(0f, Mathf.Sin(Time.time * bobSpeed + phase) * bobAmplitude, 0f);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (triggered) return;
            if (other.gameObject.layer != playerLayer) return;
            triggered = true;
            AudioManager.PlaySfx(AudioId.BeaconActivate, transform.position, 0.85f);
            if (LevelManager.Instance != null) LevelManager.Instance.Win();
        }
    }
}
