// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;

namespace AICookbook.BehaviourTrees.Tests
{
    /// <summary> How selectors, sequences, inverters and leaves combine, and what the tree remembers of each tick </summary>
    public class BehaviourTreeTests
    {
        static Node Leaf(string name, NodeStatus status, List<string> log = null) =>
            new ActionNode(name, () => { log?.Add(name); return status; });

        [Test]
        public void Selector_ReturnsTheFirstChildThatDoesNotFail()
        {
            var log = new List<string>();
            var selector = new Selector("s", Leaf("a", NodeStatus.Failure, log), Leaf("b", NodeStatus.Running, log), Leaf("c", NodeStatus.Success, log));
            Assert.AreEqual(NodeStatus.Running, new BehaviourTree(selector).Tick());
            CollectionAssert.AreEqual(new[] { "a", "b" }, log);
        }

        [Test]
        public void Selector_FailsWhenEveryChildFails()
        {
            var selector = new Selector("s", Leaf("a", NodeStatus.Failure), Leaf("b", NodeStatus.Failure));
            Assert.AreEqual(NodeStatus.Failure, new BehaviourTree(selector).Tick());
        }

        [Test]
        public void Sequence_StopsAtTheFirstChildThatDoesNotSucceed()
        {
            var log = new List<string>();
            var sequence = new Sequence("s", Leaf("a", NodeStatus.Success, log), Leaf("b", NodeStatus.Failure, log), Leaf("c", NodeStatus.Success, log));
            Assert.AreEqual(NodeStatus.Failure, new BehaviourTree(sequence).Tick());
            CollectionAssert.AreEqual(new[] { "a", "b" }, log);
        }

        [Test]
        public void Sequence_SucceedsWhenEveryChildSucceeds()
        {
            var sequence = new Sequence("s", Leaf("a", NodeStatus.Success), Leaf("b", NodeStatus.Success));
            Assert.AreEqual(NodeStatus.Success, new BehaviourTree(sequence).Tick());
        }

        [TestCase(NodeStatus.Success, NodeStatus.Failure)]
        [TestCase(NodeStatus.Failure, NodeStatus.Success)]
        [TestCase(NodeStatus.Running, NodeStatus.Running)]
        public void Inverter_SwapsSuccessAndFailure(NodeStatus child, NodeStatus expected)
        {
            Assert.AreEqual(expected, new BehaviourTree(new Inverter("not", Leaf("a", child))).Tick());
        }

        [Test]
        public void Condition_MapsTrueToSuccess()
        {
            bool value = true;
            var tree = new BehaviourTree(new Condition("c", () => value));
            Assert.AreEqual(NodeStatus.Success, tree.Tick());
            value = false;
            Assert.AreEqual(NodeStatus.Failure, tree.Tick());
        }

        [Test]
        public void HigherPriorityBranch_TakesOverAsSoonAsItsConditionHolds()
        {
            bool threat = false;
            var flee = new ActionNode("Flee", () => NodeStatus.Running);
            var wander = new ActionNode("Wander", () => NodeStatus.Running);
            var tree = new BehaviourTree(new Selector("root",
                new Sequence("Escape", new Condition("Threat?", () => threat), flee),
                wander));

            tree.Tick();
            Assert.AreSame(wander, tree.ActiveAction());
            threat = true;
            tree.Tick();
            Assert.AreSame(flee, tree.ActiveAction());
            Assert.IsFalse(tree.WasTicked(wander), "the lower-priority branch is not reached");
        }

        [Test]
        public void WasTicked_OnlyMarksTheNodesOfTheLastTick()
        {
            bool first = true;
            var a = new Condition("a", () => first);
            var b = Leaf("b", NodeStatus.Success);
            var tree = new BehaviourTree(new Selector("root", a, b));

            tree.Tick();
            Assert.IsTrue(tree.WasTicked(a));
            Assert.IsFalse(tree.WasTicked(b));
            first = false;
            tree.Tick();
            Assert.IsTrue(tree.WasTicked(b));
            Assert.AreEqual(NodeStatus.Failure, a.LastStatus);
        }

        [Test]
        public void ActiveAction_IsNullWhenTheTreeEndsOnACondition()
        {
            var tree = new BehaviourTree(new Sequence("root", new Condition("never", () => false), Leaf("act", NodeStatus.Success)));
            tree.Tick();
            Assert.IsNull(tree.ActiveAction());
        }

        [Test]
        public void Visit_GoesDepthFirstWithDepths()
        {
            var root = new Selector("root", new Sequence("seq", Leaf("a", NodeStatus.Success)), Leaf("b", NodeStatus.Success));
            var visited = new List<string>();
            BehaviourTree.Visit(root, (node, depth) => visited.Add($"{node.Name}{depth}"));
            CollectionAssert.AreEqual(new[] { "root0", "seq1", "a2", "b1" }, visited);
        }
    }
}
