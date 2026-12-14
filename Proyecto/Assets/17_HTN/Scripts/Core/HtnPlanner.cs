// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace AICookbook.Htn
{
    /// <summary> A world state the planner can copy, so it can try a decomposition without touching the real one </summary>
    public interface IHtnState<TState>
    {
        TState Clone();
    }

    public abstract class HtnTask<TState>
    {
        public readonly string Name;
        protected HtnTask(string name) => Name = name;
        public override string ToString() => Name;
    }

    /// <summary> An action the agent can carry out: a precondition, an effect on the state and a duration </summary>
    public class Operator<TState> : HtnTask<TState>
    {
        public readonly Func<TState, bool> Precondition;
        public readonly Action<TState> Effect;
        /// <summary> Whatever the executor needs to carry it out (for the kitchen: the station to walk to, the time it takes) </summary>
        public readonly object Data;

        public Operator(string name, Func<TState, bool> precondition, Action<TState> effect, object data = null) : base(name)
        {
            Precondition = precondition ?? (_ => true);
            Effect = effect ?? (_ => { });
            Data = data;
        }
    }

    /// <summary> One way to carry out a compound task: when it applies, and the tasks it breaks down into </summary>
    public class Method<TState>
    {
        public readonly string Name;
        public readonly Func<TState, bool> Precondition;
        public readonly Func<TState, IEnumerable<HtnTask<TState>>> Subtasks;

        public Method(string name, Func<TState, bool> precondition, Func<TState, IEnumerable<HtnTask<TState>>> subtasks)
        {
            Name = name;
            Precondition = precondition ?? (_ => true);
            Subtasks = subtasks;
        }

        public Method(string name, Func<TState, bool> precondition, params HtnTask<TState>[] subtasks)
            : this(name, precondition, _ => subtasks) { }
    }

    /// <summary>
    ///     A task that is done by breaking it down: its methods are tried in order, so the first is the preferred way.
    ///     The methods can depend on the state (one method per pending order, for instance).
    /// </summary>
    public class CompoundTask<TState> : HtnTask<TState>
    {
        public readonly Func<TState, IEnumerable<Method<TState>>> Methods;

        public CompoundTask(string name, Func<TState, IEnumerable<Method<TState>>> methods) : base(name) => Methods = methods;
        public CompoundTask(string name, params Method<TState>[] methods) : this(name, _ => methods) { }
    }

    public enum TraceStatus { Chosen, Failed, NotApplicable, Pending }

    /// <summary> One line of the record of a search: a task, or a method tried for it, and how it went </summary>
    public class TraceNode
    {
        public string Label;
        public bool IsMethod, IsOperator;
        public TraceStatus Status = TraceStatus.Pending;
        public readonly List<TraceNode> Children = new List<TraceNode>();
        public TraceNode Add(TraceNode child)
        {
            Children.Add(child);
            return child;
        }
    }

    public class HtnPlan<TState>
    {
        public readonly List<Operator<TState>> Steps = new List<Operator<TState>>();
        public bool Found;
        public TraceNode Trace;
        public int Decompositions, Backtracks;
        public double Milliseconds;
    }

    /// <summary>
    ///     Total-order forward decomposition, as in SHOP (Nau et al., 1999). The planner keeps a list of tasks to do, in
    ///     order, and a copy of the state. It takes the first task: an operator is applied to the state if its
    ///     precondition holds; a compound task is replaced by the subtasks of its first method that applies. If something
    ///     further on fails, it backs up and tries the next method of the last choice. Since the state is simulated as
    ///     it goes, every method sees the world as the earlier steps will have left it. Every task and method it tries
    ///     goes into a trace, so a demo can show why the plan is what it is.
    /// </summary>
    public class HtnPlanner<TState> where TState : IHtnState<TState>
    {
        /// <summary> A search that decomposes more tasks than this gives up (a domain with a loop would never end) </summary>
        public int MaxDecompositions = 5000;
        /// <summary> Trace lines kept at most </summary>
        public int MaxTraceNodes = 600;

        int decompositions, backtracks, traceNodes;

        public HtnPlan<TState> Plan(TState state, HtnTask<TState> root)
        {
            var watch = Stopwatch.StartNew();
            decompositions = backtracks = traceNodes = 0;
            var plan = new HtnPlan<TState> { Trace = new TraceNode { Label = root.Name } };
            var agenda = new List<(HtnTask<TState> task, TraceNode parent)> { (root, null) };
            var steps = new List<Operator<TState>>();
            plan.Found = Seek(agenda, state.Clone(), steps, plan.Trace);
            if (plan.Found) plan.Steps.AddRange(steps);
            plan.Trace.Status = plan.Found ? TraceStatus.Chosen : TraceStatus.Failed;
            plan.Decompositions = decompositions;
            plan.Backtracks = backtracks;
            plan.Milliseconds = watch.Elapsed.TotalMilliseconds;
            return plan;
        }

        TraceNode Node(TraceNode parent, string label, bool method = false, bool op = false)
        {
            var node = new TraceNode { Label = label, IsMethod = method, IsOperator = op };
            if (parent != null && traceNodes < MaxTraceNodes)
            {
                parent.Add(node);
                traceNodes++;
            }
            return node;
        }

        bool Seek(List<(HtnTask<TState> task, TraceNode parent)> agenda, TState state, List<Operator<TState>> steps, TraceNode rootNode)
        {
            if (agenda.Count == 0) return true;
            if (++decompositions > MaxDecompositions) return false;

            var (task, parent) = agenda[0];
            var rest = agenda.GetRange(1, agenda.Count - 1);
            TraceNode node = parent == null ? rootNode : Node(parent, task.Name, op: task is Operator<TState>);

            if (task is Operator<TState> op)
            {
                if (!op.Precondition(state))
                {
                    node.Status = TraceStatus.Failed;
                    return false;
                }
                TState next = state.Clone();
                op.Effect(next);
                steps.Add(op);
                if (Seek(rest, next, steps, rootNode))
                {
                    node.Status = TraceStatus.Chosen;
                    return true;
                }
                steps.RemoveAt(steps.Count - 1);
                node.Status = TraceStatus.Failed;
                return false;
            }

            var compound = (CompoundTask<TState>)task;
            foreach (Method<TState> method in compound.Methods(state))
            {
                TraceNode methodNode = Node(node, method.Name, method: true);
                if (!method.Precondition(state))
                {
                    methodNode.Status = TraceStatus.NotApplicable;
                    continue;
                }
                var expanded = new List<(HtnTask<TState>, TraceNode)>();
                foreach (HtnTask<TState> sub in method.Subtasks(state)) expanded.Add((sub, methodNode));
                expanded.AddRange(rest);
                int before = steps.Count;
                if (Seek(expanded, state, steps, rootNode))
                {
                    methodNode.Status = TraceStatus.Chosen;
                    node.Status = TraceStatus.Chosen;
                    return true;
                }
                steps.RemoveRange(before, steps.Count - before);
                methodNode.Status = TraceStatus.Failed;
                backtracks++;
            }
            node.Status = TraceStatus.Failed;
            return false;
        }
    }
}
