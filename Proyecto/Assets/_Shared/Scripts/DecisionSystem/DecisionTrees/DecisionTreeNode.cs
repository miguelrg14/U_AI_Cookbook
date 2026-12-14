// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     A node of a decision tree built from components: a branch (<see cref="BinaryDecisionTreeNode"/>) or a leaf
    ///     (<see cref="DecisionTreeAction"/>).
    /// </summary>
    public abstract class DecisionTreeNode : MonoBehaviour
    {
        /// <summary> Walks the tree from this node and returns the action of the leaf it reaches (null for none) </summary>
        public abstract IAction Decide();

        /// <summary> Frame in which the tree last walked through this node (-1: never) </summary>
        public int LastVisitFrame { get; private set; } = -1;

        /// <summary> True if the last walk of the tree went through this node </summary>
        public bool VisitedIn(int frame) => LastVisitFrame == frame;

        protected void MarkVisited() => LastVisitFrame = Time.frameCount;
    }
}
