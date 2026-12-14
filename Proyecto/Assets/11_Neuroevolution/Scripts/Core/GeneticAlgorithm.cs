// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.Neuroevolution
{
    /// <summary>
    ///     Evolves arrays of floats (network genomes). Each generation keeps the best ones unchanged (elitism) and fills
    ///     the rest with children of parents picked by tournament, mixed by uniform crossover and mutated with gaussian noise.
    /// </summary>
    public class GeneticAlgorithm
    {
        public int Elites = 2;
        public int TournamentSize = 3;
        /// <summary> Probability of each gene being mutated </summary>
        public float MutationRate = 0.2f;
        /// <summary> Standard deviation of the noise added to a mutated gene </summary>
        public float MutationStrength = 0.5f;

        readonly Random random;

        public GeneticAlgorithm(int seed)
        {
            random = new Random(seed);
        }

        /// <summary> Random genome with values in [-1, 1] </summary>
        public float[] RandomGenome(int length)
        {
            var genome = new float[length];
            for (int i = 0; i < length; i++) genome[i] = (float)(random.NextDouble() * 2.0 - 1.0);
            return genome;
        }

        /// <summary>
        ///     Next generation of <paramref name="size"/> genomes from <paramref name="population"/>
        ///     scored by <paramref name="fitness"/> (higher is better)
        /// </summary>
        public List<float[]> Evolve(IReadOnlyList<float[]> population, IReadOnlyList<float> fitness, int size)
        {
            var order = new List<int>(population.Count);
            for (int i = 0; i < population.Count; i++) order.Add(i);
            order.Sort((a, b) => fitness[b].CompareTo(fitness[a]));

            var next = new List<float[]>(size);
            for (int i = 0; i < Math.Min(Elites, order.Count) && next.Count < size; i++)
                next.Add((float[])population[order[i]].Clone());

            while (next.Count < size)
            {
                float[] mother = population[Tournament(fitness)];
                float[] father = population[Tournament(fitness)];
                float[] child = Crossover(mother, father);
                Mutate(child);
                next.Add(child);
            }
            return next;
        }

        int Tournament(IReadOnlyList<float> fitness)
        {
            int best = random.Next(fitness.Count);
            for (int i = 1; i < TournamentSize; i++)
            {
                int candidate = random.Next(fitness.Count);
                if (fitness[candidate] > fitness[best]) best = candidate;
            }
            return best;
        }

        public float[] Crossover(float[] a, float[] b)
        {
            var child = new float[a.Length];
            for (int i = 0; i < a.Length; i++) child[i] = random.NextDouble() < 0.5 ? a[i] : b[i];
            return child;
        }

        public void Mutate(float[] genome)
        {
            for (int i = 0; i < genome.Length; i++)
                if (random.NextDouble() < MutationRate)
                    genome[i] += Gaussian() * MutationStrength;
        }

        /// <summary> Standard normal sample (Box-Muller) </summary>
        float Gaussian()
        {
            double u1 = 1.0 - random.NextDouble();
            double u2 = random.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }
    }
}
