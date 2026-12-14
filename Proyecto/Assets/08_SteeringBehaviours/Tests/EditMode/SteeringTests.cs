// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AICookbook.SteeringBehaviours.Tests
{
    public class SteeringTests
    {
        const float Tolerance = 1e-4f;

        static SteeringAgent Agent(Vector2 position, Vector2 velocity, float maxSpeed = 5f, float maxForce = 10f)
            => new SteeringAgent(position, velocity, maxSpeed, maxForce);

        // ---------------------------------------------------------------- integration

        [Test]
        public void Integrate_ClampsForceAndSpeed()
        {
            var agent = Agent(Vector2.zero, Vector2.zero, maxSpeed: 2f, maxForce: 1f);
            agent.Integrate(new Vector2(100f, 0f), 1f);
            Assert.AreEqual(1f, agent.Velocity.x, Tolerance, "the force is limited to MaxForce");

            for (int i = 0; i < 10; i++) agent.Integrate(new Vector2(100f, 0f), 1f);
            Assert.AreEqual(2f, agent.Velocity.magnitude, Tolerance, "the speed is limited to MaxSpeed");
        }

        // ---------------------------------------------------------------- individual behaviours

        [Test]
        public void Seek_PointsTowardsTheTarget()
        {
            var agent = Agent(Vector2.zero, Vector2.zero);
            Vector2 force = Steering.Seek(agent, new Vector2(10f, 0f));
            Assert.Greater(force.x, 0f);
            Assert.AreEqual(0f, force.y, Tolerance);
        }

        [Test]
        public void Seek_AlreadyFlyingAtFullSpeedTowardsTheTarget_NeedsNoForce()
        {
            var agent = Agent(Vector2.zero, new Vector2(5f, 0f));
            Assert.Less(Steering.Seek(agent, new Vector2(10f, 0f)).magnitude, Tolerance);
        }

        [Test]
        public void Flee_OnlyInsideThePanicRadius()
        {
            var agent = Agent(Vector2.zero, Vector2.zero);
            Assert.AreEqual(Vector2.zero, Steering.Flee(agent, new Vector2(10f, 0f), panicRadius: 5f));

            Vector2 force = Steering.Flee(agent, new Vector2(2f, 0f), panicRadius: 5f);
            Assert.Less(force.x, 0f, "runs in the opposite direction of the threat");
        }

        [Test]
        public void Arrive_SlowsDownInsideTheSlowingRadius()
        {
            var far = Agent(Vector2.zero, Vector2.zero);
            var near = Agent(new Vector2(9f, 0f), Vector2.zero);
            var target = new Vector2(10f, 0f);

            float farDesired = Steering.Arrive(far, target, slowingRadius: 4f).x;   // velocity is zero, so force = desired
            float nearDesired = Steering.Arrive(near, target, slowingRadius: 4f).x;
            Assert.AreEqual(5f, farDesired, Tolerance, "outside the radius it goes at full speed");
            Assert.AreEqual(5f * 1f / 4f, nearDesired, Tolerance, "at 1 unit of a radius of 4 it wants a quarter of the speed");
        }

        [Test]
        public void Arrive_OnTheTarget_Brakes()
        {
            var agent = Agent(new Vector2(3f, 3f), new Vector2(2f, -1f));
            Vector2 force = Steering.Arrive(agent, new Vector2(3f, 3f), slowingRadius: 2f);
            Assert.AreEqual(-agent.Velocity, force);
        }

        [Test]
        public void Pursuit_AimsAheadOfAMovingQuarry()
        {
            var hunter = Agent(Vector2.zero, Vector2.zero);
            var quarry = Agent(new Vector2(10f, 0f), new Vector2(0f, 5f));
            Vector2 force = Steering.Pursuit(hunter, quarry);
            Assert.Greater(force.y, 0f, "aims where the quarry is going, not where it is");
        }

        [Test]
        public void Wander_IsDeterministicWithTheSameSeed()
        {
            var a = Agent(Vector2.zero, Vector2.right);
            var b = Agent(Vector2.zero, Vector2.right);
            var randomA = new System.Random(7);
            var randomB = new System.Random(7);
            for (int i = 0; i < 20; i++)
                Assert.AreEqual(Steering.Wander(a, randomA, 2f, 1f, 0.3f), Steering.Wander(b, randomB, 2f, 1f, 0.3f));
        }

        // ---------------------------------------------------------------- flocking rules

        [Test]
        public void Separation_PushesAwayFromCloseNeighbours()
        {
            var agent = Agent(Vector2.zero, Vector2.zero);
            var neighbours = new List<SteeringAgent> { Agent(new Vector2(0.5f, 0f), Vector2.zero) };
            Assert.Less(Steering.Separation(agent, neighbours, radius: 1f).x, 0f);
        }

        [Test]
        public void Separation_IgnoresNeighboursOutsideItsRadius()
        {
            var agent = Agent(Vector2.zero, Vector2.zero);
            var neighbours = new List<SteeringAgent> { Agent(new Vector2(3f, 0f), Vector2.zero) };
            Assert.AreEqual(Vector2.zero, Steering.Separation(agent, neighbours, radius: 1f));
        }

        [Test]
        public void Alignment_SteersTowardsTheNeighboursHeading()
        {
            var agent = Agent(Vector2.zero, new Vector2(5f, 0f));
            var neighbours = new List<SteeringAgent>
            {
                Agent(new Vector2(1f, 1f), new Vector2(0f, 3f)),
                Agent(new Vector2(-1f, 1f), new Vector2(0f, 4f)),
            };
            Vector2 force = Steering.Alignment(agent, neighbours);
            Assert.Greater(force.y, 0f, "turns towards +Y like its neighbours");
            Assert.Less(force.x, 0f, "and stops going towards +X");
        }

        [Test]
        public void Cohesion_SteersTowardsTheCentreOfTheNeighbours()
        {
            var agent = Agent(Vector2.zero, Vector2.zero);
            var neighbours = new List<SteeringAgent>
            {
                Agent(new Vector2(2f, 2f), Vector2.zero),
                Agent(new Vector2(2f, -2f), Vector2.zero),
            };
            Vector2 force = Steering.Cohesion(agent, neighbours);
            Assert.Greater(force.x, 0f);
            Assert.AreEqual(0f, force.y, Tolerance);
        }

        [Test]
        public void FlockingRules_WithoutNeighbours_DoNothing()
        {
            var agent = Agent(Vector2.zero, Vector2.right);
            var none = new List<SteeringAgent>();
            Assert.AreEqual(Vector2.zero, Steering.Separation(agent, none, 1f));
            Assert.AreEqual(Vector2.zero, Steering.Alignment(agent, none));
            Assert.AreEqual(Vector2.zero, Steering.Cohesion(agent, none));
        }

        // ---------------------------------------------------------------- environment

        [Test]
        public void AvoidObstacles_TurnsAwayFromAnObstacleAhead()
        {
            var agent = Agent(Vector2.zero, new Vector2(5f, 0f));
            var obstacles = new List<Obstacle> { new Obstacle(new Vector2(2f, 0.3f), 1f) }; // ahead, a bit to the left
            Vector2 force = Steering.AvoidObstacles(agent, obstacles, lookAhead: 3f, agentRadius: 0.2f);
            Assert.Less(force.y, 0f, "turns to the side the obstacle is not on");
        }

        [Test]
        public void AvoidObstacles_IgnoresObstaclesBehindOrAside()
        {
            var agent = Agent(Vector2.zero, new Vector2(5f, 0f));
            var obstacles = new List<Obstacle>
            {
                new Obstacle(new Vector2(-4f, 0f), 1f), // behind
                new Obstacle(new Vector2(2f, 3f), 1f),  // the path goes past it
            };
            Assert.AreEqual(Vector2.zero, Steering.AvoidObstacles(agent, obstacles, lookAhead: 3f, agentRadius: 0.2f));
        }

        [Test]
        public void StayWithin_SteersBackFromTheEdge()
        {
            var bounds = new Rect(0f, 0f, 10f, 10f);
            var inside = Agent(new Vector2(5f, 5f), Vector2.right);
            var nearLeft = Agent(new Vector2(0.5f, 5f), new Vector2(-2f, 0f));
            Assert.AreEqual(Vector2.zero, Steering.StayWithin(inside, bounds, margin: 1f));
            Assert.Greater(Steering.StayWithin(nearLeft, bounds, margin: 1f).x, 0f);
        }

        // ---------------------------------------------------------------- spatial grid and flock

        [Test]
        public void SpatialGrid_FindsTheSameNeighboursAsBruteForce()
        {
            var random = new System.Random(3);
            var points = new List<Vector2>();
            for (int i = 0; i < 300; i++)
                points.Add(new Vector2((float)random.NextDouble() * 40f - 20f, (float)random.NextDouble() * 20f - 10f));

            var grid = new SpatialGrid(2.5f);
            grid.Rebuild(points);
            var results = new List<int>();

            foreach (float radius in new[] { 0.5f, 2.5f, 6f })
            {
                for (int i = 0; i < points.Count; i += 7)
                {
                    grid.Query(points[i], radius, results, exclude: i);
                    var expected = new List<int>();
                    for (int j = 0; j < points.Count; j++)
                        if (j != i && (points[j] - points[i]).sqrMagnitude <= radius * radius)
                            expected.Add(j);

                    results.Sort();
                    CollectionAssert.AreEqual(expected, results, $"point {i}, radius {radius}");
                }
            }
        }

        [Test]
        public void Flock_StaysInsideItsArea()
        {
            var bounds = new Rect(-16f, -9f, 32f, 18f);
            var flock = new Flock(bounds, 120, seed: 1);
            for (int i = 0; i < 1200; i++) flock.Step(1f / 60f);

            var loose = new Rect(bounds.x - 1f, bounds.y - 1f, bounds.width + 2f, bounds.height + 2f);
            foreach (var boid in flock.Boids)
                Assert.IsTrue(loose.Contains(boid.Position), $"boid at {boid.Position} left the area");
        }

        [Test]
        public void Flock_WithTheSameSeed_IsDeterministic()
        {
            var bounds = new Rect(-16f, -9f, 32f, 18f);
            var a = new Flock(bounds, 50, seed: 4);
            var b = new Flock(bounds, 50, seed: 4);
            for (int i = 0; i < 200; i++)
            {
                a.Step(1f / 60f);
                b.Step(1f / 60f);
            }
            for (int i = 0; i < a.Boids.Count; i++)
                Assert.AreEqual(a.Boids[i].Position, b.Boids[i].Position);
        }

        [Test]
        public void Flock_AlignmentMakesTheBoidsFlyTogether()
        {
            // Only alignment, every boid sees every other one and no walls: the headings must converge
            var settings = new FlockSettings
            {
                SeparationWeight = 0f, CohesionWeight = 0f, WanderWeight = 0f, BoundsWeight = 0f,
                PerceptionRadius = 1000f,
            };
            var flock = new Flock(new Rect(-50f, -50f, 100f, 100f), 30, seed: 2, settings);
            float before = Polarisation(flock);
            for (int i = 0; i < 180; i++) flock.Step(1f / 60f);
            Assert.Less(before, 0.5f, "they start flying in random directions");
            Assert.Greater(Polarisation(flock), 0.95f);
        }

        /// <summary> 1 when every boid flies in the same direction, close to 0 when they go anywhere </summary>
        static float Polarisation(Flock flock)
        {
            Vector2 sum = Vector2.zero;
            foreach (var boid in flock.Boids) sum += boid.Heading;
            return sum.magnitude / flock.Boids.Count;
        }

        [Test]
        public void Flock_PredatorCatchesBoids()
        {
            var flock = new Flock(new Rect(-8f, -8f, 16f, 16f), 40, seed: 5) { Mode = FlockMode.Predator };
            for (int i = 0; i < 60 * 30 && flock.Catches == 0; i++) flock.Step(1f / 60f);
            Assert.Greater(flock.Catches, 0);
            Assert.AreEqual(40, flock.Boids.Count, "a caught boid reappears somewhere else");
        }

        // ---------------------------------------------------------------- obstacles are never crossed

        [Test]
        public void AvoidObstacles_InsideAnObstacle_SteersStraightOut()
        {
            var agent = Agent(new Vector2(0.5f, 0f), new Vector2(-5f, 0f)); // inside, heading for its centre
            var obstacles = new List<Obstacle> { new Obstacle(Vector2.zero, 1f) };
            Vector2 force = Steering.AvoidObstacles(agent, obstacles, lookAhead: 3f, agentRadius: 0.2f);
            Assert.Greater(force.x, 0f);
        }

        [Test]
        public void KeepOutOfObstacles_PutsTheAgentOnTheEdge_AndLetsItSlideRound()
        {
            var agent = Agent(new Vector2(0.5f, 0.1f), new Vector2(-3f, 2f));
            var obstacles = new List<Obstacle> { new Obstacle(Vector2.zero, 1f) };
            Assert.IsTrue(Steering.KeepOutOfObstacles(agent, obstacles, agentRadius: 0.2f));
            Assert.AreEqual(1.2f, agent.Position.magnitude, 1e-4f);
            Vector2 normal = agent.Position.normalized;
            Assert.GreaterOrEqual(Vector2.Dot(agent.Velocity, normal), -1e-4f, "no velocity left into the obstacle");
            Assert.Greater(agent.Velocity.magnitude, 0.5f, "it keeps the sideways part");
            Assert.IsFalse(Steering.KeepOutOfObstacles(agent, obstacles, agentRadius: 0.2f));
        }

        [Test]
        public void Accumulate_GivesTheFirstForcesPriority()
        {
            Vector2 total = Vector2.zero;
            float budget = 10f;
            Steering.Accumulate(ref total, ref budget, new Vector2(0f, 8f));
            Steering.Accumulate(ref total, ref budget, new Vector2(6f, 0f));
            Steering.Accumulate(ref total, ref budget, new Vector2(-50f, 0f));
            Assert.AreEqual(new Vector2(2f, 8f), total, "the first in full, the second cut to what is left, the third not at all");
            Assert.AreEqual(0f, budget);
        }

        [Test]
        public void Flock_NeverEntersAnObstacle_InAnyMode()
        {
            var bounds = new Rect(-12f, -7f, 24f, 14f);
            foreach (FlockMode mode in new[] { FlockMode.Flocking, FlockMode.Mouse, FlockMode.Predator })
            {
                var flock = new Flock(bounds, 120, seed: 6) { Mode = mode };
                flock.Obstacles.Add(new Obstacle(new Vector2(-6f, 2f), 1.6f));
                flock.Obstacles.Add(new Obstacle(new Vector2(0f, 0f), 1.2f));
                flock.Obstacles.Add(new Obstacle(new Vector2(5f, -3f), 1.2f));
                for (int step = 0; step < 30 * 40; step++)
                {
                    // The mouse sits behind an obstacle, then on top of one: the flock is pulled straight at them
                    float t = step / 30f;
                    flock.MouseTarget = t < 20f ? new Vector2(-8.5f, 2f) : new Vector2(0.3f, 0.2f);
                    flock.Step(1f / 30f);
                    foreach (var boid in flock.Boids)
                    foreach (var obstacle in flock.Obstacles)
                        Assert.GreaterOrEqual(Vector2.Distance(boid.Position, obstacle.Center), obstacle.Radius + flock.Settings.BoidRadius - 1e-3f,
                            $"{mode}: a boid went into an obstacle at step {step}");
                }
            }
        }
    }
}
