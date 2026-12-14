// Miguel Rodríguez Gallego
namespace AICookbook.Shared
{
    /// <summary> Branch of a decision tree: asks its condition and goes on through one of its two children </summary>
    public class BinaryDecisionTreeNode : DecisionTreeNode
    {
        public ICondition condition;
        public DecisionTreeNode trueNode;
        public DecisionTreeNode falseNode;

        public override IAction Decide()
        {
            DecisionTreeNode next = condition != null && condition.Test() ? trueNode : falseNode;
            return next != null ? next.Decide() : null;
        }
    }
}
