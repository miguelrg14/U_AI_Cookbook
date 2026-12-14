// Miguel Rodríguez Gallego
using NUnit.Framework;
using UnityEngine;

namespace AICookbook.UtilityAI.Tests
{
    public class UtilityAITests
    {
        const float Tolerance = 1e-4f;
        static readonly Rect Area = new Rect(-16f, -9f, 32f, 18f);

        // ---------------------------------------------------------------- curves

        [Test]
        public void Curves_StayInsideZeroToOne()
        {
            var curves = new[]
            {
                ResponseCurve.Linear(), ResponseCurve.Linear(inverted: true), ResponseCurve.Power(2f), ResponseCurve.Power(0.4f, inverted: true),
                ResponseCurve.Logistic(12f, 0.3f), ResponseCurve.Logistic(10f, 0.6f, inverted: true),
            };
            foreach (var curve in curves)
                for (float x = -0.5f; x <= 1.5f; x += 0.05f)
                {
                    float y = curve.Evaluate(x);
                    Assert.That(y, Is.InRange(0f, 1f), $"{curve.Kind} at {x}");
                }
        }

        [Test]
        public void Curves_HaveTheExpectedShape()
        {
            Assert.AreEqual(0.25f, ResponseCurve.Power(2f).Evaluate(0.5f), Tolerance, "quadratic: mild needs matter little");
            Assert.AreEqual(0.5f, ResponseCurve.Logistic(10f, 0.6f).Evaluate(0.6f), Tolerance, "logistic: 0.5 at the midpoint");
            Assert.AreEqual(0.7f, ResponseCurve.Linear(inverted: true).Evaluate(0.3f), Tolerance);
            Assert.Less(ResponseCurve.Logistic(12f, 0.3f).Evaluate(0f), 0.05f);
            Assert.Greater(ResponseCurve.Logistic(12f, 0.3f).Evaluate(1f), 0.95f);
        }

        // ---------------------------------------------------------------- scoring

        [Test]
        public void Score_AnyConsiderationAtZeroVetoesTheAction()
        {
            var action = new UtilityAction<float>("Test")
                .Consider("Always", _ => 1f, ResponseCurve.Linear())
                .Consider("Never", _ => 0f, ResponseCurve.Linear());
            Assert.AreEqual(0f, action.Score(0f));
        }

        [Test]
        public void Score_CompensationKeepsActionsWithManyConsiderationsComparable()
        {
            // Raw product of three 0.8 is 0.512; the compensation factor brings it back towards 0.8
            float compensated = UtilityAction<float>.Combine(3, _ => 0.8f);
            Assert.Greater(compensated, 0.512f);
            Assert.Less(compensated, 0.8f);
            Assert.AreEqual(0.8f, UtilityAction<float>.Combine(1, _ => 0.8f), Tolerance, "one consideration is not modified");
        }

        [Test]
        public void Score_IsMultipliedByTheWeight()
        {
            var action = new UtilityAction<float>("Weighted", 0.5f).Consider("Input", x => x, ResponseCurve.Linear());
            Assert.AreEqual(0.4f, action.Score(0.8f), Tolerance);
        }

        // ---------------------------------------------------------------- reasoner

        enum Choice { A, B }

        static Reasoner<float, Choice> TwoChoices() => new Reasoner<float, Choice>()
            .Add(Choice.A, new UtilityAction<float>("A").Consider("x", x => x, ResponseCurve.Linear()))
            .Add(Choice.B, new UtilityAction<float>("B").Consider("1 - x", x => 1f - x, ResponseCurve.Linear()));

        [Test]
        public void Reasoner_PicksTheHighestScore()
        {
            var reasoner = TwoChoices();
            var scores = new float[2];
            Assert.AreEqual(Choice.A, reasoner.Decide(0.8f, Choice.B, scores));
            Assert.AreEqual(0.8f, scores[0], Tolerance);
            Assert.AreEqual(0.2f, scores[1], Tolerance);
        }

        [Test]
        public void Reasoner_InertiaAvoidsSwitchingOnATinyDifference()
        {
            var reasoner = TwoChoices();
            var scores = new float[2];
            Assert.AreEqual(Choice.B, reasoner.Decide(0.52f, Choice.B, scores), "A is only slightly better: keep doing B");
            Assert.AreEqual(Choice.A, reasoner.Decide(0.7f, Choice.B, scores), "A is clearly better: switch");
        }

        // ---------------------------------------------------------------- the animals' decisions

        static Creature Rabbit(Ecosystem world, Vector2 position)
        {
            var rabbit = world.Spawn(Species.Rabbit, position, adult: true);
            rabbit.Hunger = rabbit.Thirst = rabbit.Fatigue = 0.1f;
            rabbit.ReproduceCooldown = 100f;
            return rabbit;
        }

        static CreatureAction Decide(Ecosystem world, Creature c)
        {
            world.Sense(c);
            var brain = world.BrainOf(c);
            return brain.Decide(c, CreatureAction.Wander, new float[brain.Actions.Count]);
        }

