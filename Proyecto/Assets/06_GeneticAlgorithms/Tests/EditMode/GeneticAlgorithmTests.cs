// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;

namespace AICookbook.GeneticAlgorithms.Tests
{
    /// <summary> The genetic algorithm on its own (with simple fitness functions) and on the launch problem </summary>
    public class GeneticAlgorithmTests
    {
        /// <summary> Best at genes (0.3, 0.7): 1 there, lower further away </summary>
        static float Peak(float[] genes)
        {
            float dx = genes[0] - 0.3f, dy = genes[1] - 0.7f;
            return 1f - (float)Math.Sqrt(dx * dx + dy * dy);
        }

        [Test]
        public void RandomPopulation_HasTheRequestedSizeAndGenesInRange()
        {
            var ga = new GeneticAlgorithm(30, 3, 1);
            Assert.AreEqual(30, ga.Population.Count);
            foreach (var genome in ga.Population)
            {
                Assert.AreEqual(3, genome.Genes.Length);
                foreach (float gene in genome.Genes) Assert.That(gene, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Evaluate_SortsBestFirstAndRecordsHistory()
        {
            var ga = new GeneticAlgorithm(20, 2, 2);
            ga.Evaluate(Peak);
            for (int i = 1; i < ga.Population.Count; i++)
                Assert.GreaterOrEqual(ga.Population[i - 1].Fitness, ga.Population[i].Fitness);
            Assert.AreEqual(1, ga.BestHistory.Count);
            Assert.AreEqual(ga.Population[0].Fitness, ga.BestHistory[0]);
            Assert.LessOrEqual(ga.MeanHistory[0], ga.BestHistory[0]);
        }

        [Test]
        public void NextGeneration_RequiresEvaluation()
        {
            var ga = new GeneticAlgorithm(10, 2, 3);
            Assert.Throws<InvalidOperationException>(ga.NextGeneration);
        }

        [Test]
        public void Elites_SurviveUnchanged()
        {
            var ga = new GeneticAlgorithm(20, 2, 4) { Elites = 2, MutationRate = 1f };
            ga.Evaluate(Peak);
            var best = (float[])ga.Population[0].Genes.Clone();
            ga.NextGeneration();
            CollectionAssert.AreEqual(best, ga.Population[0].Genes);
            Assert.AreEqual(2, ga.Generation);
        }

        [Test]
        public void PopulationSize_ChangesOnTheNextGeneration()
        {
            var ga = new GeneticAlgorithm(20, 2, 5);
            ga.PopulationSize = 35;
            Assert.AreEqual(20, ga.Population.Count);
            ga.Evaluate(Peak);
            ga.NextGeneration();
            Assert.AreEqual(35, ga.Population.Count);
        }

        [TestCase(SelectionMethod.Tournament)]
        [TestCase(SelectionMethod.Roulette)]
        [TestCase(SelectionMethod.Truncation)]
        public void EverySelection_ClimbsToThePeak(SelectionMethod selection)
        {
            var ga = new GeneticAlgorithm(30, 2, 6) { Selection = selection };
            ga.Evaluate(Peak);
            float first = ga.MeanHistory[0];
            for (int i = 0; i < 40; i++)
            {
                ga.NextGeneration();
                ga.Evaluate(Peak);
            }
            Assert.Greater(ga.BestEver.Fitness, 0.97f);
            Assert.Greater(ga.MeanHistory[ga.MeanHistory.Count - 1], first, "the population as a whole got better");
        }

        [Test]
        public void Selection_PrefersTheFittest()
        {
            var ga = new GeneticAlgorithm(20, 2, 7) { Selection = SelectionMethod.Tournament, TournamentSize = 4 };
            ga.Evaluate(Peak);
            float median = ga.Population[ga.Population.Count / 2].Fitness;
            int above = 0;
            for (int i = 0; i < 500; i++) if (ga.Select().Fitness >= median) above++;
            Assert.Greater(above, 400);
        }

        [Test]
        public void UniformCrossover_OnlyCopiesParentGenes()
        {
            var ga = new GeneticAlgorithm(4, 5, 8) { Crossover = CrossoverMethod.Uniform };
            var a = new Genome(new[] { 0f, 0f, 0f, 0f, 0f });
            var b = new Genome(new[] { 1f, 1f, 1f, 1f, 1f });
            var child = ga.Cross(a, b);
            foreach (float gene in child.Genes) Assert.That(gene == 0f || gene == 1f);
        }

        [Test]
        public void BlendCrossover_StaysNearTheParents()
        {
            var ga = new GeneticAlgorithm(4, 1, 9) { Crossover = CrossoverMethod.Blend, BlendAlpha = 0.5f };
            var a = new Genome(new[] { 0.4f });
            var b = new Genome(new[] { 0.6f });
            for (int i = 0; i < 200; i++)
                Assert.That(ga.Cross(a, b).Genes[0], Is.InRange(0.3f, 0.7f));
        }

        [Test]
        public void Mutation_KeepsGenesInRange()
        {
            var ga = new GeneticAlgorithm(4, 3, 10) { MutationRate = 1f, MutationStrength = 2f };
            var genome = new Genome(new[] { 0.01f, 0.5f, 0.99f });
            for (int i = 0; i < 100; i++)
            {
                ga.Mutate(genome);
                foreach (float gene in genome.Genes) Assert.That(gene, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Diversity_DropsWhenThePopulationConverges()
        {
            var ga = new GeneticAlgorithm(30, 2, 11) { MutationRate = 0.02f };
            float start = ga.Diversity();
            for (int i = 0; i < 30; i++)
            {
                ga.Evaluate(Peak);
                ga.NextGeneration();
            }
            Assert.Less(ga.Diversity(), start * 0.5f);
        }

        [Test]
        public void SameSeed_SameEvolution()
        {
            var a = new GeneticAlgorithm(20, 2, 12);
            var b = new GeneticAlgorithm(20, 2, 12);
            for (int i = 0; i < 5; i++)
            {
                a.Evaluate(Peak); a.NextGeneration();
                b.Evaluate(Peak); b.NextGeneration();
            }
            for (int i = 0; i < 20; i++) CollectionAssert.AreEqual(a.Population[i].Genes, b.Population[i].Genes);
        }

        [Test]
        public void Launch_TheWallStopsFlatShots()
        {
            var world = new LaunchWorld();
            var shot = world.Fire(15f, 25f);
            Assert.IsTrue(shot.HitWall);
            Assert.IsFalse(shot.Hit);
        }

        [Test]
        public void Launch_SomeArcHitsTheTarget()
        {
            var world = new LaunchWorld();
            bool any = false;
            for (int a = 0; a <= 100 && !any; a++)
            for (int s = 0; s <= 100 && !any; s++)
                any = world.Fire(new[] { a / 100f, s / 100f }).Hit;
            Assert.IsTrue(any);
        }

        [Test]
        public void Launch_FitnessIsOneOnTheBullseyeAndLowerAway()
        {
            Assert.AreEqual(1f, LaunchWorld.Fitness(new Shot { Miss = 0f }), 1e-5f);
            Assert.Less(LaunchWorld.Fitness(new Shot { Miss = 5f }), LaunchWorld.Fitness(new Shot { Miss = 1f }));
        }

        [Test]
        public void Launch_TheAlgorithmLearnsToHit()
        {
            var world = new LaunchWorld();
            var ga = new GeneticAlgorithm(30, 2, 1);
            for (int i = 0; i < 40; i++)
            {
                ga.Evaluate(world.Fitness);
                ga.NextGeneration();
            }
            ga.Evaluate(world.Fitness);
            Assert.IsTrue(world.Fire(ga.BestEver.Genes).Hit);
        }
    }
}
