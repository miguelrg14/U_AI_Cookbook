// Miguel Rodríguez Gallego
using System.Linq;
using NUnit.Framework;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.Goap.Tests
{
    public class GoapTests
    {
        static string[] Names(GoapPlan plan) => plan.Steps.Select(s => s.Name).ToArray();

        // ---------------------------------------------------------------- planner

        /// <summary> Two sites at the same place, so only action costs matter </summary>
        static GoapPlanner Planner()
        {
            var planner = new GoapPlanner();
            planner.Sites.Add(NVector2.Zero);
            return planner;
        }

        [Test]
        public void Action_ChecksPreconditionsAndAppliesEffects()
        {
            var action = new GoapAction("a", 0, 1f, 1f, requiresTrue: 0b001, requiresFalse: 0b010, makesTrue: 0b100, makesFalse: 0b001);
            Assert.IsTrue(action.CanRun(0b001));
            Assert.IsFalse(action.CanRun(0b000), "needs fact 0");
            Assert.IsFalse(action.CanRun(0b011), "needs fact 1 false");
            Assert.AreEqual(0b100UL, action.Apply(0b001));
        }

        [Test]
        public void Plan_ChainsActionsThroughTheirPreconditions()
        {
            var planner = Planner();
            planner.Actions.Add(new GoapAction("C", 0, 1f, 1f, requiresTrue: 0b010, makesTrue: 0b100));
            planner.Actions.Add(new GoapAction("A", 0, 1f, 1f, makesTrue: 0b001));
            planner.Actions.Add(new GoapAction("B", 0, 1f, 1f, requiresTrue: 0b001, makesTrue: 0b010));

            GoapPlan plan = planner.Plan(0, NVector2.Zero, 0b100);
            Assert.IsTrue(plan.Found);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, Names(plan));
            Assert.AreEqual(3f, plan.Cost, 1e-4f);
        }

        [Test]
        public void Plan_TakesTheCheapestRoute_NotTheShortest()
        {
            var planner = Planner();
            planner.Actions.Add(new GoapAction("Expensive shortcut", 0, 10f, 1f, makesTrue: 0b100));
            planner.Actions.Add(new GoapAction("Step 1", 0, 2f, 1f, makesTrue: 0b001));
            planner.Actions.Add(new GoapAction("Step 2", 0, 2f, 1f, requiresTrue: 0b001, makesTrue: 0b100));

            CollectionAssert.AreEqual(new[] { "Step 1", "Step 2" }, Names(planner.Plan(0, NVector2.Zero, 0b100)));

            planner.Actions[0] = new GoapAction("Cheap shortcut", 0, 3f, 1f, makesTrue: 0b100);
            CollectionAssert.AreEqual(new[] { "Cheap shortcut" }, Names(planner.Plan(0, NVector2.Zero, 0b100)));
        }

        [Test]
        public void Plan_CountsTheWalkToEachAction()
        {
            var planner = new GoapPlanner { TravelCost = 1f };
            planner.Sites.Add(new NVector2(0f, 0f));
            planner.Sites.Add(new NVector2(10f, 0f));
            planner.Actions.Add(new GoapAction("Far, cheap", 1, 1f, 1f, makesTrue: 1));
            planner.Actions.Add(new GoapAction("Near, dear", 0, 5f, 1f, makesTrue: 1));

            GoapPlan plan = planner.Plan(0, NVector2.Zero, 1);
            CollectionAssert.AreEqual(new[] { "Near, dear" }, Names(plan), "1 + 10 of walking is more than 5");
            Assert.AreEqual(5f, plan.Cost, 1e-4f);

            plan = planner.Plan(0, new NVector2(9f, 0f), 1);
            CollectionAssert.AreEqual(new[] { "Far, cheap" }, Names(plan), "from next to it, it is the cheap one");
            Assert.AreEqual(2f, plan.Cost, 1e-4f);
        }

        [Test]
        public void Plan_FailsWhenNoActionCanReachTheGoal()
        {
            var planner = Planner();
            planner.Actions.Add(new GoapAction("Needs a key", 0, 1f, 1f, requiresTrue: 0b01, makesTrue: 0b10));
            GoapPlan plan = planner.Plan(0, NVector2.Zero, 0b10);
            Assert.IsFalse(plan.Found);
            Assert.IsEmpty(plan.Steps);
        }

        [Test]
        public void Plan_IsEmptyWhenTheGoalAlreadyHolds()
        {
            var planner = Planner();
            planner.Actions.Add(new GoapAction("A", 0, 1f, 1f, makesTrue: 1));
            GoapPlan plan = planner.Plan(1, NVector2.Zero, 1);
            Assert.IsTrue(plan.Found);
            Assert.IsEmpty(plan.Steps);
            Assert.AreEqual(0f, plan.Cost);
        }

        [Test]
        public void Heuristic_FindsTheSameCost_ExpandingNoMoreStates([Values] Need need, [Values(0, 1, 2)] int seed)
        {
            var camp = new Camp(seed);
            if (seed == 1) camp.TakeAxeAway(true);
            if (seed == 2) camp.SetFact(Fact.FireLit, true);

            camp.Planner.UseHeuristic = true;
            GoapPlan astar = camp.PlanFor(need);
            camp.Planner.UseHeuristic = false;
            GoapPlan uniform = camp.PlanFor(need);

            Assert.IsTrue(astar.Found && uniform.Found);
            Assert.AreEqual(uniform.Cost, astar.Cost, 1e-3f);
            Assert.LessOrEqual(astar.Expanded, uniform.Expanded);
        }

        [Test]
        public void Heuristic_SavesWorkOnTheCamp([Values] Need need)
        {
            var camp = new Camp();
            camp.Planner.UseHeuristic = true;
            int astar = camp.PlanFor(need).Expanded;
            camp.Planner.UseHeuristic = false;
            int uniform = camp.PlanFor(need).Expanded;
            Assert.Less(astar, uniform);
        }

        // ---------------------------------------------------------------- the camp

        [Test]
        public void Camp_ToGetWarm_TakesTheAxeAndChopsWood()
        {
            var camp = new Camp();
            CollectionAssert.AreEqual(new[] { "Pick up flint", "Take the axe", "Chop wood", "Light the fire", "Warm up" }, Names(camp.PlanFor(Need.Cold)));
        }

        [Test]
        public void Camp_WithoutTheAxe_GathersBranchesInstead()
        {
            var camp = new Camp();
            camp.TakeAxeAway(true);
            GoapPlan plan = camp.PlanFor(Need.Cold);
            CollectionAssert.Contains(Names(plan), "Gather branches");
            CollectionAssert.DoesNotContain(Names(plan), "Chop wood");
        }

        [Test]
        public void Camp_FishesOnlyWhenTheFireIsLitToCookIt()
        {
            var camp = new Camp();
            camp.SetFact(Fact.RodInShed, false);
            camp.SetFact(Fact.HasRod, true);
            CollectionAssert.AreEqual(new[] { "Pick berries", "Eat" }, Names(camp.PlanFor(Need.Hunger)), "no fire: a fish can't be cooked");

            camp.SetFact(Fact.FireLit, true);
            CollectionAssert.AreEqual(new[] { "Fish", "Cook the fish", "Eat" }, Names(camp.PlanFor(Need.Hunger)));

            camp.TakeRodAway(true);
            CollectionAssert.AreEqual(new[] { "Pick berries", "Eat" }, Names(camp.PlanFor(Need.Hunger)));
        }

        [Test]
        public void Camp_MovingTheForestAway_MakesGatheringBranchesCheaper()
        {
            var camp = new Camp();
            CollectionAssert.Contains(Names(camp.PlanFor(Need.Cold)), "Chop wood");
            camp.MoveSite(Camp.Forest, new NVector2(14f, -9f));
            camp.MoveSite(Camp.Grove, new NVector2(-1f, 3f));
            CollectionAssert.Contains(Names(camp.PlanFor(Need.Cold)), "Gather branches");
        }

        [Test]
        public void Camp_ReachesItsGoals_AndKeepsItsNeedsInCheck()
        {
            var camp = new Camp(3);
            float worst = 0f;
            for (int i = 0; i < 600 * 30; i++)
            {
                camp.Step(1f / 30f);
                if (i > 60 * 30) worst = System.Math.Max(worst, camp.Needs.Max());
            }
            Assert.Greater(camp.Plans, 10);
            Assert.Less(worst, 1f, "no need is left to max out");
        }

        [Test]
        public void Camp_PlansAgain_WhenTheWorldChangesUnderIt()
        {
            var camp = new Camp();
            camp.Needs[(int)Need.Cold] = 0.9f;
            camp.Step(1f / 30f);
            Assert.AreEqual(Need.Cold, camp.Goal);
            CollectionAssert.Contains(Names(camp.Plan), "Take the axe");

            camp.TakeAxeAway(true);
            camp.Step(1f / 30f);
            Assert.AreEqual(1, camp.Replans);
            CollectionAssert.Contains(Names(camp.Plan), "Gather branches");
        }

        [Test]
        public void Camp_PlansAgain_WhenTheFireGoesOutBeforeItCanUseIt()
        {
            var camp = new Camp();
            camp.SetFact(Fact.FireLit, true);
            camp.Needs[(int)Need.Cold] = 0.9f;
            camp.Step(1f / 30f);
            CollectionAssert.AreEqual(new[] { "Warm up" }, Names(camp.Plan));

            // Rain while it walks to the fire: the next plan has to light it again first
            for (int i = 0; i < 10; i++) camp.Step(1f / 30f);
            camp.PutOutFire();
            camp.Step(1f / 30f);
            Assert.GreaterOrEqual(camp.Replans, 1);
            CollectionAssert.Contains(Names(camp.Plan), "Light the fire");
        }
    }
}
