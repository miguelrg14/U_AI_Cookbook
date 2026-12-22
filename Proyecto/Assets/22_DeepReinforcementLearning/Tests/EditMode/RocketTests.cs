// Miguel Rodríguez Gallego
using NUnit.Framework;
using UnityEngine;

namespace AICookbook.DeepReinforcementLearning.Tests
{
    public class RocketTests
    {
        static Rocket At(float x, float y, float fall = 0f, float angle = 0f)
            => new Rocket { Position = new Vector2(x, y), Velocity = new Vector2(0f, -fall), Angle = angle };

        static float Fly(Rocket rocket, int action, int most = 1000)
        {
            float total = 0f;
            while (rocket.Ending == Ending.Flying && most-- > 0) total += rocket.Advance(action);
            return total;
        }

        [Test]
        public void Coasting_Crashes_AndHoldingTheEngineGetsLost()
        {
            Rocket down = At(0f, 10f), up = At(0f, 10f);
            Fly(down, Rocket.Nothing); Fly(up, Rocket.Main);
            Assert.That(down.Ending, Is.EqualTo(Ending.Crashed));
            Assert.That(up.Ending, Is.EqualTo(Ending.Lost));
        }

        [TestCase(0f, 0.5f, 0f, Ending.Landed)]
        [TestCase(4f, 0.5f, 0f, Ending.Missed)]
        [TestCase(0f, 3f, 0f, Ending.Crashed)]
        [TestCase(0f, 0.5f, 0.6f, Ending.Crashed)]
        public void Touchdown_DependsOnPlaceSpeedAndTilt(float x, float fall, float angle, Ending expected)
        {
            var rocket = At(x, 0.01f, fall, angle);
            Fly(rocket, Rocket.Nothing);
            Assert.That(rocket.Ending, Is.EqualTo(expected));
        }

        [Test]
        public void SideEngines_TurnToTheirSide()
        {
            Rocket left = At(0f, 10f), right = At(0f, 10f);
            Fly(left, Rocket.TurnLeft, 5); Fly(right, Rocket.TurnRight, 5);
            Assert.That(left.Angle, Is.GreaterThan(0.05f));
            Assert.That(right.Angle, Is.EqualTo(-left.Angle).Within(1e-4f));
        }

        [Test]
        public void Rewards_PreferLandingToEverythingElse_AndHoveringIsNotAWayOut()
        {
            // The first version of the reward made waiting safer than trying, and the rockets learned to hover for ever
            Rocket land = At(0f, 0.01f, 0.5f), miss = At(4f, 0.01f, 0.5f), crash = At(0f, 0.01f, 3f), wait = At(0f, 6f);
            float landed = Fly(land, 0), missed = Fly(miss, 0), crashed = Fly(crash, 0), waited = 0f;
            while (wait.Ending == Ending.Flying) waited += wait.Advance(wait.Velocity.y < 0f ? Rocket.Main : Rocket.Nothing);
            Assert.That(wait.Ending, Is.EqualTo(Ending.OutOfTime));
            Assert.That(landed, Is.GreaterThan(4f));
            Assert.That(missed, Is.LessThan(0f));
            Assert.That(waited, Is.LessThan(crashed));
        }

        [Test]
        public void WhatItSees_DependsOnlyOnWhereThePadIsFromIt()
        {
            float[] a = new float[Rocket.Observations], b = new float[Rocket.Observations];
            new Rocket { Position = new Vector2(3f, 5f), Pad = 1f }.Observe(a);
            new Rocket { Position = new Vector2(-2f, 5f), Pad = -4f }.Observe(b);
            Assert.That(a, Is.EqualTo(b));
        }

        [Test]
        public void SameSeed_LearnsTheSame()
        {
            PolicyLearner a = new PolicyLearner(Algorithm.Ppo, 8, 5), b = new PolicyLearner(Algorithm.Ppo, 8, 5);
            for (int i = 0; i < 3; i++) { a.Update(); b.Update(); }
            Assert.That(a.Actor.Weights[0], Is.EqualTo(b.Actor.Weights[0]));
            Assert.That(a.Updates, Is.EqualTo(3));
            Assert.That(a.Steps, Is.EqualTo(3 * 8 * 64));
        }

        [Test]
        public void Reinforce_DoesNotTouchTheCritic()
        {
            var learner = new PolicyLearner(Algorithm.Reinforce, 8, 5);
            var before = (float[])learner.Critic.Weights[0].Clone();
            learner.Update();
            Assert.That(learner.Critic.Weights[0], Is.EqualTo(before));
        }

        [Test]
        public void Ppo_LearnsToLand()
        {
            var learner = new PolicyLearner(Algorithm.Ppo, 48, 3);
            Assert.That(learner.Exam(50, 7), Is.LessThan(0.2f), "it can't land before learning");
            // Stops as soon as it is good: how long that takes depends a little on the machine's floating point
            float landed = 0f;
            for (int i = 0; i < 100 && landed < 0.85f; i++)
            {
                learner.Update();
                if (i % 5 == 4) landed = learner.Exam(60, 7);
            }
            Assert.That(landed, Is.GreaterThanOrEqualTo(0.85f));
            Assert.That(learner.Value(0f, 2f, new Vector2(0f, -1f)), Is.GreaterThan(learner.Value(12f, 2f, new Vector2(0f, -1f))), "the critic prefers being over the pad");
        }
    }
}