        static Ecosystem EmptyWorld()
        {
            var world = new Ecosystem(Area, seed: 1, rabbits: 0);
            world.Creatures.Clear();
            return world;
        }

        [Test]
        public void ThirstyRabbit_GoesToDrink()
        {
            var world = EmptyWorld();
            var rabbit = Rabbit(world, Vector2.zero);
            rabbit.Thirst = 0.85f;
            Assert.AreEqual(CreatureAction.Drink, Decide(world, rabbit));
        }

        [Test]
        public void HungryRabbit_GoesToEat()
        {
            var world = EmptyWorld();
            var rabbit = Rabbit(world, Vector2.zero);
            rabbit.Hunger = 0.85f;
            Assert.AreEqual(CreatureAction.Eat, Decide(world, rabbit));
        }

        [Test]
        public void TiredRabbit_Sleeps_UnlessAFoxIsClose()
        {
            var world = EmptyWorld();
            var rabbit = Rabbit(world, Vector2.zero);
            rabbit.Fatigue = 0.9f;
            Assert.AreEqual(CreatureAction.Sleep, Decide(world, rabbit));

            world.Spawn(Species.Fox, new Vector2(1.5f, 0f), adult: true);
            Assert.AreEqual(CreatureAction.Flee, Decide(world, rabbit), "danger beats tiredness");
        }

        [Test]
        public void HungryFox_HuntsTheRabbitItSees()
        {
            var world = EmptyWorld();
            var fox = world.Spawn(Species.Fox, Vector2.zero, adult: true);
            fox.Hunger = 0.8f;
            fox.Thirst = fox.Fatigue = 0.1f;
            Rabbit(world, new Vector2(3f, 0f));
            Assert.AreEqual(CreatureAction.Hunt, Decide(world, fox));
        }

        // ---------------------------------------------------------------- the ecosystem

        [Test]
        public void DrinkingAndEating_SatisfyTheNeeds()
        {
            var world = EmptyWorld();
            var rabbit = Rabbit(world, world.Ponds[0].Center + Vector2.right * (world.Ponds[0].Radius + 0.2f));
            rabbit.Thirst = 0.7f;
            for (int i = 0; i < 30; i++) world.Step(1f / 30f);
            Assert.Less(rabbit.Thirst, 0.7f, "it was next to the water and thirsty: it drank");
        }

        [Test]
        public void RabbitWithoutWater_DiesOfThirst()
        {
            var world = EmptyWorld();
            world.Ponds.Clear();
            world.Ponds.Add(new Pond(new Vector2(1000f, 1000f), 1f)); // unreachable
            var rabbit = Rabbit(world, Vector2.zero);
            rabbit.Thirst = 0.95f;
            world.Settings.Foxes = 0;
            for (int i = 0; i < 30 * 10; i++) world.Step(1f / 30f);
            Assert.IsFalse(rabbit.Alive);
            Assert.AreEqual(CauseOfDeath.Thirst, rabbit.Death);
            Assert.AreEqual(1, world.Deaths[CauseOfDeath.Thirst]);
        }

        [Test]
        public void Fox_CatchesARabbit()
        {
            var world = EmptyWorld();
            var fox = world.Spawn(Species.Fox, Vector2.zero, adult: true);
            fox.Hunger = 0.9f;
            fox.Thirst = fox.Fatigue = 0f;
            var rabbit = Rabbit(world, new Vector2(2f, 0f));
            rabbit.Fatigue = 0.95f; // too tired to run far
            for (int i = 0; i < 30 * 20 && rabbit.Alive; i++) world.Step(1f / 30f);
            Assert.AreEqual(CauseOfDeath.Eaten, rabbit.Death);
            Assert.Less(fox.Hunger, 0.9f, "the meal fed the fox");
        }

        [Test]
        public void Ecosystem_IsDeterministicWithTheSameSeed()
        {
            var a = new Ecosystem(Area, seed: 3);
            var b = new Ecosystem(Area, seed: 3);
            for (int i = 0; i < 30 * 20; i++)
            {
                a.Step(1f / 30f);
                b.Step(1f / 30f);
            }
            Assert.AreEqual(a.Creatures.Count, b.Creatures.Count);
            for (int i = 0; i < a.Creatures.Count; i++)
                Assert.AreEqual(a.Creatures[i].Position, b.Creatures[i].Position);
        }

        [Test]
        public void Ecosystem_WithDefaultSettings_KeepsRabbitsAliveForMinutes()
        {
            var world = new Ecosystem(Area, seed: 0);
            for (int i = 0; i < 30 * 180; i++)
            {
                world.Step(1f / 30f);
                Assert.Greater(world.CountAlive(Species.Rabbit), 0, $"the rabbits died out after {world.Time:F0} s");
            }
            Assert.Greater(world.Births, 0, "rabbits reproduce");
        }
    }
}
