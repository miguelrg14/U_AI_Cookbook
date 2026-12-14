// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.GeneticAlgorithms
{
    public enum SelectionMethod { Tournament, Roulette, Truncation }
    public enum CrossoverMethod { Blend, Uniform, None }

    /// <summary> One individual: genes in 0..1 and the fitness its last evaluation gave it </summary>
    public class Genome
    {
        public readonly float[] Genes;
        public float Fitness;

        public Genome(float[] genes) { Genes = genes; }
        public Genome Clone() => new Genome((float[])Genes.Clone()) { Fitness = Fitness };
    }

    /// <summary>
    ///     A real-coded genetic algorithm. Each generation: evaluate everyone, keep the best few unchanged (elitism),
    ///     then fill the rest of the next population with children of selected parents (selection, crossover,
    ///     mutation). Knows nothing about the problem: fitness comes from a function of the genes.
    /// </summary>
    public class GeneticAlgorithm
    {
        public int GeneCount { get; }
        public List<Genome> Population { get; private set; }
        /// <summary> 1 for the random starting population </summary>
        public int Generation { get; private set; } = 1;

        public SelectionMethod Selection = SelectionMethod.Tournament;
        public int TournamentSize = 3;
        /// <summary> Truncation picks parents among this share of the best </summary>
        public float TruncationShare = 0.3f;

        public CrossoverMethod Crossover = CrossoverMethod.Blend;
        /// <summary> BLX-α: a child gene is random in [min - α·d, max + α·d], d = distance between the parents' genes </summary>
        public float BlendAlpha = 0.3f;

        /// <summary> Chance of each gene of a child to mutate </summary>
        public float MutationRate = 0.15f;
        /// <summary> Standard deviation of the gaussian noise a mutation adds, in gene units (0..1) </summary>
        public float MutationStrength = 0.08f;

        /// <summary> Best individuals copied unchanged into the next generation </summary>
        public int Elites = 2;

        /// <summary> Size of the next generation (the current one keeps its size) </summary>
        public int PopulationSize;

        public readonly List<float> BestHistory = new List<float>();
        public readonly List<float> MeanHistory = new List<float>();
        public readonly List<float> DiversityHistory = new List<float>();

        /// <summary> Best individual ever evaluated </summary>
        public Genome BestEver { get; private set; }
        public bool Evaluated { get; private set; }

        readonly Random rng;

        public GeneticAlgorithm(int populationSize, int geneCount, int seed)
        {
            GeneCount = geneCount;
            PopulationSize = populationSize;
            rng = new Random(seed);
            Population = new List<Genome>(populationSize);
            for (int i = 0; i < populationSize; i++)
            {
                var genes = new float[geneCount];
                for (int g = 0; g < geneCount; g++) genes[g] = (float)rng.NextDouble();
                Population.Add(new Genome(genes));
            }
        }

        /// <summary> Scores the current population, sorts it best first and records the statistics </summary>
        public void Evaluate(Func<float[], float> fitness)
        {
            float sum = 0f;
            foreach (var genome in Population)
            {
                genome.Fitness = fitness(genome.Genes);
                sum += genome.Fitness;
            }
            Population.Sort((a, b) => b.Fitness.CompareTo(a.Fitness));

            BestHistory.Add(Population[0].Fitness);
            MeanHistory.Add(sum / Population.Count);
            DiversityHistory.Add(Diversity());
            if (BestEver == null || Population[0].Fitness > BestEver.Fitness) BestEver = Population[0].Clone();
            Evaluated = true;
        }

        /// <summary> Replaces the population with the next generation. Call after <see cref="Evaluate"/> </summary>
        public void NextGeneration()
        {
            if (!Evaluated) throw new InvalidOperationException("Evaluate the population before breeding it");

            int size = Math.Max(2, PopulationSize);
            var next = new List<Genome>(size);
            for (int i = 0; i < Math.Min(Elites, Math.Min(size, Population.Count)); i++)
                next.Add(Population[i].Clone());

            while (next.Count < size)
            {
                Genome a = Select(), b = Select();
                var child = Cross(a, b);
                Mutate(child);
                next.Add(child);
            }

            Population = next;
            Generation++;
            Evaluated = false;
        }

        /// <summary> Average standard deviation of the genes: near 0 when everyone looks alike </summary>
        public float Diversity()
        {
            float total = 0f;
            for (int g = 0; g < GeneCount; g++)
            {
                float mean = 0f;
                foreach (var genome in Population) mean += genome.Genes[g];
                mean /= Population.Count;
                float variance = 0f;
                foreach (var genome in Population) variance += (genome.Genes[g] - mean) * (genome.Genes[g] - mean);
                total += (float)Math.Sqrt(variance / Population.Count);
            }
            return total / GeneCount;
        }

        internal Genome Select()
        {
            switch (Selection)
            {
                case SelectionMethod.Roulette:
                {
                    // Chance proportional to fitness above the worst, so it also works with negative scores
                    float min = Population[Population.Count - 1].Fitness, total = 0f;
                    foreach (var genome in Population) total += genome.Fitness - min;
                    if (total <= 0f) return Population[rng.Next(Population.Count)];
                    float r = (float)rng.NextDouble() * total;
                    foreach (var genome in Population)
                    {
                        r -= genome.Fitness - min;
                        if (r <= 0f) return genome;
                    }
                    return Population[0];
                }
                case SelectionMethod.Truncation:
                {
                    int top = Math.Max(1, (int)Math.Round(Population.Count * TruncationShare));
                    return Population[rng.Next(top)];
                }
                default:
                {
                    Genome best = null;
                    for (int i = 0; i < Math.Max(1, TournamentSize); i++)
                    {
                        var contender = Population[rng.Next(Population.Count)];
                        if (best == null || contender.Fitness > best.Fitness) best = contender;
                    }
                    return best;
                }
            }
        }

        internal Genome Cross(Genome a, Genome b)
        {
            var genes = new float[GeneCount];
            for (int g = 0; g < GeneCount; g++)
            {
                float x = a.Genes[g], y = b.Genes[g];
                genes[g] = Crossover switch
                {
                    CrossoverMethod.Uniform => rng.NextDouble() < 0.5 ? x : y,
                    CrossoverMethod.Blend => Blend(x, y),
                    _ => x,
                };
            }
            return new Genome(genes);
        }

        float Blend(float x, float y)
        {
            float min = Math.Min(x, y), max = Math.Max(x, y), d = max - min;
            float low = min - BlendAlpha * d, high = max + BlendAlpha * d;
            return Clamp01(low + (float)rng.NextDouble() * (high - low));
        }

        internal void Mutate(Genome genome)
        {
            for (int g = 0; g < GeneCount; g++)
                if (rng.NextDouble() < MutationRate)
                    genome.Genes[g] = Clamp01(genome.Genes[g] + Gaussian() * MutationStrength);
        }

        /// <summary> Standard normal sample (Box-Muller) </summary>
        float Gaussian()
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
