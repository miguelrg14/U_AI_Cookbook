// Miguel Rodríguez Gallego
namespace AICookbook.Shared
{
    /// <summary> Branch of a decision tree: asks its condition and goes on through one of its two children </summary>
    public class BinaryDecisionTreeNode : DecisionTreeNode
    {
        public ICondition condition;
        public DecisionTreeNode trueNode;
        public DecisionTreeNode falseNode;

        /// <summary> Answer of the condition the last time this branch was walked </summary>
        public bool LastResult { get; private set; }

        public override IAction Decide()
        {
            MarkVisited();
            LastResult = condition != null && condition.Test();
            DecisionTreeNode next = LastResult ? trueNode : falseNode;
            return next != null ? next.Decide() : null;
        }
    }
}
