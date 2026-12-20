using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Smoothly follows the player vertically. X stays at the zone centre so the layout is stable.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public float smoothTime = 0.18f;
        public float minY = 3f;
        public float lookAheadY = 1.2f;

        private float velocityY;

        public void SetTarget(Transform newTarget, float startY)
        {
            target = newTarget;
            minY = startY + 2f;
            velocityY = 0f;
            if (target == null) return;
            Vector3 p = transform.position;
            p.x = 0f;
            p.y = Mathf.Max(minY, target.position.y + lookAheadY);
            transform.position = p;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float desiredY = Mathf.Max(minY, target.position.y + lookAheadY);
            Vector3 p = transform.position;
            p.x = 0f;
            p.y = Mathf.SmoothDamp(p.y, desiredY, ref velocityY, smoothTime);
            transform.position = p;
        }
    }
}
