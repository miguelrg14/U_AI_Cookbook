// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace AICookbook.Goap
{
    /// <summary>
    ///     An action the planner can use: what must be true (and false) before it, what it makes true (and false), where it
    ///     is done and what it costs. Facts are bits of a <see cref="ulong"/>, so a world state is one number.
    /// </summary>
    public class GoapAction
    {
        public readonly string Name;
        /// <summary> Index of the site where the agent has to be to do it </summary>
        public readonly int Site;
        public readonly float Cost;
        /// <summary> Seconds the agent spends doing it once it is there </summary>
        public readonly float Duration;
        public readonly ulong RequiresTrue, RequiresFalse, MakesTrue, MakesFalse;

        public GoapAction(string name, int site, float cost, float duration,
                          ulong requiresTrue = 0, ulong requiresFalse = 0, ulong makesTrue = 0, ulong makesFalse = 0)
        {
            Name = name;
            Site = site;
            Cost = cost;
            Duration = duration;
            RequiresTrue = requiresTrue;
            RequiresFalse = requiresFalse;
            MakesTrue = makesTrue;
            MakesFalse = makesFalse;
        }

        public bool CanRun(ulong state) => (state & RequiresTrue) == RequiresTrue && (state & RequiresFalse) == 0;
        public ulong Apply(ulong state) => (state | MakesTrue) & ~MakesFalse;
    }

    /// <summary> A sequence of actions that reaches a goal, and what finding it cost </summary>
    public class GoapPlan
    {
        public readonly List<GoapAction> Steps = new List<GoapAction>();
        public bool Found;
        /// <summary> Actions plus travel </summary>
        public float Cost;
        public int Expanded, Generated;
        public double Milliseconds;
    }

    /// <summary>
    ///     Goal-oriented action planning (Orkin, F.E.A.R.): instead of scripting what the agent does, give it actions with
    ///     preconditions and effects and let a search find the cheapest sequence that makes the goal true. The search is
    ///     A* over world states: a node is the set of true facts plus the site the agent is at, an edge is an action whose
    ///     preconditions hold, and its cost is the action's cost plus the walk to where it is done. Change the world (take
    ///     a tool away, move a site) and the next plan changes with it; nothing has to be rewritten.
    /// </summary>
    public class GoapPlanner
    {
        public readonly List<GoapAction> Actions = new List<GoapAction>();
        /// <summary> Where each site is; travel costs <see cref="TravelCost"/> per unit of distance </summary>
        public readonly List<Vector2> Sites = new List<Vector2>();
        public float TravelCost = 0.25f;
        /// <summary> Guide the search with a lower bound of the cost still to pay (A*), or not (uniform cost search) </summary>
        public bool UseHeuristic = true;
        /// <summary> Longest plan considered </summary>
        public int MaxDepth = 12;
        public int MaxExpanded = 20000;

        struct Node
        {
            public ulong State;
            public int Site;   // -1: where the agent started
            public float Cost;
            public int Parent;
            public GoapAction Action;
            public int Depth;
        }

        public float Distance(Vector2 from, int site) => Vector2.Distance(from, Sites[site]);

        /// <summary> Cheapest plan from <paramref name="state"/>, with the agent at <paramref name="position"/>, to a state where every fact of <paramref name="goal"/> is true </summary>
        public GoapPlan Plan(ulong state, Vector2 position, ulong goal)
        {
            var timer = Stopwatch.StartNew();
            var plan = new GoapPlan();
            var nodes = new List<Node> { new Node { State = state, Site = -1, Parent = -1 } };
            var open = new Heap();
            var best = new Dictionary<(ulong, int), float> { [(state, -1)] = 0f };
            int bestEffects = 1;
            foreach (GoapAction action in Actions) bestEffects = Math.Max(bestEffects, BitCount(action.MakesTrue & goal));
            open.Push(0, Heuristic(state, position, goal, bestEffects));

            while (open.Count > 0 && plan.Expanded < MaxExpanded)
            {
                int index = open.Pop();
                Node node = nodes[index];
                if (best.TryGetValue((node.State, node.Site), out float known) && node.Cost > known) continue; // stale entry
                if ((node.State & goal) == goal)
                {
                    plan.Found = true;
                    plan.Cost = node.Cost;
                    for (int i = index; nodes[i].Parent >= 0; i = nodes[i].Parent) plan.Steps.Insert(0, nodes[i].Action);
                    break;
                }
                plan.Expanded++;
                if (node.Depth >= MaxDepth) continue;

                Vector2 from = node.Site < 0 ? position : Sites[node.Site];
                foreach (GoapAction action in Actions)
                {
                    if (!action.CanRun(node.State)) continue;
                    ulong next = action.Apply(node.State);
                    if (next == node.State && action.Site == node.Site) continue; // changes nothing
                    float cost = node.Cost + action.Cost + TravelCost * Distance(from, action.Site);
                    var key = (next, action.Site);
                    if (best.TryGetValue(key, out float previous) && previous <= cost) continue;
                    best[key] = cost;
                    nodes.Add(new Node { State = next, Site = action.Site, Cost = cost, Parent = index, Action = action, Depth = node.Depth + 1 });
                    open.Push(nodes.Count - 1, cost + Heuristic(next, Sites[action.Site], goal, bestEffects));
                    plan.Generated++;
                }
            }
            plan.Milliseconds = timer.Elapsed.TotalMilliseconds;
            return plan;
        }

        /// <summary>
        ///     A lower bound of the cost still to pay, so A* stays optimal. Two bounds, and the larger one is used:
        ///     every missing goal fact needs an action that sets it, and walking there costs at least the straight line
        ///     from here; and one action sets at most <paramref name="bestEffects"/> goal facts, so a few missing facts
        ///     need at least that many actions.
        /// </summary>
        float Heuristic(ulong state, Vector2 from, ulong goal, int bestEffects)
        {
            if (!UseHeuristic) return 0f;
            ulong missing = goal & ~state;
            if (missing == 0) return 0f;

            float reach = 0f, cheapest = float.MaxValue;
            for (int fact = 0; fact < 64; fact++)
            {
                ulong bit = 1UL << fact;
                if ((missing & bit) == 0) continue;
                float best = float.MaxValue;
                foreach (GoapAction action in Actions)
                {
                    if ((action.MakesTrue & bit) == 0) continue;
                    best = Math.Min(best, action.Cost + TravelCost * Distance(from, action.Site));
                    cheapest = Math.Min(cheapest, action.Cost);
                }
                if (best == float.MaxValue) return float.MaxValue; // nothing can set this fact
                reach = Math.Max(reach, best);
            }
            float count = (BitCount(missing) + bestEffects - 1) / bestEffects * cheapest;
            return Math.Max(reach, count);
        }

        public static int BitCount(ulong value)
        {
            int count = 0;
            while (value != 0)
            {
                value &= value - 1;
                count++;
            }
            return count;
        }

        /// <summary> Binary min-heap of node indices by priority </summary>
        class Heap
        {
            readonly List<(int index, float priority)> items = new List<(int, float)>();
            public int Count => items.Count;

            public void Push(int index, float priority)
            {
                items.Add((index, priority));
                int i = items.Count - 1;
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (items[parent].priority <= items[i].priority) break;
                    (items[parent], items[i]) = (items[i], items[parent]);
                    i = parent;
                }
            }

            public int Pop()
            {
                int top = items[0].index;
                items[0] = items[items.Count - 1];
                items.RemoveAt(items.Count - 1);
                int i = 0;
                while (true)
                {
                    int left = 2 * i + 1, right = left + 1, smallest = i;
                    if (left < items.Count && items[left].priority < items[smallest].priority) smallest = left;
                    if (right < items.Count && items[right].priority < items[smallest].priority) smallest = right;
                    if (smallest == i) break;
                    (items[smallest], items[i]) = (items[i], items[smallest]);
                    i = smallest;
                }
                return top;
            }
        }
    }
}
