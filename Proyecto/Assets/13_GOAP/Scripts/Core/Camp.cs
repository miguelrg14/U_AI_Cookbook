// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Goap
{
    /// <summary> Facts of the camp world, one bit each </summary>
    public static class Fact
    {
        public const int AxeInShed = 0, HasAxe = 1, HasWood = 2, HasFlint = 3, FireLit = 4, RodInShed = 5, HasRod = 6,
                         HasRawFish = 7, HasMeal = 8, Fed = 9, Rested = 10, Warm = 11;
        public const int Count = 12;

        public static readonly string[] Names =
        {
            "Axe in the shed", "Has the axe", "Has wood", "Has flint", "Fire lit", "Rod in the shed", "Has the rod",
            "Has a raw fish", "Has a meal", "Fed", "Rested", "Warm",
        };

        public static ulong Bit(int fact) => 1UL << fact;
        public static ulong Bits(params int[] facts)
        {
            ulong bits = 0;
            foreach (int fact in facts) bits |= Bit(fact);
            return bits;
        }
    }

    public enum Need { Cold, Hunger, Tiredness }

    public enum AgentPhase { Idle, Walking, Working }

    /// <summary>
    ///     A camper and the camp around it. The camper has three needs that grow over time (cold, hunger, tiredness); the
    ///     most pressing one becomes its goal (Warm, Fed, Rested) and the <see cref="GoapPlanner"/> finds the cheapest
    ///     actions that reach it from the current state of the world. The camper then walks to each action's site and
    ///     does it. Before every action it checks the preconditions again: if the world changed under it (the axe was
    ///     taken away, the fire went out), it plans again from where it is.
    /// </summary>
    public class Camp
    {
        public const int CampSite = 0, Shed = 1, Forest = 2, Grove = 3, Quarry = 4, River = 5, Bushes = 6;
        public static readonly string[] SiteNames = { "Camp", "Tool shed", "Forest", "Deadwood grove", "Flint quarry", "River", "Berry bushes" };

        public readonly GoapPlanner Planner = new GoapPlanner();
        public ulong State;

        // Needs, 0 (fine) to 1 (urgent)
        public readonly float[] Needs = new float[3];
        public float ColdRate = 0.022f, ColdRateByFire = 0.004f, HungerRate = 0.014f, TirednessRate = 0.009f;
        /// <summary> A need has to be at least this high to become a goal </summary>
        public float GoalThreshold = 0.35f;
        public float FireDuration = 50f;
        public float FireLeft { get; private set; }
        public float Speed = 4.5f;

        // Agent
        public Vector2 Position;
        public Need? Goal { get; private set; }
        public GoapPlan Plan { get; private set; }
        public int StepIndex { get; private set; }
        public AgentPhase Phase { get; private set; } = AgentPhase.Idle;
        /// <summary> 0..1 through the current action </summary>
        public float Progress { get; private set; }
        public GoapAction CurrentAction => Plan != null && StepIndex < Plan.Steps.Count ? Plan.Steps[StepIndex] : null;
        public int Plans { get; private set; }
        public int Replans { get; private set; }

        /// <summary> What happened, newest last </summary>
        public readonly List<string> Log = new List<string>();

        bool worldChanged;
        // The last goal no plan could reach, and the state it was tried in: no point trying again until something changes
        Need? failedGoal;
        ulong failedState;
        float working;
        Vector2 idleTarget;
        readonly Random random;

        public static ulong GoalFacts(Need need) => need switch
        {
            Need.Cold => Fact.Bit(Fact.Warm),
            Need.Hunger => Fact.Bit(Fact.Fed),
            _ => Fact.Bit(Fact.Rested),
        };

        public static string GoalName(Need need) => need switch
        {
            Need.Cold => "Get warm",
            Need.Hunger => "Eat",
            _ => "Sleep",
        };

        public Camp(int seed = 0)
        {
            random = new Random(seed);
            Planner.Sites.AddRange(new[]
            {
                new Vector2(0f, 0f), new Vector2(-8f, 5f), new Vector2(-12f, -3f), new Vector2(13f, 7f),
                new Vector2(4f, -5.5f), new Vector2(11f, -1f), new Vector2(-6f, -7.5f),
            });

            int[] none = Array.Empty<int>();
            Add("Take the axe", Shed, 1f, 1f, new[] { Fact.AxeInShed }, new[] { Fact.HasAxe }, new[] { Fact.HasAxe }, new[] { Fact.AxeInShed });
            Add("Chop wood", Forest, 2f, 3f, new[] { Fact.HasAxe }, new[] { Fact.HasWood }, new[] { Fact.HasWood }, none);
            Add("Gather branches", Grove, 10f, 8f, none, new[] { Fact.HasWood }, new[] { Fact.HasWood }, none);
            Add("Pick up flint", Quarry, 1f, 1f, none, new[] { Fact.HasFlint }, new[] { Fact.HasFlint }, none);
            Add("Light the fire", CampSite, 1f, 2f, new[] { Fact.HasWood, Fact.HasFlint }, new[] { Fact.FireLit }, new[] { Fact.FireLit }, new[] { Fact.HasWood });
            Add("Warm up", CampSite, 1f, 4f, new[] { Fact.FireLit }, none, new[] { Fact.Warm }, none);
            Add("Take the rod", Shed, 1f, 1f, new[] { Fact.RodInShed }, new[] { Fact.HasRod }, new[] { Fact.HasRod }, new[] { Fact.RodInShed });
            Add("Fish", River, 2f, 5f, new[] { Fact.HasRod }, new[] { Fact.HasRawFish, Fact.HasMeal }, new[] { Fact.HasRawFish }, none);
            Add("Cook the fish", CampSite, 1f, 3f, new[] { Fact.HasRawFish, Fact.FireLit }, none, new[] { Fact.HasMeal }, new[] { Fact.HasRawFish });
            Add("Pick berries", Bushes, 7f, 4f, none, new[] { Fact.HasMeal }, new[] { Fact.HasMeal }, none);
            Add("Eat", CampSite, 1f, 2f, new[] { Fact.HasMeal }, none, new[] { Fact.Fed }, new[] { Fact.HasMeal });
            Add("Sleep", CampSite, 1f, 8f, new[] { Fact.FireLit }, none, new[] { Fact.Rested }, none);

            State = Fact.Bits(Fact.AxeInShed, Fact.RodInShed);
            Position = Planner.Sites[CampSite] + new Vector2(1.5f, -1f);
            idleTarget = Position;
            Needs[(int)Need.Cold] = 0.5f;
            Needs[(int)Need.Hunger] = 0.3f;
            Needs[(int)Need.Tiredness] = 0.1f;
        }

        void Add(string name, int site, float cost, float duration, int[] requiresTrue, int[] requiresFalse, int[] makesTrue, int[] makesFalse) =>
            Planner.Actions.Add(new GoapAction(name, site, cost, duration, Fact.Bits(requiresTrue), Fact.Bits(requiresFalse), Fact.Bits(makesTrue), Fact.Bits(makesFalse)));

        public bool Has(int fact) => (State & Fact.Bit(fact)) != 0;

        // ---------------------------------------------------------------- the world can change under the agent

        public void SetFact(int fact, bool value)
        {
            if (Has(fact) == value) return;
            State = value ? State | Fact.Bit(fact) : State & ~Fact.Bit(fact);
            if (fact == Fact.FireLit) FireLeft = value ? FireDuration : 0f;
            worldChanged = true;
        }

        public void TakeAxeAway(bool away)
        {
            SetFact(Fact.AxeInShed, !away);
            if (away) SetFact(Fact.HasAxe, false);
            Say(away ? "Someone took the axe" : "The axe is back in the shed");
        }

        public void TakeRodAway(bool away)
        {
            SetFact(Fact.RodInShed, !away);
            if (away) SetFact(Fact.HasRod, false);
            Say(away ? "The fishing rod broke" : "A new rod is in the shed");
        }

        public void PutOutFire()
        {
            if (!Has(Fact.FireLit)) return;
            SetFact(Fact.FireLit, false);
            Say("Rain put the fire out");
        }

        public void MoveSite(int site, Vector2 position)
        {
            Planner.Sites[site] = position;
            worldChanged = true;
        }

        // ---------------------------------------------------------------- simulation

        public void Step(float dt)
        {
            bool fire = Has(Fact.FireLit);
            Needs[(int)Need.Cold] = Clamp01(Needs[(int)Need.Cold] + (fire ? ColdRateByFire : ColdRate) * dt);
            Needs[(int)Need.Hunger] = Clamp01(Needs[(int)Need.Hunger] + HungerRate * dt);
            Needs[(int)Need.Tiredness] = Clamp01(Needs[(int)Need.Tiredness] + TirednessRate * dt);
            if (fire)
            {
                FireLeft -= dt;
                if (FireLeft <= 0f)
                {
                    SetFact(Fact.FireLit, false);
                    Say("The fire burned out");
                }
            }

            if (Phase == AgentPhase.Working)
            {
                Work(dt);
                return;
            }

            // Between actions: plan if there is no plan, the world changed, or another need has become much more urgent
            Need? wanted = MostUrgent();
            bool interrupt = Goal.HasValue && wanted.HasValue && wanted != Goal && Needs[(int)wanted.Value] > Needs[(int)Goal.Value] + 0.3f;
            bool stillImpossible = Plan == null && wanted.HasValue && wanted == failedGoal && State == failedState;
            if (!stillImpossible && (Plan == null || worldChanged || interrupt || (!Goal.HasValue && wanted.HasValue)))
            {
                if (Plan != null && worldChanged) Replans++;
                MakePlan(wanted, worldChanged ? "the world changed" : interrupt ? $"{GoalName(wanted.Value).ToLowerInvariant()} is more urgent" : null);
            }

            GoapAction action = CurrentAction;
            if (action == null)
            {
                Wander(dt);
                return;
            }

            Vector2 target = Planner.Sites[action.Site] + new Vector2(0.9f, -0.9f);
            if (MoveTowards(target, dt))
            {
                if (!action.CanRun(State))
                {
                    Replans++;
                    MakePlan(MostUrgent(), $"can't {action.Name.ToLowerInvariant()} any more");
                    return;
                }
                Phase = AgentPhase.Working;
                working = 0f;
                Progress = 0f;
            }
            else
            {
                Phase = AgentPhase.Walking;
            }
        }

        void Work(float dt)
        {
            GoapAction action = CurrentAction;
            if (action == null || !action.CanRun(State))
            {
                Phase = AgentPhase.Idle;
                Replans++;
                MakePlan(MostUrgent(), action == null ? null : $"can't {action.Name.ToLowerInvariant()} any more");
                return;
            }
            working += dt;
            Progress = Math.Min(1f, working / action.Duration);
            if (working < action.Duration) return;

            State = action.Apply(State);
            if ((action.MakesTrue & Fact.Bit(Fact.FireLit)) != 0) FireLeft = FireDuration;
            Phase = AgentPhase.Idle;
            StepIndex++;
            if (StepIndex < Plan.Steps.Count) return;

            // Goal reached: the need is satisfied and the achievement fact is spent
            if (Goal.HasValue)
            {
                Needs[(int)Goal.Value] = 0f;
                State &= ~GoalFacts(Goal.Value);
                Say($"{GoalName(Goal.Value)}: done");
            }
            Goal = null;
            Plan = null;
        }

        void MakePlan(Need? goal, string reason)
        {
            worldChanged = false;
            Goal = goal;
            StepIndex = 0;
            Phase = AgentPhase.Idle;
            if (!goal.HasValue)
            {
                Plan = null;
                return;
            }
            Plan = Planner.Plan(State, Position, GoalFacts(goal.Value));
            Plans++;
            string because = reason != null ? $" ({reason})" : "";
            Say(Plan.Found ? $"{GoalName(goal.Value)}: {Plan.Steps.Count} actions, cost {Plan.Cost:F1}{because}"
                           : $"{GoalName(goal.Value)}: no plan possible{because}");
            if (Plan.Found)
            {
                failedGoal = null;
            }
            else
            {
                failedGoal = goal;
                failedState = State;
                Plan = null;
            }
        }

        /// <summary> The most pressing need above the threshold, or none </summary>
        public Need? MostUrgent()
        {
            Need? best = null;
            float value = GoalThreshold;
            for (int i = 0; i < Needs.Length; i++)
            {
                if (Needs[i] < value) continue;
                value = Needs[i];
                best = (Need)i;
            }
            return best;
        }

        /// <summary> The plan for every goal from the current state, to compare them </summary>
        public GoapPlan PlanFor(Need need) => Planner.Plan(State, Position, GoalFacts(need));

        void Wander(float dt)
        {
            Phase = AgentPhase.Idle;
            if (MoveTowards(idleTarget, dt * 0.4f))
            {
                double angle = random.NextDouble() * Math.PI * 2.0;
                idleTarget = Planner.Sites[CampSite] + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 2.2f;
            }
        }

        bool MoveTowards(Vector2 target, float dt)
        {
            Vector2 offset = target - Position;
            float distance = offset.Length();
            float step = Speed * dt;
            if (distance <= step)
            {
                Position = target;
                return true;
            }
            Position += offset / distance * step;
            return false;
        }

        void Say(string text)
        {
            Log.Add(text);
            if (Log.Count > 8) Log.RemoveAt(0);
        }

        static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
