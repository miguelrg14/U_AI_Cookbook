// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AICookbook.Neuroevolution.Tests
{
    public class NeuroevolutionTests
    {
        const float Tolerance = 1e-4f;

        // ---------------------------------------------------------------- network

        [Test]
        public void Network_CountsWeightsAndBiases()
        {
            Assert.AreEqual((6 + 1) * 6 + (6 + 1) * 2, NeuralNetwork.WeightCount(new[] { 6, 6, 2 }));
            Assert.AreEqual(3, NeuralNetwork.WeightCount(new[] { 2, 1 }));
        }

        [Test]
        public void Network_ComputesTanhOfTheWeightedSum()
        {
            // One neuron: tanh(0.5 * 1 + (-1) * 2 + 0.25)
            var network = new NeuralNetwork(new[] { 2, 1 }, new[] { 0.5f, -1f, 0.25f });
            var output = new float[1];
            network.Forward(new[] { 1f, 2f }, output);
            Assert.AreEqual((float)System.Math.Tanh(0.5 - 2.0 + 0.25), output[0], Tolerance);
        }

        [Test]
        public void Network_WeightIndexMatchesTheGenomeLayout()
        {
            var network = new NeuralNetwork(new[] { 3, 2, 1 });
            Assert.AreEqual(0, network.WeightIndex(1, 0, 0));
            Assert.AreEqual(4, network.WeightIndex(1, 1, 0), "each neuron has 3 weights and a bias");
            Assert.AreEqual(8, network.WeightIndex(2, 0, 0), "the second layer starts after 2 x 4 values");
        }

        [Test]
        public void Network_OutputsStayBetweenMinusOneAndOne()
        {
            var genetics = new GeneticAlgorithm(1);
            var layers = new[] { 6, 6, 2 };
            var network = new NeuralNetwork(layers, genetics.RandomGenome(NeuralNetwork.WeightCount(layers)));
            var output = new float[2];
            network.Forward(new[] { 100f, -50f, 3f, 0f, 1f, 9f }, output);
            foreach (float o in output) Assert.That(o, Is.InRange(-1f, 1f));
        }

        // ---------------------------------------------------------------- genetic algorithm

        [Test]
        public void Evolve_KeepsTheSizeAndTheElites()
        {
            var genetics = new GeneticAlgorithm(2) { Elites = 2 };
            var population = new List<float[]>();
            var fitness = new List<float>();
            for (int i = 0; i < 10; i++)
            {
                population.Add(genetics.RandomGenome(5));
                fitness.Add(i);
            }
            var next = genetics.Evolve(population, fitness, 12);
            Assert.AreEqual(12, next.Count);
            CollectionAssert.AreEqual(population[9], next[0], "the best one passes unchanged");
            CollectionAssert.AreEqual(population[8], next[1]);
            Assert.AreNotSame(population[9], next[0], "as a copy");
        }

        [Test]
        public void Mutation_ChangesAboutTheExpectedShareOfGenes()
        {
            var genetics = new GeneticAlgorithm(3) { MutationRate = 0.2f, MutationStrength = 0.5f };
            var genome = new float[5000];
            genetics.Mutate(genome);
            int changed = 0;
            foreach (float g in genome) if (g != 0f) changed++;
            Assert.That(changed / 5000f, Is.InRange(0.17f, 0.23f));
        }

        [Test]
        public void Evolution_ImprovesAToyProblem()
        {
            // Fitness: closeness of every gene to 0.7
            var genetics = new GeneticAlgorithm(4);
            var population = new List<float[]>();
            for (int i = 0; i < 30; i++) population.Add(genetics.RandomGenome(8));

            float Fitness(float[] g)
            {
                float error = 0f;
                foreach (float v in g) error += (v - 0.7f) * (v - 0.7f);
                return -error;
            }

            float Best(List<float[]> p)
            {
                float best = float.NegativeInfinity;
                foreach (var g in p) best = Mathf.Max(best, Fitness(g));
                return best;
            }

            float before = Best(population);
            for (int generation = 0; generation < 60; generation++)
            {
                var fitness = population.ConvertAll(Fitness);
                population = genetics.Evolve(population, fitness, 30);
            }
            Assert.Greater(Best(population), before);
            Assert.Greater(Best(population), -0.05f, "close to the optimum");
        }

        // ---------------------------------------------------------------- track

        [Test]
        public void Track_IsAClosedLoopTheCarsCanFollow()
        {
            var track = new Track(1);
            for (int i = 0; i < track.Count; i++)
            {
                Assert.IsTrue(track.OnTrack(track.Point(i), i), $"centre point {i}");
                Assert.Less(Vector2.Distance(track.Point(i), track.Point(i + 1)), 1.5f, "points close enough");
            }
            Assert.IsFalse(track.OnTrack(new Vector2(100f, 100f), 0));
        }

        [Test]
        public void Raycast_Sideways_HitsTheEdgeAtHalfTheWidth()
        {
            var track = new Track(1);
            for (int i = 0; i < track.Count; i += 20)
            {
                Vector2 tangent = (track.Point(i + 1) - track.Point(i - 1)).normalized;
                Vector2 normal = new Vector2(-tangent.y, tangent.x);
                float distance = track.Raycast(track.Point(i), normal, 8f, i);
                Assert.AreEqual(track.Width * 0.5f, distance, 0.2f, $"point {i}");
            }
        }

        [Test]
        public void Progress_GrowsAlongTheTrackAndAcrossTheFinishLine()
        {
            var track = new Track(1);
            float along = track.Locate(track.Point(0), 0).along;
            float progress = 0f;
            int hint = 0;
            for (int i = 1; i <= track.Count + 10; i++) // more than a full lap
            {
                var located = track.Locate(track.Point(i), hint);
                float delta = track.Delta(along, located.along);
                Assert.Greater(delta, 0f, $"step {i}");
                progress += delta;
                along = located.along;
                hint = located.segment;
            }
            Assert.Greater(progress, track.Length);
        }

        // ---------------------------------------------------------------- the race

        [Test]
        public void Race_RandomCarsCrashAndTheGenerationEnds()
        {
            var race = new Race(5);
            for (int i = 0; i < 30 * 30 && race.Generation == 1; i++) race.Step(1f / 30f);
            Assert.AreEqual(2, race.Generation);
            Assert.AreEqual(1, race.BestHistory.Count);
            Assert.AreEqual(race.Settings.Population, race.Cars.Count);
        }

        [Test]
        public void Race_EvolutionDrivesFurther()
        {
            var race = new Race(6, settings: new RaceSettings { MaxGenerationTime = 15f });
            while (race.Generation <= 12) race.Step(1f / 30f);

            float first = race.BestHistory[0];
            float best = Mathf.Max(race.BestHistory.ToArray());
            Assert.Greater(best, first * 1.5f + 1f, $"first generation {first:F1}, best {best:F1}");
        }
    }
}
