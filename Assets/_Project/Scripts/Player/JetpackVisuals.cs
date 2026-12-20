using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Applies the selected JetpackData design to the player's jetpack sprite and colour.
    /// </summary>
    public class JetpackVisuals : MonoBehaviour
    {
        public SpriteRenderer jetpackRenderer;
        public JetpackData Current { get; private set; }

        public void Apply(JetpackData data)
        {
            Current = data;
            if (data == null || jetpackRenderer == null) return;
            jetpackRenderer.sprite = data.worldSprite;
            jetpackRenderer.color = data.tintColor;
        }
    }
}
