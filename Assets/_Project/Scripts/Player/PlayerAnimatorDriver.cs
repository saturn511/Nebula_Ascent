using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Feeds the Animator parameters from the player's physics state.
    /// The Animator Controller has four states: Idle, Thrust, Fall and Hurt.
    /// </summary>
    public class PlayerAnimatorDriver : MonoBehaviour
    {
        public Animator animator;
        public PlayerController controller;

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (controller == null) controller = GetComponent<PlayerController>();
        }

        void Update()
        {
            if (animator == null || controller == null) return;
            animator.SetBool("IsGrounded", controller.IsGrounded);
            animator.SetBool("IsThrusting", controller.IsThrusting);
        }

        /// <summary>Returns the Animator state currently playing (used by the HUD debug line and tests).</summary>
        public string CurrentStateName()
        {
            if (animator == null) return "None";
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (info.IsName("Hurt")) return "Hurt";
            if (info.IsName("Thrust")) return "Thrust";
            if (info.IsName("Fall")) return "Fall";
            if (info.IsName("Idle")) return "Idle";
            return info.shortNameHash.ToString();
        }
    }
}
