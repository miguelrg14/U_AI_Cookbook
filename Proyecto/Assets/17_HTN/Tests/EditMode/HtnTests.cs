// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AICookbook.Htn.Tests
{
    public class HtnTests
    {
        const float Dt = 1f / 30f;

        // ---------------------------------------------------------------- the planner, on a toy domain

        class Counter : IHtnState<Counter>
        {
            public int Value;
            public List<string> Log = new List<string>();
            public Counter Clone() => new Counter { Value = Value, Log = new List<string>(Log) };
        }

        static Operator<Counter> Add(int n, int max = int.MaxValue) =>
            new Operator<Counter>($"add {n}", s => s.Value + n <= max, s => s.Value += n);

        static Operator<Counter> Require(int value) => new Operator<Counter>($"require {value}", s => s.Value == value, null);

        [Test]
        public void Planner_DecomposesInOrder_AndPrefersTheFirstMethodThatApplies()
        {
            var root = new CompoundTask<Counter>("root",
                new Method<Counter>("never", s => false, Add(100)),
                new Method<Counter>("first choice", null, Add(1), Add(2)),
                new Method<Counter>("second choice", null, Add(5)));
            var plan = new HtnPlanner<Counter>().Plan(new Counter(), root);
            Assert.IsTrue(plan.Found);
            CollectionAssert.AreEqual(new[] { "add 1", "add 2" }, plan.Steps.Select(s => s.Name));
            Assert.AreEqual(0, plan.Backtracks);

            var methods = plan.Trace.Children;
            Assert.AreEqual(TraceStatus.NotApplicable, methods[0].Status);
            Assert.AreEqual(TraceStatus.Chosen, methods[1].Status);
            Assert.AreEqual(2, methods.Count, "the third method is never tried");
        }

        [Test]
        public void Planner_BacksUp_WhenALaterTaskFails()
        {
            // The first way to reach 3 leaves the counter at 4, so the check after it fails and the planner tries the second
            var reach = new CompoundTask<Counter>("reach three",
                new Method<Counter>("big steps", null, Add(2), Add(2)),
                new Method<Counter>("small steps", null, Add(1), Add(2)));
            var root = new CompoundTask<Counter>("root", new Method<Counter>("only", null, reach, Require(3)));
            var plan = new HtnPlanner<Counter>().Plan(new Counter(), root);
            Assert.IsTrue(plan.Found);
            CollectionAssert.AreEqual(new[] { "add 1", "add 2", "require 3" }, plan.Steps.Select(s => s.Name));
            Assert.AreEqual(1, plan.Backtracks);

            TraceNode reachNode = plan.Trace.Children[0].Children[0];
            Assert.AreEqual(TraceStatus.Failed, reachNode.Children[0].Status, "big steps: tried and given up");
            Assert.AreEqual(TraceStatus.Chosen, reachNode.Children[1].Status);
        }

        [Test]
        public void Planner_FailsWhenNothingWorks_AndStopsOnADomainThatNeverEnds()
        {
            var root = new CompoundTask<Counter>("root", new Method<Counter>("too far", null, Add(5, max: 3)));
            var plan = new HtnPlanner<Counter>().Plan(new Counter(), root);
            Assert.IsFalse(plan.Found);
            Assert.IsEmpty(plan.Steps);
            Assert.AreEqual(TraceStatus.Failed, plan.Trace.Status);

            CompoundTask<Counter> loop = null;
            loop = new CompoundTask<Counter>("loop", _ => new[] { new Method<Counter>("again", null, _ => new HtnTask<Counter>[] { Add(1), loop }) });
            var planner = new HtnPlanner<Counter> { MaxDecompositions = 300 };
            Assert.IsFalse(planner.Plan(new Counter(), loop).Found);
        }

        [Test]
        public void Planner_SimulatesTheState_SoLaterMethodsSeeWhatEarlierStepsDid()
        {
            var second = new CompoundTask<Counter>("second",
                new Method<Counter>("if one", s => s.Value == 1, Add(10)),
                new Method<Counter>("otherwise", null, Add(100)));
            var root = new CompoundTask<Counter>("root", new Method<Counter>("only", null, Add(1), second));
            var plan = new HtnPlanner<Counter>().Plan(new Counter(), root);
            CollectionAssert.AreEqual(new[] { "add 1", "add 10" }, plan.Steps.Select(s => s.Name));
        }

        // ---------------------------------------------------------------- the kitchen domain

        static Kitchen Quiet()
        {
            var kitchen = new Kitchen { AutoOrders = false };
            return kitchen;
        }

        static List<string> Steps(Kitchen kitchen) => kitchen.Planner.Plan(kitchen.State, Kitchen.Work()).Steps.Select(s => s.Name).ToList();

        static void Before(List<string> steps, string first, string then)
        {
            Assert.Contains(first, steps);
            Assert.Contains(then, steps);
            Assert.Less(steps.IndexOf(first), steps.IndexOf(then), $"\"{first}\" before \"{then}\"");
        }

        [Test]
        public void Burger_IsGatheredCookedPutTogetherAndHandedOver()
        {
            var kitchen = Quiet();
            kitchen.AddOrder(Dish.Burger);
            var steps = Steps(kitchen);
            Before(steps, "Take a patty", "Grill the patty");
            Before(steps, "Take a lettuce", "Chop the lettuce");
            Before(steps, "Grill the patty", "Put the burger together");
            Before(steps, "Take a plate", "Put the burger together");
            Assert.AreEqual("Hand over the burger", steps.Last());
            Assert.IsFalse(steps.Contains("Restock the fridge"));
            Assert.IsFalse(steps.Any(s => s.StartsWith("Walk") && steps.IndexOf(s) + 1 < steps.Count && steps[steps.IndexOf(s) + 1] == s), "no walking twice in a row");
        }

        [Test]
        public void Methods_AdaptThePlan_ToTheKitchen()
        {
            var kitchen = Quiet();
            kitchen.AddOrder(Dish.Burger);

            kitchen.EmptyFridge();
            Before(Steps(kitchen), "Restock the fridge", "Take a bun");

            kitchen = Quiet();
            kitchen.AddOrder(Dish.Burger);
            kitchen.DirtyGrill();
            Before(Steps(kitchen), "Clean the grill", "Grill the patty");

            kitchen.SetGrillBroken(true);
            var steps = Steps(kitchen);
            Assert.Contains("Fry the patty", steps);
            Assert.IsFalse(steps.Contains("Grill the patty"));

            kitchen = Quiet();
            kitchen.AddOrder(Dish.Salad);
            kitchen.DropPlates();
            kitchen.State.DirtyPlates = 1;
            Before(Steps(kitchen), "Wash a plate", "Put the salad together");
        }

        [Test]
        public void WhatTheCookHolds_IsUsed_NotFetchedAgain()
        {
            var kitchen = Quiet();
            kitchen.AddOrder(Dish.Burger);
            kitchen.State.Hands.AddRange(new[] { "cooked patty", "bun" });
            var steps = Steps(kitchen);
            Assert.IsFalse(steps.Contains("Grill the patty"));
            Assert.IsFalse(steps.Contains("Take a bun"));
            Assert.Contains("Chop the lettuce", steps);
        }

        [Test]
        public void Soup_NeedsTwoChoppedTomatoes_AndTheStove()
        {
            var kitchen = Quiet();
            kitchen.AddOrder(Dish.Soup);
            var steps = Steps(kitchen);
            Assert.AreEqual(2, steps.Count(s => s == "Chop the tomato"));
            Before(steps, "Chop the tomato", "Boil the soup");
        }

        [Test]
        public void AnOrderThatCantBeCooked_IsSkipped_ForTheNextOne()
        {
            var kitchen = Quiet();
            Order burger = kitchen.AddOrder(Dish.Burger);
            kitchen.AddOrder(Dish.Salad);
            burger.Patience = 10f; // the burger is the most urgent
            kitchen.SetGrillBroken(true);
            kitchen.SetStoveBroken(true);
            var plan = kitchen.Planner.Plan(kitchen.State, Kitchen.Work());
            Assert.IsTrue(plan.Found);
            Assert.AreEqual("Hand over the salad", plan.Steps.Last().Name);
            Assert.Greater(plan.Backtracks, 0);
            Assert.AreEqual(TraceStatus.Failed, plan.Trace.Children[0].Status, "the burger was tried first");
            Assert.AreEqual(TraceStatus.Chosen, plan.Trace.Children[1].Status);
        }

        [Test]
        public void TheMostUrgentOrder_IsServedFirst()
        {
            var kitchen = Quiet();
            kitchen.AddOrder(Dish.Salad);
            Order soup = kitchen.AddOrder(Dish.Soup);
            soup.Patience = 20f;
            Assert.AreEqual("Hand over the soup", Steps(kitchen).Last());
        }

        [Test]
        public void WithNothingToDo_TheCookTidiesUp_ThenWaits()
        {
            var kitchen = Quiet();
            kitchen.DirtyGrill();
            kitchen.State.DirtyPlates = 2;
            var steps = Steps(kitchen);
            Assert.Contains("Clean the grill", steps);
            Assert.Contains("Wash the dishes", steps);

            kitchen = Quiet();
            CollectionAssert.AreEqual(new[] { "Wait" }, Steps(kitchen));
        }

        // ---------------------------------------------------------------- carrying it out

        static void RunUntil(Kitchen kitchen, System.Func<bool> done, float seconds)
        {
            for (int i = 0; i < seconds * 30 && !done(); i++) kitchen.Step(Dt);
        }

        [Test]
        public void TheCook_ServesAnOrder_FromStartToFinish()
        {
            var kitchen = Quiet();
            kitchen.AddOrder(Dish.Burger);
            RunUntil(kitchen, () => kitchen.Served > 0, 60f);
            Assert.AreEqual(1, kitchen.Served);
            Assert.IsEmpty(kitchen.State.Orders);
            Assert.AreEqual(Kitchen.FridgeCapacity - 1, kitchen.State.Stock("patty"));
            Assert.AreEqual(1, kitchen.State.GrillUses);
        }

        [Test]
        public void TheCook_PlansAgain_WhenTheKitchenChangesUnderIt()
        {
            var kitchen = Quiet();
            kitchen.AddOrder(Dish.Burger);
            RunUntil(kitchen, () => kitchen.State.Holding("patty"), 30f);
            Assert.IsTrue(kitchen.State.Holding("patty"));
            // On the way to the grill, it breaks: the patty goes on the stove instead
            kitchen.SetGrillBroken(true);
            int replans = kitchen.Replans;
            bool fried = false;
            for (int i = 0; i < 60 * 30 && kitchen.Served == 0; i++)
            {
                kitchen.Step(Dt);
                fried |= kitchen.CurrentStep?.Name == "Fry the patty";
            }
            Assert.Greater(kitchen.Replans, replans);
            Assert.IsTrue(fried);
            Assert.AreEqual(1, kitchen.Served);
            Assert.AreEqual(Kitchen.FridgeCapacity - 1, kitchen.State.Stock("patty"), "it kept the patty it was holding");

            // The fridge is emptied between planning and taking: the step's check fails and it restocks
            kitchen.AddOrder(Dish.Salad);
            RunUntil(kitchen, () => kitchen.CurrentStep?.Name == "Take a lettuce", 30f);
            kitchen.State.Fridge["lettuce"] = 0; // not announced: only the step's own check can find out
            RunUntil(kitchen, () => kitchen.Served == 2, 90f);
            Assert.AreEqual(2, kitchen.Served);
            StringAssert.Contains("could no longer be done", kitchen.LastReplanReason);
        }

        [Test]
        public void AShift_KeepsUpWithTheOrders()
        {
            var kitchen = new Kitchen(4);
            RunUntil(kitchen, () => false, 600f);
            Assert.Greater(kitchen.Served, 14);
            Assert.LessOrEqual(kitchen.Failed, 3);
            Assert.IsTrue(kitchen.Plan.Found);
        }
    }
}
