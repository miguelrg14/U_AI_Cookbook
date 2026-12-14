// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.GeneticAlgorithms
{
    /// <summary>
    ///     CMA-ES, the covariance matrix adaptation evolution strategy (Hansen and Ostermeier), with the default settings
    ///     of Hansen's tutorial. Candidates are drawn from a normal distribution: a mean, a step size σ and a covariance
    ///     matrix C that sets the shape of the cloud. Each round the mean moves to a weighted average of the best half,
    ///     C stretches along the directions that worked, and σ grows when consecutive steps agree and shrinks when they
    ///     cancel out. It learns the shape of the problem, so it needs far fewer evaluations than the others to home in.
    /// </summary>
    public class CmaEs : Optimizer
    {
        readonly int n;
        readonly int mu;
        readonly double[] weights;
        readonly double muEff, cc, cs, c1, cMu, damps, chiN;

        readonly double[] mean;
        double sigma;
        readonly double[,] c;
        readonly double[,] b;     // eigenvectors of C, one per column
        readonly double[] d;      // square roots of the eigenvalues of C
        readonly double[] pathC, pathSigma;

        double[][] raw;           // samples before they are clamped into 0..1
        List<float[]> batch;

        /// <summary> Step size: about how far from the mean the candidates are drawn </summary>
        public double Sigma => sigma;
        public IReadOnlyList<double> Mean => mean;

        /// <summary> Spread of the cloud along each axis of its ellipse (σ times the square roots of C's eigenvalues) </summary>
        public double[] AxisLengths()
        {
            var lengths = new double[n];
            for (int i = 0; i < n; i++) lengths[i] = sigma * d[i];
            return lengths;
        }

        /// <summary> Axis <paramref name="axis"/> of the cloud's ellipse, as a unit vector </summary>
        public double[] Axis(int axis)
        {
            var v = new double[n];
            for (int i = 0; i < n; i++) v[i] = b[i, axis];
            return v;
        }

        public CmaEs(int dimensions, int populationSize, int seed, double initialSigma = 0.3) : base(dimensions, populationSize, seed)
        {
            n = dimensions;
            int lambda = PopulationSize;
            mu = lambda / 2;

            weights = new double[mu];
            double sum = 0.0;
            for (int i = 0; i < mu; i++)
            {
                weights[i] = Math.Log(mu + 0.5) - Math.Log(i + 1);
                sum += weights[i];
            }
            double squares = 0.0;
            for (int i = 0; i < mu; i++)
            {
                weights[i] /= sum;
                squares += weights[i] * weights[i];
            }
            muEff = 1.0 / squares;

            cc = (4.0 + muEff / n) / (n + 4.0 + 2.0 * muEff / n);
            cs = (muEff + 2.0) / (n + muEff + 5.0);
            c1 = 2.0 / ((n + 1.3) * (n + 1.3) + muEff);
            cMu = Math.Min(1.0 - c1, 2.0 * (muEff - 2.0 + 1.0 / muEff) / ((n + 2.0) * (n + 2.0) + muEff));
            damps = 1.0 + 2.0 * Math.Max(0.0, Math.Sqrt((muEff - 1.0) / (n + 1.0)) - 1.0) + cs;
            chiN = Math.Sqrt(n) * (1.0 - 1.0 / (4.0 * n) + 1.0 / (21.0 * n * n));

            mean = new double[n];
            for (int i = 0; i < n; i++) mean[i] = 0.2 + 0.6 * Rng.NextDouble();
            sigma = initialSigma;
            c = new double[n, n];
            b = new double[n, n];
            d = new double[n];
            for (int i = 0; i < n; i++)
            {
                c[i, i] = 1.0;
                b[i, i] = 1.0;
                d[i] = 1.0;
            }
            pathC = new double[n];
            pathSigma = new double[n];
        }

        public override string Name => "CMA-ES";
        protected override IReadOnlyList<float[]> Current => batch;

        public override IReadOnlyList<float[]> Ask()
        {
            if (batch != null) return batch;
            raw = new double[PopulationSize][];
            batch = new List<float[]>(PopulationSize);
            var z = new double[n];
            for (int k = 0; k < PopulationSize; k++)
            {
                for (int i = 0; i < n; i++) z[i] = d[i] * Gaussian();
                var x = new double[n];
                var clamped = new float[n];
                for (int i = 0; i < n; i++)
                {
                    double y = 0.0;
                    for (int j = 0; j < n; j++) y += b[i, j] * z[j];
                    x[i] = mean[i] + sigma * y;
                    clamped[i] = Clamp01((float)x[i]);
                }
                raw[k] = x;
                batch.Add(clamped);
            }
            return batch;
        }

        protected override void Update(IReadOnlyList<float> fitness)
        {
            // Samples outside 0..1 were scored where they were clamped to; a penalty for the distance keeps the mean inside
            var order = new int[PopulationSize];
            var penalised = new double[PopulationSize];
            for (int k = 0; k < PopulationSize; k++)
            {
                order[k] = k;
                double outside = 0.0;
                for (int i = 0; i < n; i++)
                {
                    double over = raw[k][i] - Math.Min(1.0, Math.Max(0.0, raw[k][i]));
                    outside += over * over;
                }
                penalised[k] = fitness[k] - outside;
            }
            Array.Sort(order, (x, y) => penalised[y].CompareTo(penalised[x]));

            var old = (double[])mean.Clone();
            for (int i = 0; i < n; i++)
            {
                mean[i] = 0.0;
                for (int k = 0; k < mu; k++) mean[i] += weights[k] * raw[order[k]][i];
            }

            // Step of the mean in units of σ, and the same step "whitened" by C^(-1/2) for the step-size path
            var step = new double[n];
            for (int i = 0; i < n; i++) step[i] = (mean[i] - old[i]) / sigma;
            var whitened = new double[n];
            for (int i = 0; i < n; i++)
            {
                double value = 0.0;
                for (int j = 0; j < n; j++)
                {
                    double bt = 0.0;
                    for (int k = 0; k < n; k++) bt += b[k, j] * step[k];
                    value += b[i, j] * bt / d[j];
                }
                whitened[i] = value;
            }

            double sigmaFactor = Math.Sqrt(cs * (2.0 - cs) * muEff);
            double norm = 0.0;
            for (int i = 0; i < n; i++)
            {
                pathSigma[i] = (1.0 - cs) * pathSigma[i] + sigmaFactor * whitened[i];
                norm += pathSigma[i] * pathSigma[i];
            }
            norm = Math.Sqrt(norm);

            bool stalled = norm / Math.Sqrt(1.0 - Math.Pow(1.0 - cs, 2.0 * Generation)) / chiN >= 1.4 + 2.0 / (n + 1.0);
            double h = stalled ? 0.0 : 1.0;
            double cFactor = Math.Sqrt(cc * (2.0 - cc) * muEff);
            for (int i = 0; i < n; i++) pathC[i] = (1.0 - cc) * pathC[i] + h * cFactor * step[i];

            // Covariance: keep part of the old shape, add the evolution path (rank one) and the best steps (rank μ)
            double keep = 1.0 - c1 - cMu;
            double correction = (1.0 - h) * cc * (2.0 - cc);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j <= i; j++)
                {
                    double rankMu = 0.0;
                    for (int k = 0; k < mu; k++)
                    {
                        double[] x = raw[order[k]];
                        rankMu += weights[k] * (x[i] - old[i]) / sigma * (x[j] - old[j]) / sigma;
                    }
                    double value = keep * c[i, j] + c1 * (pathC[i] * pathC[j] + correction * c[i, j]) + cMu * rankMu;
                    c[i, j] = value;
                    c[j, i] = value;
                }
            }

            sigma *= Math.Exp(cs / damps * (norm / chiN - 1.0));
            sigma = Math.Max(1e-10, Math.Min(1.0, sigma));

            Decompose();
            batch = null;
        }

        /// <summary> Eigenvectors and eigenvalues of C with Jacobi rotations (C is small and symmetric) </summary>
        void Decompose()
        {
            var a = (double[,])c.Clone();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    b[i, j] = i == j ? 1.0 : 0.0;

            for (int sweep = 0; sweep < 50; sweep++)
            {
                double off = 0.0;
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                        off += a[i, j] * a[i, j];
                if (off < 1e-24) break;

                for (int p = 0; p < n; p++)
                {
                    for (int q = p + 1; q < n; q++)
                    {
                        if (Math.Abs(a[p, q]) < 1e-30) continue;
                        double theta = (a[q, q] - a[p, p]) / (2.0 * a[p, q]);
                        double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1.0));
                        if (theta == 0.0) t = 1.0;
                        double cos = 1.0 / Math.Sqrt(t * t + 1.0), sin = t * cos;
                        for (int k = 0; k < n; k++)
                        {
                            double akp = a[k, p], akq = a[k, q];
                            a[k, p] = cos * akp - sin * akq;
                            a[k, q] = sin * akp + cos * akq;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double apk = a[p, k], aqk = a[q, k];
                            a[p, k] = cos * apk - sin * aqk;
                            a[q, k] = sin * apk + cos * aqk;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            double bkp = b[k, p], bkq = b[k, q];
                            b[k, p] = cos * bkp - sin * bkq;
                            b[k, q] = sin * bkp + cos * bkq;
                        }
                    }
                }
            }
            for (int i = 0; i < n; i++) d[i] = Math.Sqrt(Math.Max(1e-20, a[i, i]));
        }

        public override void ProblemChanged()
        {
            base.ProblemChanged();
            // The cloud may have shrunk to a point around the old answer: widen it again so it can look around
            sigma = Math.Max(sigma, 0.15);
            for (int i = 0; i < n; i++)
            {
                pathC[i] = 0.0;
                pathSigma[i] = 0.0;
            }
        }
    }
}
