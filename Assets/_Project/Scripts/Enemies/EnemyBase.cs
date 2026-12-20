using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Shared base for FSM enemies: stores the current state and switches between states safely.
    /// AI only runs while the level is being played (not paused, won or lost).
    /// </summary>
    public abstract class EnemyBase : MonoBehaviour
    {
        public IEnemyState CurrentState { get; private set; }

        public string CurrentStateName
        {
            get { return CurrentState == null ? "None" : CurrentState.GetType().Name; }
        }

        public void ChangeState(IEnemyState newState)
        {
            if (CurrentState != null) CurrentState.Exit();
            CurrentState = newState;
            if (CurrentState != null) CurrentState.Enter();
        }

        protected bool IsLevelPlaying
        {
            get { return LevelManager.Instance != null && LevelManager.Instance.IsPlaying; }
        }

        protected virtual void Update()
        {
            if (!IsLevelPlaying) return;
            if (CurrentState != null) CurrentState.Tick();
        }
    }
}
