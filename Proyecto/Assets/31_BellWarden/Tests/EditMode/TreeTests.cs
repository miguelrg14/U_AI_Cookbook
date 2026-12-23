// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace AICookbook.BellWarden.Tests
{
    public class TreeTests
    {
        enum Kind { Leaf, Sequence, Selector, ParallelAll, ParallelAny, Cooldown, Repeat, Guard }

        sealed class Spec
        {
            public Kind Kind;
            public readonly List<Spec> Children = new List<Spec>();
            public int Id, Number, Key;
            public bool Succeeds;
            public Aborts Mode;

            // What the reference remembers
            public bool Active, Seen, Failing;
            public int Step, Ready, Count;
            public Status?[] Done;
        }

        const int Keys = 4;

        static Spec Make(Random r, ref int id, int depth)
        {
            var s = new Spec { Id = id++, Kind = depth > 2 || depth > 0 && r.Next(4) == 0 ? Kind.Leaf : (Kind)r.Next(1, 8), Key = r.Next(Keys), Mode = (Aborts)r.Next(4), Succeeds = r.Next(2) == 0 };
            s.Number = s.Kind == Kind.Cooldown ? r.Next(2, 9) : r.Next(1, 4);
            int children = s.Kind == Kind.Leaf ? 0 : s.Kind >= Kind.Cooldown ? 1 : r.Next(2, 5);
            for (int i = 0; i < children; i++) s.Children.Add(Make(r, ref id, depth + 1));
            return s;
        }

        static Node Build(Spec s, StringBuilder log)
        {
            var c = s.Children.ConvertAll(x => Build(x, log)).ToArray();
            string name = s.Id.ToString();
            switch (s.Kind)
            {
                case Kind.Sequence: return new Sequence(name, c);
                case Kind.Selector: return new Selector(name, c);
                case Kind.ParallelAll: return new Parallel(name, false, c);
                case Kind.ParallelAny: return new Parallel(name, true, c);
                case Kind.Cooldown: return new Cooldown(s.Number, c[0]);
                case Kind.Repeat: return new Repeat(s.Number, c[0]);
                case Kind.Guard: int key = s.Key; return new Guard(name, s.Mode, b => b[key] > 0f, new[] { key }, c[0]);
                default:
                    int start = 0;
                    return new Leaf(name, t => t.Time - start + 1 < s.Number ? Status.Running : s.Succeeds ? Status.Success : Status.Failure,
                        t => { start = t.Time; log.Append('+').Append(s.Id); },
                        (t, aborted) => log.Append(aborted ? 'x' : '-').Append(s.Id));
            }
        }

        // ---------------------------------------------------------------- a plain interpreter, written apart, to compare with

        sealed class Reference
        {
            readonly Spec root;
            readonly float[] board;
            readonly StringBuilder log;
            int time;

            public Reference(Spec root, float[] board, StringBuilder log) { this.root = root; this.board = board; this.log = log; }

            bool Refused(Spec s) => s.Kind == Kind.Cooldown ? time < s.Ready : s.Kind == Kind.Guard && board[s.Key] <= 0f;

            public Status Tick()
            {
                Watch(root, new List<Spec>());
                var result = Run(root);
                time++;
                return result;
            }

            /// <summary> Every guard looks again, in the order they are written </summary>
            void Watch(Spec s, List<Spec> above)
            {
                if (s.Kind == Kind.Guard)
                {
                    bool now = board[s.Key] > 0f, before = s.Seen;
                    s.Seen = now;
                    if (s.Active)
                    {
                        if (!now && (s.Mode & Aborts.Self) != 0) { Stop(s.Children[0]); s.Failing = true; }
                    }
                    else if (now && !before && (s.Mode & Aborts.Lower) != 0)
                    {
                        int i = above.Count - 1;
                        Spec branch = s;
                        while (i >= 0 && above[i].Children.Count == 1) branch = above[i--];
                        if (i >= 0 && above[i].Kind == Kind.Selector && above[i].Active)
                        {
                            var list = above[i];
                            int at = list.Children.IndexOf(branch);
                            bool open = true;
                            for (int k = i + 1; k < above.Count; k++) open &= !Refused(above[k]);
                            if (open && at < list.Step) { Stop(list.Children[list.Step]); list.Step = at; }
                        }
                    }
                }
                above.Add(s);
                foreach (var c in s.Children) Watch(c, above);
                above.RemoveAt(above.Count - 1);
            }

            void Stop(Spec s)
            {
                if (!s.Active) return;
                foreach (var c in s.Children) Stop(c);
                Leave(s, true);
            }

            void Leave(Spec s, bool cut)
            {
                s.Active = false;
                if (s.Kind == Kind.Cooldown) s.Ready = time + s.Number;
                if (s.Kind == Kind.Leaf) log.Append(cut ? 'x' : '-').Append(s.Id);
            }

            Status Run(Spec s)
            {
                if (!s.Active)
                {
                    if (s.Kind == Kind.Guard) s.Seen = board[s.Key] > 0f;
                    if (Refused(s)) return Status.Failure;
                    s.Active = true; s.Step = 0; s.Count = 0; s.Failing = false;
                    s.Done = new Status?[s.Children.Count];
                    if (s.Kind == Kind.Leaf) { s.Ready = time; log.Append('+').Append(s.Id); }
                }
                var result = Body(s);
                if (result != Status.Running) Leave(s, false);
                return result;
            }

            Status Body(Spec s)
            {
                switch (s.Kind)
                {
                    case Kind.Leaf: return time - s.Ready + 1 < s.Number ? Status.Running : s.Succeeds ? Status.Success : Status.Failure;
                    case Kind.Sequence:
                    case Kind.Selector:
                        var moveOn = s.Kind == Kind.Sequence ? Status.Success : Status.Failure;
                        for (; s.Step < s.Children.Count; s.Step++)
                        {
                            var r = Run(s.Children[s.Step]);
                            if (r != moveOn) return r;
                        }
                        return moveOn;
                    case Kind.ParallelAll:
                    case Kind.ParallelAny:
                        var ends = s.Kind == Kind.ParallelAny ? Status.Success : Status.Failure;
                        for (int i = 0; i < s.Children.Count; i++)
                        {
                            if (s.Done[i] != null) continue;
                            var r = Run(s.Children[i]);
                            if (r == Status.Running) continue;
                            s.Done[i] = r;
                            if (r != ends) continue;
                            foreach (var c in s.Children) Stop(c);
                            return ends;
                        }
                        foreach (var d in s.Done) if (d == null) return Status.Running;
                        return ends == Status.Success ? Status.Failure : Status.Success;
                    case Kind.Cooldown: return Run(s.Children[0]);
                    case Kind.Repeat:
                        var x = Run(s.Children[0]);
                        if (x != Status.Success) return x;
                        return ++s.Count >= s.Number ? Status.Success : Status.Running;
                    default:
                        if (!s.Failing) return Run(s.Children[0]);
                        s.Failing = false;
                        return Status.Failure;
                }
            }
        }

        [Test]
        public void RandomTreesDoWhatThePlainInterpreterDoes()
        {
            int aborts = 0;
            for (int seed = 0; seed < 600; seed++)
            {
                var r = new Random(seed);
                int id = 0;
                var spec = Make(r, ref id, 0);
                StringBuilder ours = new StringBuilder(), theirs = new StringBuilder();
                var board = new Blackboard("a", "b", "c", "d");
                var tree = new Tree(Build(spec, ours), board, new Dice(1));
                var values = new float[Keys];
                var reference = new Reference(spec, values, theirs);
                for (int tick = 0; tick < 80; tick++)
                {
                    for (int k = 0; k < Keys; k++) if (r.Next(5) == 0) { values[k] = 1f - values[k]; board[k] = values[k]; }
                    var a = tree.Tick();
                    var b = reference.Tick();
                    Assert.AreEqual(b, a, $"seed {seed} tick {tick}: {theirs}\n{ours}");
                    Assert.AreEqual(theirs.ToString(), ours.ToString(), $"seed {seed} tick {tick}");
                }
                foreach (char c in ours.ToString()) if (c == 'x') aborts++;
            }
            Assert.Greater(aborts, 500, "the trees must exercise the aborts");
        }

        [Test]
        public void AGuardCutsALowerBranchInTheSameTick()
        {
            var board = new Blackboard("alarm");
            string log = "";
            var high = new Leaf("high", t => Status.Running, t => log += "+high");
            var low = new Leaf("low", t => Status.Running, t => log += "+low", (t, cut) => log += cut ? "xlow" : "-low");
            var tree = new Tree(new Selector("root", new Guard("alarm", Aborts.Both, b => b[0] > 0f, new[] { 0 }, high), low), board, new Dice(1));
            tree.Tick(); tree.Tick();
            board[0] = 1f;
            tree.Tick();
            Assert.AreEqual("+lowxlow+high", log);
            Assert.IsTrue(high.Active);
            board[0] = 0f;
            tree.Tick();
            Assert.IsFalse(high.Active);
            Assert.IsTrue(low.Active, "and back, also in the same tick");

            // Written by a service while the tree is being ticked
            board = new Blackboard("alarm");
            var alarm = new Leaf("high", t => Status.Running);
            var idle = new Leaf("low", t => Status.Running);
            idle.With(new Service("sense", 1, t => { if (t.Time == 3) t.Board[0] = 1f; }));
            tree = new Tree(new Selector("root", new Guard("alarm", Aborts.Lower, b => b[0] > 0f, new[] { 0 }, alarm), idle), board, new Dice(1));
            for (int i = 0; i < 4; i++) tree.Tick();
            Assert.IsTrue(alarm.Active);
            Assert.IsFalse(idle.Active);
        }

        [Test]
        public void CooldownsHold()
        {
            var starts = new List<int>();
            var leaf = new Leaf("hit", t => Status.Success, t => starts.Add(t.Time));
            var cooled = new Cooldown(10, leaf);
            var tree = new Tree(new Selector("root", cooled, new Leaf("wait", t => Status.Success)), new Blackboard(), new Dice(1));
            for (int i = 0; i < 50; i++) tree.Tick();
            CollectionAssert.AreEqual(new[] { 0, 10, 20, 30, 40 }, starts);
            Assert.AreEqual("cooling down", cooled.Why);
        }

        [Test]
        public void ForcedAndForbiddenNodesAreObeyed()
        {
            var a = new Leaf("a", t => Status.Success);
            var b = new Leaf("b", t => Status.Success);
            int ran = 0;
            var c = new Leaf("c", t => Status.Success, t => ran++);
            var tree = new Tree(new Selector("root", a, new Guard("never", Aborts.None, x => false, new int[0], c), b), new Blackboard(), new Dice(1));
            tree.Tick();
            Assert.AreEqual(0, ran);
            c.Order = Order.Force;
            tree.Tick();
            Assert.AreEqual(1, ran, "a forced node runs even against its guard");
            c.Order = Order.None; a.Order = Order.Forbid;
            tree.Tick();
            Assert.AreEqual("forbidden", a.Why);
            Assert.AreEqual(Mark.Success, b.Mark);
        }
    }
}
