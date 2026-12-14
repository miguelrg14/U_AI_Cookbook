// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.GeneticAlgorithms
{
    /// <summary>
    ///     A black-box optimizer that works in rounds (ask / tell): it proposes a batch of candidates, someone scores them,
    ///     and it uses the scores to propose the next batch. Candidates are vectors with every value in 0..1; a higher
    ///     score is better. The optimizers never see the problem, only the scores.
    /// </summary>
    public abstract class Optimizer
    {
        public abstract string Name { get; }
        public int Dimensions { get; }
        public int PopulationSize { get; }

        /// <summary> Rounds told so far </summary>
        public int Generation { get; private set; }
        /// <summary> Candidates scored so far </summary>
        public int Evaluations { get; private set; }

        public float[] Best { get; private set; }
        public float BestFitness { get; private set; } = float.NegativeInfinity;

        /// <summary> Best score after each round, and the evaluations spent by then </summary>
        public readonly List<float> BestHistory = new List<float>();
        public readonly List<int> EvaluationHistory = new List<int>();

        protected readonly Random Rng;

        protected Optimizer(int dimensions, int populationSize, int seed)
        {
            Dimensions = dimensions;
            PopulationSize = Math.Max(4, populationSize);
            Rng = new Random(seed);
        }

        /// <summary> Candidates to score this round. Call <see cref="Tell"/> with their scores, in the same order. </summary>
        public abstract IReadOnlyList<float[]> Ask();

        /// <summary> Scores of the candidates of the last <see cref="Ask"/> </summary>
        public void Tell(IReadOnlyList<float> fitness)
        {
            IReadOnlyList<float[]> asked = Current;
            if (asked == null || fitness.Count != asked.Count) throw new ArgumentException("one score per candidate asked");
            for (int i = 0; i < fitness.Count; i++)
            {
                if (fitness[i] > BestFitness)
                {
                    BestFitness = fitness[i];
                    Best = (float[])asked[i].Clone();
                }
            }
            Evaluations += fitness.Count;
            Generation++;
            Update(fitness);
            BestHistory.Add(BestFitness);
            EvaluationHistory.Add(Evaluations);
        }

        /// <summary> Runs <paramref name="rounds"/> rounds on <paramref name="fitness"/> </summary>
        public void Run(Func<float[], float> fitness, int rounds)
        {
            var scores = new List<float>();
            for (int r = 0; r < rounds; r++)
            {
                scores.Clear();
                foreach (float[] candidate in Ask()) scores.Add(fitness(candidate));
                Tell(scores);
            }
        }

        /// <summary>
        ///     The problem changed (the target moved, the wind changed): old scores mean nothing now. The best so far is
        ///     forgotten and each optimizer drops what it remembered about old scores, but keeps where it is searching.
        /// </summary>
        public virtual void ProblemChanged()
        {
            Best = null;
            BestFitness = float.NegativeInfinity;
        }

        /// <summary> The candidates of the last <see cref="Ask"/> </summary>
        protected abstract IReadOnlyList<float[]> Current { get; }

        /// <summary> Learns from the scores of the last batch </summary>
        protected abstract void Update(IReadOnlyList<float> fitness);

        /// <summary> Average spread of the candidates along each dimension: near 0 when they all look alike </summary>
        public float Spread()
        {
            IReadOnlyList<float[]> points = Current ?? Ask();
            float total = 0f;
            for (int d = 0; d < Dimensions; d++)
            {
                float mean = 0f;
                foreach (float[] p in points) mean += p[d];
                mean /= points.Count;
                float variance = 0f;
                foreach (float[] p in points) variance += (p[d] - mean) * (p[d] - mean);
                total += (float)Math.Sqrt(variance / points.Count);
            }
            return total / Dimensions;
        }

        protected float[] RandomPoint()
        {
            var point = new float[Dimensions];
            for (int d = 0; d < Dimensions; d++) point[d] = (float)Rng.NextDouble();
            return point;
        }

        /// <summary> Standard normal sample (Box-Muller) </summary>
        protected double Gaussian()
        {
            double u1 = 1.0 - Rng.NextDouble(), u2 = Rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        protected static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary> The baseline: every round, new candidates picked at random. Learns nothing. </summary>
    public class RandomSearch : Optimizer
    {
        List<float[]> batch;

        public RandomSearch(int dimensions, int populationSize, int seed) : base(dimensions, populationSize, seed) { }

        public override string Name => "Random search";
        protected override IReadOnlyList<float[]> Current => batch;

        public override IReadOnlyList<float[]> Ask()
        {
            if (batch != null) return batch;
            batch = new List<float[]>(PopulationSize);
            for (int i = 0; i < PopulationSize; i++) batch.Add(RandomPoint());
            return batch;
        }

        protected override void Update(IReadOnlyList<float> fitness) => batch = null;
    }

    /// <summary> The <see cref="GeneticAlgorithm"/> of the 2D demo behind the ask / tell interface </summary>
    public class GeneticOptimizer : Optimizer
    {
        public readonly GeneticAlgorithm Algorithm;
        List<float[]> batch;

        public GeneticOptimizer(int dimensions, int populationSize, int seed) : base(dimensions, populationSize, seed)
        {
            Algorithm = new GeneticAlgorithm(PopulationSize, dimensions, seed);
        }

        public override string Name => "Genetic algorithm";
        protected override IReadOnlyList<float[]> Current => batch;

        public override IReadOnlyList<float[]> Ask()
        {
            if (batch != null) return batch;
            batch = new List<float[]>(Algorithm.Population.Count);
            foreach (Genome genome in Algorithm.Population) batch.Add(genome.Genes);
            return batch;
        }

        protected override void Update(IReadOnlyList<float> fitness)
        {
            // Evaluate goes through the population in the order it was asked, then sorts it
            int next = 0;
            Algorithm.Evaluate(_ => fitness[next++]);
            Algorithm.NextGeneration();
            batch = null;
        }
    }

    /// <summary>
    ///     Differential evolution (DE/rand/1/bin, Storn and Price). Each member gets a challenger: a random member plus
    ///     <see cref="F"/> times the difference between two others, with each value then taken from the challenger with
    ///     chance <see cref="CrossoverRate"/>. The challenger replaces the member only if it scores at least as well.
    ///     The differences between members set the step size, so steps shrink by themselves as the population closes in.
    /// </summary>
    public class DifferentialEvolution : Optimizer
    {
        /// <summary> Scale of the difference vector </summary>
        public float F = 0.6f;
        /// <summary> Chance of each value of the challenger to come from the mutant </summary>
        public float CrossoverRate = 0.9f;

        readonly List<float[]> members = new List<float[]>();
        readonly float[] memberFitness;
        List<float[]> trials;
        bool scored;

        public DifferentialEvolution(int dimensions, int populationSize, int seed) : base(dimensions, populationSize, seed)
        {
            for (int i = 0; i < PopulationSize; i++) members.Add(RandomPoint());
            memberFitness = new float[PopulationSize];
        }

        public override string Name => "Differential evolution";
        public IReadOnlyList<float[]> Members => members;
        protected override IReadOnlyList<float[]> Current => trials;

        public override IReadOnlyList<float[]> Ask()
        {
            if (trials != null) return trials;
            if (!scored)
            {
                // First round (or after the problem changed): score the members themselves
                trials = new List<float[]>(members.Count);
                foreach (float[] m in members) trials.Add((float[])m.Clone());
                return trials;
            }

            trials = new List<float[]>(members.Count);
            for (int i = 0; i < members.Count; i++)
            {
                int a, b, c;
                do a = Rng.Next(members.Count); while (a == i);
                do b = Rng.Next(members.Count); while (b == i || b == a);
                do c = Rng.Next(members.Count); while (c == i || c == a || c == b);

                var trial = new float[Dimensions];
                int forced = Rng.Next(Dimensions); // at least one value always comes from the mutant
                for (int d = 0; d < Dimensions; d++)
                {
                    float mutant = members[a][d] + F * (members[b][d] - members[c][d]);
                    trial[d] = d == forced || Rng.NextDouble() < CrossoverRate ? Clamp01(mutant) : members[i][d];
                }
                trials.Add(trial);
            }
            return trials;
        }

        protected override void Update(IReadOnlyList<float> fitness)
        {
            for (int i = 0; i < members.Count; i++)
            {
                if (!scored || fitness[i] >= memberFitness[i])
                {
                    members[i] = trials[i];
                    memberFitness[i] = fitness[i];
                }
            }
            scored = true;
            trials = null;
        }

        public override void ProblemChanged()
        {
            base.ProblemChanged();
            scored = false;
            trials = null;
        }
    }

    /// <summary>
    ///     Particle swarm optimization (Kennedy and Eberhart). Each particle flies with a velocity pulled towards the
    ///     best point it has found itself and the best point the whole swarm has found, and slowed by
    ///     <see cref="Inertia"/>. The swarm converges where those pulls agree.
    /// </summary>
    public class ParticleSwarm : Optimizer
    {
        public float Inertia = 0.72f;
        /// <summary> Pull towards the particle's own best </summary>
        public float Cognitive = 1.49f;
        /// <summary> Pull towards the swarm's best </summary>
        public float Social = 1.49f;
        public float MaxVelocity = 0.2f;

        readonly List<float[]> positions = new List<float[]>();
        readonly float[][] velocities;
        readonly float[][] personalBest;
        readonly float[] personalFitness;
        float[] swarmBest;
        float swarmFitness = float.NegativeInfinity;
        bool asked;

        public ParticleSwarm(int dimensions, int populationSize, int seed) : base(dimensions, populationSize, seed)
        {
            velocities = new float[PopulationSize][];
            personalBest = new float[PopulationSize][];
            personalFitness = new float[PopulationSize];
            for (int i = 0; i < PopulationSize; i++)
            {
                positions.Add(RandomPoint());
                velocities[i] = new float[dimensions];
                for (int d = 0; d < dimensions; d++) velocities[i][d] = ((float)Rng.NextDouble() - 0.5f) * MaxVelocity;
                personalBest[i] = (float[])positions[i].Clone();
                personalFitness[i] = float.NegativeInfinity;
            }
        }

        public override string Name => "Particle swarm";
        public IReadOnlyList<float[]> Velocities => velocities;
        protected override IReadOnlyList<float[]> Current => asked ? positions : null;

        public override IReadOnlyList<float[]> Ask()
        {
            asked = true;
            return positions;
        }

        protected override void Update(IReadOnlyList<float> fitness)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                if (fitness[i] > personalFitness[i])
                {
                    personalFitness[i] = fitness[i];
                    personalBest[i] = (float[])positions[i].Clone();
                }
                if (fitness[i] > swarmFitness)
                {
                    swarmFitness = fitness[i];
                    swarmBest = (float[])positions[i].Clone();
                }
            }

            for (int i = 0; i < positions.Count; i++)
            {
                float[] x = positions[i], v = velocities[i];
                for (int d = 0; d < Dimensions; d++)
                {
                    float r1 = (float)Rng.NextDouble(), r2 = (float)Rng.NextDouble();
                    v[d] = Inertia * v[d] + Cognitive * r1 * (personalBest[i][d] - x[d]) + Social * r2 * (swarmBest[d] - x[d]);
                    v[d] = Math.Max(-MaxVelocity, Math.Min(MaxVelocity, v[d]));
                    x[d] += v[d];
                    // Bounce off the edges of the search space
                    if (x[d] < 0f) { x[d] = -x[d]; v[d] = -v[d] * 0.5f; }
                    if (x[d] > 1f) { x[d] = 2f - x[d]; v[d] = -v[d] * 0.5f; }
                    x[d] = Clamp01(x[d]);
                }
            }
            asked = false;
        }

        public override void ProblemChanged()
        {
            base.ProblemChanged();
            swarmFitness = float.NegativeInfinity;
            for (int i = 0; i < personalFitness.Length; i++)
            {
                personalFitness[i] = float.NegativeInfinity;
                personalBest[i] = (float[])positions[i].Clone();
            }
        }
    }
}
