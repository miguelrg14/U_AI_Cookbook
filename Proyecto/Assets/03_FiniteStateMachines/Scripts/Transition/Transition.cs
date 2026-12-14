// Miguel Rodriguez Gallego
using UnityEngine;

namespace AICookbook.FiniteStateMachines
{
    using AICookbook.Shared;


    /// <summary>
    ///     Used to establish conditions to reach a target state and make a transition to it
    /// </summary>
    public class Transition : MonoBehaviour
    {
        /// <summary>
        ///     The state this transition leads to.
        /// </summary>
        public State targetState;

        /// <summary>
        ///     The condition that triggers the transition
        /// </summary>
        public ICondition[] conditions;

        /// <summary> Answer of each condition the last time the state machine checked this transition </summary>
        public bool[] LastResults { get; private set; } = new bool[0];

        /// <summary> Frame of that check (-1: never checked) </summary>
        public int LastCheckFrame { get; private set; } = -1;

        internal void Record(int index, bool result)
        {
            if (LastResults.Length != conditions.Length) LastResults = new bool[conditions.Length];
            LastResults[index] = result;
            LastCheckFrame = Time.frameCount;
        }

        /// <summary>
        ///     Gets conditions that are in gameobject at the beginning
        /// </summary>
        void Awake()
        {
            conditions = GetComponents<ICondition>();
        }
    }
}
