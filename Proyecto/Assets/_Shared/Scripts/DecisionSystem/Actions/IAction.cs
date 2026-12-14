// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     Something an agent can do, as a component. Decision trees return one of these and state machines run the
    ///     one of their active state every frame. Subclasses override <see cref="Act"/>.
    /// </summary>
    public abstract class IAction : MonoBehaviour
    {
        /// <summary> Runs one frame of the action </summary>
        public abstract void Act();
    }
}
