using UnityEngine;

namespace SpaceAdventure
{
    public enum JetpackUnlockType
    {
        Default,
        Coins,
        LevelComplete
    }

    /// <summary>
    /// One ScriptableObject asset per jetpack design. Cosmetic + unlock rule only.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Adventure/Jetpack Data", fileName = "JetpackData")]
    public class JetpackData : ScriptableObject
    {
        public string id = "jetpack";
        public string displayName = "Jetpack";
        [TextArea] public string description = "";
        public Sprite worldSprite;
        public Color tintColor = Color.white;
        public JetpackUnlockType unlockType = JetpackUnlockType.Coins;
        public int price = 150;
        [Tooltip("Only used when unlockType is LevelComplete: the zone number that must be cleared.")]
        public int requiredLevelNumber = 10;
    }
}
