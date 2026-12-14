// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using NUnit.Framework;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;

namespace AICookbook.GeneticAlgorithms.Tests
{
    /// <summary> The five optimizers of the 3D demo on test functions and on the cannon problem </summary>
    public class OptimizerTests
    {
        const int Dimensions = 5;

        static Optimizer Make(int kind, int dimensions, int population, int seed) => kind switch
        {
            0 => new RandomSearch(dimensions, population, seed),
            1 => new GeneticOptimizer(dimensions, population, seed),
            2 => new DifferentialEvolution(dimensions, population, seed),
            3 => new ParticleSwarm(dimensions, population, seed),
            _ => new CmaEs(dimensions, population, seed),
        };

        static readonly int[] All = { 0, 1, 2, 3, 4 };
        static readonly int[] Learners = { 1, 2, 3, 4 };

        /// <summary> Best (0) at 0.3, 0.4, 0.5... falling with the squared distance </summary>
        static float Sphere(float[] x)
        {
            float sum = 0f;
            for (int i = 0; i < x.Length; i++) sum += (x[i] - 0.3f - 0.1f * i) * (x[i] - 0.3f - 0.1f * i);
            return -sum;
        }

        /// <summary>
        ///     A long, thin valley turned at a random angle: one direction matters a thousand times more than another,
        ///     and no direction lines up with the axes
        /// </summary>
        static Func<float[], float> RotatedEllipsoid(int seed)
        {
            var random = new Random(seed);
            var axes = new double[Dimensions][];
            for (int i = 0; i < Dimensions; i++)
            {
                axes[i] = new double[Dimensions];
                for (int j = 0; j < Dimensions; j++) axes[i][j] = random.NextDouble() - 0.5;
                for (int k = 0; k < i; k++)
                {
                    double dot = 0.0;
                    for (int j = 0; j < Dimensions; j++) dot += axes[i][j] * axes[k][j];
                    for (int j = 0; j < Dimensions; j++) axes[i][j] -= dot * axes[k][j];
                }
                double length = 0.0;
                for (int j = 0; j < Dimensions; j++) length += axes[i][j] * axes[i][j];
                length = Math.Sqrt(length);
                for (int j = 0; j < Dimensions; j++) axes[i][j] /= length;
            }
            return x =>
            {
                double sum = 0.0;
                for (int i = 0; i < Dimensions; i++)
                {
                    double y = 0.0;
                    for (int j = 0; j < Dimensions; j++) y += axes[i][j] * (x[j] - 0.5);
                    sum += Math.Pow(1e3, i / (Dimensions - 1.0)) * y * y;
                }
                return (float)-sum;
            };
        }

        // ---------------------------------------------------------------- ask / tell

        [Test]
        public void Ask_GivesOneBatchOfCandidatesInsideTheSearchSpace([ValueSource(nameof(All))] int kind)
        {
            Optimizer optimizer = Make(kind, Dimensions, 16, 1);
            for (int round = 0; round < 20; round++)
            {
                IReadOnlyList<float[]> batch = optimizer.Ask();
                Assert.AreEqual(16, batch.Count);
                Assert.AreSame(batch, optimizer.Ask(), "asking twice before telling gives the same batch");
                foreach (float[] candidate in batch)
                {
                    Assert.AreEqual(Dimensions, candidate.Length);
                    foreach (float value in candidate) Assert.That(value, Is.InRange(0f, 1f));
                }
                var scores = new List<float>();
                foreach (float[] candidate in batch) scores.Add(Sphere(candidate));
                optimizer.Tell(scores);
            }
            Assert.AreEqual(20, optimizer.Generation);
            Assert.AreEqual(20 * 16, optimizer.Evaluations);
        }

        [Test]
        public void Tell_NeedsOneScorePerCandidate()
        {
            var optimizer = new CmaEs(3, 10, 1);
            optimizer.Ask();
            Assert.Throws<ArgumentException>(() => optimizer.Tell(new float[3]));
        }

        [Test]
        public void BestSoFar_NeverGetsWorse([ValueSource(nameof(All))] int kind)
        {
            Optimizer optimizer = Make(kind, Dimensions, 12, 2);
            optimizer.Run(Sphere, 40);
            for (int i = 1; i < optimizer.BestHistory.Count; i++)
                Assert.GreaterOrEqual(optimizer.BestHistory[i], optimizer.BestHistory[i - 1]);
            Assert.AreEqual(optimizer.BestFitness, Sphere(optimizer.Best), 1e-6f, "the best candidate kept is the one that scored best");
        }

