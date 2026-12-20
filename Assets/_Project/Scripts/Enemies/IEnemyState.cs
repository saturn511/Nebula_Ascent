namespace SpaceAdventure
{
    /// <summary>
    /// One state of an enemy Finite State Machine (State pattern).
    /// Each state owns what happens when it starts, ticks every frame and ends.
    /// </summary>
    public interface IEnemyState
    {
        void Enter();
        void Tick();
        void Exit();
    }
}
