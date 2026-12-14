// Miguel Rodríguez Gallego
using System.Linq;
using NUnit.Framework;

namespace AICookbook.ReinforcementLearning.Tests
{
    /// <summary> Expected SARSA and Double Q-Learning: their updates, and what they learn on the demo maps </summary>
    public class VariantTests
    {
        static T Create<T>(GridMap map, int seed, out GridWorld world) where T : TabularLearner
        {
            world = map.CreateWorld();
            var learner = (T)System.Activator.CreateInstance(typeof(T), world, seed);
            learner.Alpha = map.Alpha;
            learner.Gamma = map.Gamma;
            learner.Epsilon = map.Epsilon;
            return learner;
        }

        static void Train(TabularLearner learner, int episodes)
        {
            for (int i = 0; i < episodes; i++) learner.RunEpisode();
        }

        // ---------------------------------------------------------------- Expected SARSA

        [Test]
        public void ExpectedValue_IsTheAverageUnderTheEpsilonGreedyPolicy()
        {
            var learner = Create<ExpectedSarsa>(GridMaps.Maze, 1, out GridWorld world);
            Train(learner, 50);

            foreach (GridPos p in new[] { new GridPos(1, 1), new GridPos(5, 3), new GridPos(7, 5) })
            {
                var possible = Enumerable.Range(0, GridWorld.ActionCount).Where(a => world.CanMove(p, a)).ToList();
                float max = possible.Max(a => learner.Q(p, a));
                var best = possible.Where(a => learner.Q(p, a) == max).ToList();
                float expected = learner.Epsilon * possible.Average(a => learner.Q(p, a)) + (1f - learner.Epsilon) * best.Average(a => learner.Q(p, a));
                Assert.AreEqual(expected, learner.ExpectedValue(p), 1e-4f, p.ToString());
            }

            // No exploration: the value of the best action. Only exploration: the plain average
            var cell = new GridPos(5, 3);
            learner.Epsilon = 0f;
            Assert.AreEqual(learner.MaxQ(cell), learner.ExpectedValue(cell), 1e-4f);
            learner.Epsilon = 1f;
            var moves = Enumerable.Range(0, GridWorld.ActionCount).Where(a => world.CanMove(cell, a));
            Assert.AreEqual(moves.Average(a => learner.Q(cell, a)), learner.ExpectedValue(cell), 1e-4f);
        }

        [Test]
        public void ExpectedSarsa_FindsTheShortestWayOutOfTheMaze([Values(0, 1, 2, 3, 4)] int seed)
        {
            var learner = Create<ExpectedSarsa>(GridMaps.Maze, seed, out GridWorld world);
            Train(learner, 300);
            Assert.IsTrue(learner.GreedyPathReachesGoal(out int length));
            Assert.AreEqual(world.ShortestPathLength(), length);
        }

        [Test]
        public void ExpectedSarsa_KeepsAwayFromTheCliff_AndCollectsMoreThanQLearning([Values(0, 1, 2, 3, 4)] int seed)
        {
            var expected = Create<ExpectedSarsa>(GridMaps.Cliff, seed, out GridWorld world);
            var q = Create<QLearning>(GridMaps.Cliff, seed, out _);
            Train(expected, 500);
            Train(q, 500);

            Assert.IsTrue(expected.GreedyPathReachesGoal(out int length));
            Assert.Greater(length, world.ShortestPathLength(), "the path along the edge is the shortest; it takes a longer, safer one");
            Assert.Greater(expected.RewardPerEpisode.Skip(400).Average(), q.RewardPerEpisode.Skip(400).Average(),
                "while exploring, Q-Learning keeps falling off the edge it walks along");
        }

        // ---------------------------------------------------------------- Double Q-Learning

        [Test]
        public void DoubleQ_ActsOnTheAverageOfItsTwoTables()
        {
            var learner = Create<DoubleQLearning>(GridMaps.Practice, 2, out GridWorld world);
            Train(learner, 30);

            bool tablesDiffer = false;
            for (int row = 0; row < world.Rows; row++)
            {
                for (int column = 0; column < world.Columns; column++)
                {
                    var p = new GridPos(row, column);
                    for (int a = 0; a < GridWorld.ActionCount; a++)
                    {
                        Assert.AreEqual(0.5f * (learner.QA(p, a) + learner.QB(p, a)), learner.Q(p, a), 1e-4f, $"{p} {a}");
                        if (learner.QA(p, a) != learner.QB(p, a)) tablesDiffer = true;
                    }
                }
            }
            Assert.IsTrue(tablesDiffer, "each update goes to only one of the tables");
        }

        [Test]
        public void DoubleQ_FindsTheShortestWayOutOfTheMaze([Values(0, 1, 2, 3, 4)] int seed)
        {
            var learner = Create<DoubleQLearning>(GridMaps.Maze, seed, out GridWorld world);
            Train(learner, 500);
            Assert.IsTrue(learner.GreedyPathReachesGoal(out int length));
            Assert.AreEqual(world.ShortestPathLength(), length);
        }

        [Test]
        public void DoubleQ_ClearCell_ForgetsBothTables()
        {
            var learner = Create<DoubleQLearning>(GridMaps.Practice, 3, out _);
            Train(learner, 30);
            var start = GridMaps.Practice.CreateWorld().Start;
            learner.ClearCell(start);
            for (int a = 0; a < GridWorld.ActionCount; a++)
            {
                Assert.AreEqual(0f, learner.Q(start, a));
                Assert.AreEqual(0f, learner.QA(start, a));
                Assert.AreEqual(0f, learner.QB(start, a));
            }
        }
    }
}