        [Test]
        public void DifferentialEvolution_NeverReplacesAMemberWithAWorseOne()
        {
            var de = new DifferentialEvolution(Dimensions, 12, 3);
            float previous = float.NegativeInfinity;
            for (int round = 0; round < 30; round++)
            {
                de.Run(Sphere, 1);
                float total = 0f;
                foreach (float[] member in de.Members) total += Sphere(member);
                Assert.GreaterOrEqual(total, previous - 1e-5f);
                previous = total;
            }
        }

        [Test]
        public void ProblemChanged_ForgetsTheBest([ValueSource(nameof(All))] int kind)
        {
            Optimizer optimizer = Make(kind, Dimensions, 10, 4);
            optimizer.Run(Sphere, 5);
            optimizer.ProblemChanged();
            Assert.IsNull(optimizer.Best);
            Assert.IsTrue(float.IsNegativeInfinity(optimizer.BestFitness));
            optimizer.Run(x => -Sphere(x), 2);
            Assert.IsNotNull(optimizer.Best, "and goes on with the new problem");
        }

        // ---------------------------------------------------------------- how well each one does

        [Test]
        public void EveryLearner_BeatsRandomSearchOnTheSphere([ValueSource(nameof(Learners))] int kind)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                Optimizer random = Make(0, Dimensions, 20, seed), learner = Make(kind, Dimensions, 20, seed);
                random.Run(Sphere, 100);
                learner.Run(Sphere, 100);
                Assert.Greater(learner.BestFitness, -1e-4f, $"{learner.Name}, seed {seed}: gets close to the centre");
                Assert.Greater(learner.BestFitness, random.BestFitness * 1e-3f, $"{learner.Name}, seed {seed}: far better than random");
            }
        }

        [Test]
        public void CmaEs_LearnsARotatedValleyTheOthersStruggleWith()
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                Func<float[], float> valley = RotatedEllipsoid(4);
                var cma = new CmaEs(Dimensions, 20, seed);
                cma.Run(valley, 150);
                Assert.Greater(cma.BestFitness, -1e-10f, $"seed {seed}");
                foreach (int kind in new[] { 1, 3 })
                {
                    Optimizer other = Make(kind, Dimensions, 20, seed);
                    other.Run(valley, 150);
                    Assert.Greater(cma.BestFitness, other.BestFitness, $"{other.Name}, seed {seed}");
                }
            }
        }

        [Test]
        public void CmaEs_StepSizeShrinksAsItConverges()
        {
            var cma = new CmaEs(Dimensions, 20, 5, initialSigma: 0.3);
            cma.Run(Sphere, 60);
            Assert.Less(cma.Sigma, 0.01);
            cma.ProblemChanged();
            Assert.GreaterOrEqual(cma.Sigma, 0.15, "a new problem opens the cloud again");
        }

        // ---------------------------------------------------------------- the cannon

        [Test]
        public void Cannon_EveryTargetSpotCanBeHit()
        {
            var world = new LaunchWorld3D();
            foreach (NVector2 spot in LaunchWorld3D.TargetSpots)
            {
                world.MoveTarget(spot);
                // A hit found by any search proves the spot can be hit (a full grid of shots takes far longer)
                bool hit = false;
                for (int seed = 1; seed <= 5 && !hit; seed++)
                {
                    var cma = new CmaEs(3, 20, seed, 0.3f);
                    for (int round = 0; round < 300 && !hit; round++)
                    {
                        var scores = new List<float>();
                        foreach (float[] candidate in cma.Ask())
                        {
                            Shot3D shot = world.Fire(candidate);
                            hit |= shot.Hit;
                            scores.Add(LaunchWorld3D.Fitness(shot));
                        }
                        cma.Tell(scores);
                    }
                }
                Assert.IsTrue(hit, $"spot {spot}");
            }
        }

        [Test]
        public void Cannon_FlatShotsHitTheMiddleWall()
        {
            var world = new LaunchWorld3D();
            Shot3D shot = world.Fire(0f, 8f, 34f);
            Assert.IsTrue(shot.Blocked);
            Assert.Less(shot.Points[shot.Points.Count - 1].X, -4f, "it stops at the wall");
            Assert.AreEqual(1f / (1f + 0.3f * shot.Miss), LaunchWorld3D.Fitness(shot), 1e-6f);
        }

        [Test]
        public void Block_StopsASegmentThatJumpsOverIt()
        {
            var roof = new Block(new NVector3(0f, 6f, 0f), new NVector3(4f, 0.15f, 4f), roof: true);
            // Both ends outside, above and below the thin roof: only testing the whole segment catches it
            Assert.IsFalse(roof.Contains(new NVector3(0f, 6.5f, 0f)) || roof.Contains(new NVector3(0.2f, 5.5f, 0f)));
            Assert.IsTrue(roof.Intersects(new NVector3(0f, 6.5f, 0f), new NVector3(0.2f, 5.5f, 0f), out float t));
            Assert.AreEqual((6.5f - 6.15f) / 1f, t, 1e-4f, "it enters through the top face");
            Assert.IsFalse(roof.Intersects(new NVector3(5f, 6.5f, 0f), new NVector3(5.2f, 5.5f, 0f), out _), "beside the roof");
        }

        [Test]
        public void Cannon_NoShotGoesThroughAWallOrTheRoof()
        {
            var world = new LaunchWorld3D();
            const int steps = 24;
            for (int a = 0; a < steps; a++)
            for (int b = 0; b < steps; b++)
            for (int c = 0; c < steps; c++)
            {
                Shot3D shot = world.Fire(new[] { a / (steps - 1f), b / (steps - 1f), c / (steps - 1f) });
                // Every step of the flight, sampled finely, stays out of every block (the last one may end on its face)
                for (int k = 1; k < shot.Points.Count - 1; k++)
                    for (int s = 1; s <= 8; s++)
                    {
                        NVector3 p = NVector3.Lerp(shot.Points[k - 1], shot.Points[k], s / 8f);
                        Assert.IsFalse(world.Blocks.Exists(block => block.Contains(p)), $"shot {a},{b},{c} step {k}");
                    }
            }
        }

        [Test]
        public void Cannon_Obstacles_CanBeChanged()
        {
            var world = new LaunchWorld3D();
            Assert.AreEqual(1 + 4 + 1 + 4, world.Blocks.Count, "high wall, yard walls, roof and its posts");

            world.Roof = false;
            world.Rebuild();
            Assert.AreEqual(1 + 4, world.Blocks.Count);
            Assert.IsFalse(world.Blocks.Exists(b => b.Roof));

            world.YardWalls = false;
            world.WallHeight = 0f;
            world.Rebuild();
            Assert.IsEmpty(world.Blocks, "an open field");

            world.Roof = true;
            world.Rebuild();
            Assert.AreEqual(1 + 4, world.Blocks.Count, "the roof stands on posts from the ground");
            foreach (Block post in world.Blocks.FindAll(b => !b.Roof))
                Assert.AreEqual(0f, post.Centre.Y - post.Half.Y, 1e-4f);
        }

        [Test]
        public void Cannon_FlatShotsPass_WhenTheWallIsLowered()
        {
            var world = new LaunchWorld3D();
            Assert.IsTrue(world.Fire(0f, 8f, 34f).Blocked);
            world.WallHeight = 1f;
            world.Rebuild();
            Shot3D shot = world.Fire(0f, 8f, 34f);
            Assert.Greater(shot.Points[shot.Points.Count - 1].X, -4f, "it flies over the low wall");
        }

        [Test]
        public void Cannon_TheWallStopsShotsWhereverItIsMoved()
        {
            var world = new LaunchWorld3D();
            world.MoveWall(new NVector2(-16f, 0f));
            Shot3D shot = world.Fire(0f, 8f, 34f);
            Assert.IsTrue(shot.Blocked);
            Assert.AreEqual(-16f - LaunchWorld3D.WallThickness, shot.Points[shot.Points.Count - 1].X, 0.8f);

            world.MoveWall(new NVector2(-6f, 25f));
            Assert.IsFalse(world.Fire(0f, 8f, 34f).Blocked, "moved aside, it no longer stands in the way");
        }

        [Test]
        public void Cannon_EveryLearnerHitsTheTarget([ValueSource(nameof(Learners))] int kind)
        {
            var world = new LaunchWorld3D();
            for (int seed = 1; seed <= 3; seed++)
            {
                Optimizer optimizer = Make(kind, 3, 20, seed);
                bool hit = false;
                for (int round = 0; round < 150 && !hit; round++)
                {
                    var scores = new List<float>();
                    foreach (float[] candidate in optimizer.Ask())
                    {
                        Shot3D shot = world.Fire(candidate);
                        hit |= shot.Hit;
                        scores.Add(LaunchWorld3D.Fitness(shot));
                    }
                    optimizer.Tell(scores);
                }
                Assert.IsTrue(hit, $"{optimizer.Name}, seed {seed}");
            }
        }
    }
}
