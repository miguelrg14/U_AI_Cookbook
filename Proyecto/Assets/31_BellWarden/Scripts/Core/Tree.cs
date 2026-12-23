// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.BellWarden
{
    public enum Status { Running, Success, Failure }
    public enum Order { None, Force, Forbid }

    /// <summary> What happened to a node during the last tick, for whoever draws the tree </summary>
    [Flags] public enum Mark : byte { None = 0, Running = 1, Success = 2, Failure = 4, Aborted = 8, Refused = 16 }

    /// <summary> Numbers the tree decides with. Writing a different value wakes the guards that watch that key </summary>
    public sealed class Blackboard
    {
        public readonly string[] Names;
        readonly float[] values;
        readonly List<Guard>[] watchers;
        internal int Dirty;

        public Blackboard(params string[] names)
        {
            Names = names;
            values = new float[names.Length];
            watchers = new List<Guard>[names.Length];
            for (int i = 0; i < names.Length; i++) watchers[i] = new List<Guard>(4);
        }

        public float this[int key]
        {
            get => values[key];
            set
            {
                if (values[key] == value) return;
                values[key] = value;
                var w = watchers[key];
                for (int i = 0; i < w.Count; i++) if (!w[i].IsDirty) { w[i].IsDirty = true; Dirty++; }
            }
        }

        public int Count => values.Length;
        internal void Watch(int key, Guard guard) => watchers[key].Add(guard);
        public void Clear() { for (int i = 0; i < values.Length; i++) this[i] = 0f; }
    }

    /// <summary> Something done every so often while its node is active: it keeps the blackboard up to date </summary>
    public sealed class Service
    {
        public readonly string Name;
        public readonly int Every;
        readonly Action<Tree> run;
        internal int Next;
        public Service(string name, int every, Action<Tree> run) { Name = name; Every = every; this.run = run; }
        internal void Tick(Tree t) { if (t.Time < Next) return; Next = t.Time + Every; run(t); }
    }

    /// <summary>
    ///     A node of an event driven behaviour tree. A running branch stays running: each tick only goes down the active
    ///     path, and a higher branch takes over when a guard it watches changes. Time is counted in ticks.
    /// </summary>
    public abstract class Node
    {
        static readonly Node[] NoChildren = new Node[0];

        public readonly string Name;
        public virtual Node[] Children => NoChildren;
        public Node Parent { get; private set; }
        public int Id { get; internal set; }
        public bool Active { get; private set; }
        public Mark Mark { get; internal set; }
        /// <summary> Why it was last refused: a fixed text, never built while running </summary>
        public string Why { get; internal set; }
        public Order Order;
        public Service[] Services;

        protected Node(string name) { Name = name; }

        public Node With(params Service[] services) { Services = services; return this; }

        internal void Adopt(Node parent) { Parent = parent; }

        /// <summary> Starts it if it was not running and moves it on by one tick </summary>
        public Status Tick(Tree t)
        {
            if (!Active)
            {
                if (Order == Order.Forbid) return Refuse("forbidden");
                string no = Refusal(t);
                if (no != null) return Refuse(no);
                Active = true; Why = null;
                if (Services != null) for (int i = 0; i < Services.Length; i++) Services[i].Next = t.Time;
                Enter(t);
            }
            if (Services != null) for (int i = 0; i < Services.Length; i++) Services[i].Tick(t);
            var s = Update(t);
            if (s == Status.Running) Mark |= Mark.Running;
            else
            {
                Active = false;
                Mark = (Mark & ~Mark.Running) | (s == Status.Success ? Mark.Success : Mark.Failure);
                Exit(t, false);
            }
            return s;
        }

        Status Refuse(string why) { Why = why; Mark |= Mark.Refused; return Status.Failure; }

        public void Abort(Tree t)
        {
            if (!Active) return;
            var children = Children;
            for (int i = 0; i < children.Length; i++) children[i].Abort(t);
            Active = false;
            Mark = (Mark & ~Mark.Running) | Mark.Aborted;
            Exit(t, true);
        }

        internal virtual string Refusal(Tree t) => null;
        protected virtual void Enter(Tree t) { }
        protected abstract Status Update(Tree t);
        protected virtual void Exit(Tree t, bool aborted) { }
        /// <summary> Back to the start, with nothing remembered </summary>
        public virtual void Forget() { Active = false; Mark = Mark.None; Why = null; }
    }

    public abstract class Composite : Node
    {
        protected readonly Node[] children;
        public override Node[] Children => children;
        protected Composite(string name, Node[] children) : base(name) { this.children = children; foreach (var c in children) c.Adopt(this); }
    }

    /// <summary> All of them, in order: fails with the first that fails </summary>
    public sealed class Sequence : Composite
    {
        int current;
        public Sequence(string name, params Node[] children) : base(name, children) { }
        protected override void Enter(Tree t) => current = 0;
        protected override Status Update(Tree t)
        {
            while (current < children.Length)
            {
                var s = children[current].Tick(t);
                if (s != Status.Success) return s;
                current++;
            }
            return Status.Success;
        }
    }

    /// <summary>
    ///     The first that does not fail. The order is the priority, or, given weights, a draw without putting back:
    ///     the heavier a child, the likelier it is tried first.
    /// </summary>
    public sealed class Selector : Composite
    {
        readonly int[] order;
        readonly float[] drawn;
        int current;
        /// <summary> How much each child is wanted right now; null to keep the written order </summary>
        public Func<int, float> Weight;

        public Selector(string name, params Node[] children) : base(name, children)
        {
            order = new int[children.Length];
            drawn = new float[children.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
        }

        /// <summary> Position in the order of trying of the child that is running, or -1 </summary>
        public int Current => Active && current < order.Length ? order[current] : -1;
        public bool Shuffled => Weight != null;

        protected override void Enter(Tree t)
        {
            current = 0;
            int n = order.Length;
            for (int i = 0; i < n; i++) order[i] = i;
            if (Weight != null)
            {
                for (int i = 0; i < n; i++) drawn[i] = Weight(i);
                for (int i = 0; i < n - 1; i++)
                {
                    float sum = 0f;
                    for (int k = i; k < n; k++) sum += drawn[order[k]];
                    float at = t.Random.Next() * sum;
                    int pick = i;
                    while (pick < n - 1 && (at -= drawn[order[pick]]) > 0f) pick++;
                    (order[i], order[pick]) = (order[pick], order[i]);
                }
            }
            // A forced child goes first
            for (int i = 1; i < n; i++)
                if (Tree.Forced(children[order[i]]))
                {
                    int f = order[i];
                    for (int k = i; k > 0; k--) order[k] = order[k - 1];
                    order[0] = f;
                    break;
                }
        }

        protected override Status Update(Tree t)
        {
            while (current < order.Length)
            {
                var s = children[order[current]].Tick(t);
                if (s != Status.Failure) return s;
                current++;
            }
            return Status.Failure;
        }

        /// <summary> A guard of a higher branch has woken: leave what is running and go there </summary>
        internal bool TakeOver(Tree t, int child)
        {
            // Only a list in priority order has higher and lower branches
            if (!Active || Weight != null || current >= order.Length) return false;
            int at = 0;
            while (order[at] != child) at++;
            if (at >= current) return false;
            children[order[current]].Abort(t);
            current = at;
            return true;
        }
    }

    /// <summary> All at once. It ends when one fails or all succeed, or, the other way round, when one succeeds or all fail </summary>
    public sealed class Parallel : Composite
    {
        readonly bool any;
        readonly bool[] done;
        int left;
        public bool AnyIsEnough => any;
        public Parallel(string name, bool anySucceeds, params Node[] children) : base(name, children) { any = anySucceeds; done = new bool[children.Length]; }
        protected override void Enter(Tree t) { Array.Clear(done, 0, done.Length); left = done.Length; }
        protected override Status Update(Tree t)
        {
            for (int i = 0; i < children.Length; i++)
            {
                if (done[i]) continue;
                var s = children[i].Tick(t);
                if (s == Status.Running) continue;
                done[i] = true; left--;
                if ((s == Status.Success) == any)
                {
                    for (int k = 0; k < children.Length; k++) children[k].Abort(t);
                    return s;
                }
            }
            return left > 0 ? Status.Running : any ? Status.Failure : Status.Success;
        }
    }

    public abstract class Decorator : Node
    {
        readonly Node[] children;
        public Node Child => children[0];
        public override Node[] Children => children;
        protected Decorator(Node child, string name) : base(name) { children = new[] { child }; child.Adopt(this); }
    }

    /// <summary> Once its child has ended, or has been cut short, it cannot start again for a while </summary>
    public sealed class Cooldown : Decorator
    {
        public readonly int Ticks;
        int ready;
        public Cooldown(int ticks, Node child) : base(child, "cooldown") { Ticks = ticks; }
        /// <summary> Part of the wait still to go, 1 just after the child ends </summary>
        public float Left(int now) => ready <= now ? 0f : (ready - now) / (float)Ticks;
        internal override string Refusal(Tree t) => t.Time < ready && !Tree.Forced(Child) ? "cooling down" : null;
        protected override Status Update(Tree t) => Child.Tick(t);
        protected override void Exit(Tree t, bool aborted) => ready = t.Time + Ticks;
        public override void Forget() { base.Forget(); ready = 0; }
    }

    /// <summary> Its child again and again, a number of successes in a row, one per tick at most </summary>
    public sealed class Repeat : Decorator
    {
        readonly int times;
        int count;
        public Repeat(int times, Node child) : base(child, "repeat") { this.times = times; }
        protected override void Enter(Tree t) => count = 0;
        protected override Status Update(Tree t)
        {
            var s = Child.Tick(t);
            if (s != Status.Success) return s;
            return ++count >= times ? Status.Success : Status.Running;
        }
    }

    public enum Aborts { None = 0, Self = 1, Lower = 2, Both = 3 }

    /// <summary>
    ///     Lets its child run only while a condition on the blackboard holds. Self: it cuts the child when the condition
    ///     stops holding. Lower: when the condition starts to hold, it cuts whatever lower branch of the same selector runs.
    /// </summary>
    public sealed class Guard : Decorator
    {
        readonly Func<Blackboard, bool> condition;
        public readonly Aborts Mode;
        readonly string refusal;
        internal readonly int[] Keys;
        internal bool IsDirty;
        bool held, failing;

        public Guard(string label, Aborts mode, Func<Blackboard, bool> condition, int[] keys, Node child) : base(child, label)
        {
            this.condition = condition; Mode = mode; Keys = keys;
            refusal = "not " + label;
        }

        public bool Held => held;
        internal override string Refusal(Tree t)
        {
            held = condition(t.Board);
            return held || Tree.Forced(Child) ? null : refusal;
        }

        protected override void Enter(Tree t) => failing = false;

        protected override Status Update(Tree t)
        {
            if (!failing) return Child.Tick(t);
            failing = false;
            Why = refusal;
            return Status.Failure;
        }

        /// <summary> Looks again after a change. True if it cut something </summary>
        internal bool Wake(Tree t)
        {
            bool now = condition(t.Board), before = held;
            held = now;
            if (Active)
            {
                if (now || (Mode & Aborts.Self) == 0 || Tree.Forced(Child)) return false;
                Child.Abort(t);
                failing = true;
                return true;
            }
            if (!now || before || (Mode & Aborts.Lower) == 0 || Order == Order.Forbid) return false;
            // The branch of the selector that holds this guard, through any other decorators
            Node branch = this;
            while (branch.Parent is Decorator) branch = branch.Parent;
            if (!(branch.Parent is Selector s)) return false;
            for (Node n = this; n != s; n = n.Parent) if (n != this && n.Refusal(t) != null) return false;
            return s.TakeOver(t, Array.IndexOf(s.Children, branch));
        }

        public override void Forget() { base.Forget(); held = failing = false; }
    }

    /// <summary> A leaf that does something through the functions given to it </summary>
    public sealed class Leaf : Node
    {
        readonly Func<Tree, Status> update;
        readonly Action<Tree> enter;
        readonly Action<Tree, bool> exit;
        public Leaf(string name, Func<Tree, Status> update, Action<Tree> enter = null, Action<Tree, bool> exit = null) : base(name)
        { this.update = update; this.enter = enter; this.exit = exit; }
        protected override void Enter(Tree t) => enter?.Invoke(t);
        protected override Status Update(Tree t) => update(t);
        protected override void Exit(Tree t, bool aborted) => exit?.Invoke(t, aborted);
    }

    /// <summary> Deterministic numbers: the same seed, the same fight </summary>
    public sealed class Dice
    {
        uint state;
        public Dice(int seed) { Reset(seed); }
        public void Reset(int seed) { state = (uint)seed * 2654435761u + 0x9E3779B9u; if (state == 0) state = 1; Next(); Next(); }
        /// <summary> From 0 to just under 1 </summary>
        public float Next()
        {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            return (state >> 8) * (1f / 16777216f);
        }
        public float Range(float a, float b) => a + (b - a) * Next();
        public bool Chance(float p) => Next() < p;
    }

    /// <summary> The tree itself: it keeps the time, wakes the guards and walks the active path </summary>
    public sealed class Tree
    {
        public readonly Node Root;
        public readonly Blackboard Board;
        public readonly Dice Random;
        /// <summary> Ticks done </summary>
        public int Time { get; private set; }
        /// <summary> Every node, parents before children </summary>
        public readonly Node[] Nodes;
        readonly Guard[] guards;

        public Tree(Node root, Blackboard board, Dice random)
        {
            Root = root; Board = board; Random = random;
            var nodes = new List<Node>();
            var found = new List<Guard>();
            void Walk(Node n)
            {
                n.Id = nodes.Count;
                nodes.Add(n);
                if (n is Guard g) { found.Add(g); foreach (int k in g.Keys) board.Watch(k, g); }
                foreach (var c in n.Children) Walk(c);
            }
            Walk(root);
            Nodes = nodes.ToArray();
            guards = found.ToArray();
        }

        public static bool Forced(Node n)
        {
            if (n.Order == Order.Force) return true;
            var c = n.Children;
            for (int i = 0; i < c.Length; i++) if (Forced(c[i])) return true;
            return false;
        }

        public Status Tick()
        {
            for (int i = 0; i < Nodes.Length; i++) Nodes[i].Mark &= Mark.Running;
            Wake();
            var s = Root.Tick(this);
            // What this tick wrote may cut what this tick started
            for (int again = 0; again < 3 && Board.Dirty > 0; again++)
            {
                if (!Wake()) break;
                s = Root.Tick(this);
            }
            Time++;
            return s;
        }

        bool Wake()
        {
            if (Board.Dirty == 0) return false;
            bool cut = false;
            for (int i = 0; i < guards.Length; i++)
            {
                if (!guards[i].IsDirty) continue;
                guards[i].IsDirty = false;
                Board.Dirty--;
                cut |= guards[i].Wake(this);
            }
            return cut;
        }

        /// <summary> Cuts whatever is running, so the next tick starts from the root </summary>
        public void Interrupt() => Root.Abort(this);

        public void Reset()
        {
            Time = 0;
            foreach (var n in Nodes) n.Forget();
            Board.Clear();
        }
    }
}
