// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     A yes/no question about the world, as a component: the branches of a decision tree and the transitions of a
    ///     state machine ask it every frame. Subclasses override <see cref="Test"/>.
    /// </summary>
    public abstract class ICondition : MonoBehaviour
    {
        /// <summary> True when the condition holds right now </summary>
        public abstract bool Test();
    }
}
