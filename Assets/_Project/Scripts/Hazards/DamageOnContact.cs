using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Put this on any hazard trigger collider. PlayerHealth reads it on contact.
    /// </summary>
    public class DamageOnContact : MonoBehaviour
    {
        public int damage = 1;
        public float knockback = 6f;
    }
}
