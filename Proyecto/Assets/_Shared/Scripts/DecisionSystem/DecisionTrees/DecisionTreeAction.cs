// Miguel Rodríguez Gallego
namespace AICookbook.Shared
{
    /// <summary> Leaf of a decision tree: the action to take </summary>
    public class DecisionTreeAction : DecisionTreeNode
    {
        public IAction action;

        public override IAction Decide()
        {
            MarkVisited();
            return action;
        }
    }
}
