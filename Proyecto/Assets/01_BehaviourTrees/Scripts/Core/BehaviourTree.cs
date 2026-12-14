// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.BehaviourTrees
{
    /// <summary> Result of ticking a node </summary>
    public enum NodeStatus { Success, Failure, Running }

    /// <summary>
    ///     A node of a behaviour tree. Every tick the tree is walked again from the root (a reactive tree), so a
    ///     higher-priority branch takes over as soon as its conditions hold. Each node remembers the result and the
    ///     tick of its last evaluation, which is what the demo draws.
    /// </summary>
    public abstract class Node
    {
        static readonly IReadOnlyList<Node> NoChildren = Array.Empty<Node>();

        public string Name { get; }
        public NodeStatus LastStatus { get; private set; }
        /// <summary> Tick in which the node was last evaluated (-1: never) </summary>
        public int LastTick { get; private set; } = -1;
        public virtual IReadOnlyList<Node> Children => NoChildren;

        protected Node(string name) => Name = name;

        public NodeStatus Tick(int tick)
        {
            LastTick = tick;
            LastStatus = Evaluate(tick);
            return LastStatus;
        }

        protected abstract NodeStatus Evaluate(int tick);
    }

    /// <summary> Node with children, evaluated in order </summary>
    public abstract class Composite : Node
    {
        readonly List<Node> children;
        public override IReadOnlyList<Node> Children => children;

        protected Composite(string name, Node[] children) : base(name) => this.children = new List<Node>(children);
    }

    /// <summary>
    ///     "Or": ticks its children in order until one does not fail. Succeeds or runs with that child; fails if all
    ///     of them fail. The order of the children is their priority.
    /// </summary>
    public class Selector : Composite
    {
        public Selector(string name, params Node[] children) : base(name, children) { }

        protected override NodeStatus Evaluate(int tick)
        {
            foreach (var child in Children)
            {
                var status = child.Tick(tick);
                if (status != NodeStatus.Failure) return status;
            }
            return NodeStatus.Failure;
        }
    }

    /// <summary>
    ///     "And": ticks its children in order while they succeed. Fails or runs with the first child that does not
    ///     succeed; succeeds if all of them succeed.
    /// </summary>
    public class Sequence : Composite
    {
        public Sequence(string name, params Node[] children) : base(name, children) { }

        protected override NodeStatus Evaluate(int tick)
        {
            foreach (var child in Children)
            {
                var status = child.Tick(tick);
                if (status != NodeStatus.Success) return status;
            }
            return NodeStatus.Success;
        }
    }

    /// <summary> Turns the success of its child into failure and the other way round; running stays running </summary>
    public class Inverter : Node
    {
        readonly Node[] child;
        public override IReadOnlyList<Node> Children => child;

        public Inverter(string name, Node child) : base(name) => this.child = new[] { child };

        protected override NodeStatus Evaluate(int tick) => child[0].Tick(tick) switch
        {
            NodeStatus.Success => NodeStatus.Failure,
            NodeStatus.Failure => NodeStatus.Success,
            _ => NodeStatus.Running,
        };
    }

    /// <summary> Leaf that asks a question about the world: success if true, failure if false </summary>
    public class Condition : Node
    {
        readonly Func<bool> test;
        public Condition(string name, Func<bool> test) : base(name) => this.test = test;
        protected override NodeStatus Evaluate(int tick) => test() ? NodeStatus.Success : NodeStatus.Failure;
    }

    /// <summary> Leaf that does something in the world and reports how it went </summary>
    public class ActionNode : Node
    {
        readonly Func<NodeStatus> act;
        public ActionNode(string name, Func<NodeStatus> act) : base(name) => this.act = act;
        protected override NodeStatus Evaluate(int tick) => act();
    }

    /// <summary> Root of a tree and the tick counter shared by its nodes </summary>
    public class BehaviourTree
    {
        public Node Root { get; }
        public int TickCount { get; private set; }

        public BehaviourTree(Node root) => Root = root;

        public NodeStatus Tick() => Root.Tick(++TickCount);

        /// <summary> True if <paramref name="node"/> was evaluated in the last tick </summary>
        public bool WasTicked(Node node) => node.LastTick == TickCount;

        /// <summary>
        ///     The action that decided the last tick: the last leaf evaluated, if it is an action. Null if the tree
        ///     ended on a condition (nothing was done).
        /// </summary>
        public ActionNode ActiveAction()
        {
            Node last = null;
            Visit(Root, node => { if (WasTicked(node) && node.Children.Count == 0) last = node; });
            return last as ActionNode;
        }

        /// <summary> Depth-first walk, parents before children, in the order they are evaluated </summary>
        public static void Visit(Node node, Action<Node> visitor)
        {
            visitor(node);
            foreach (var child in node.Children) Visit(child, visitor);
        }

        /// <summary> Depth-first walk that also passes the depth of each node (0 for <paramref name="node"/>) </summary>
        public static void Visit(Node node, Action<Node, int> visitor, int depth = 0)
        {
            visitor(node, depth);
            foreach (var child in node.Children) Visit(child, visitor, depth + 1);
        }
    }
}
