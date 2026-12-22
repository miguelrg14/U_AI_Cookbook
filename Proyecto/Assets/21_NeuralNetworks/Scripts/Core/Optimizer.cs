// Miguel Rodríguez Gallego
using System;

namespace AICookbook.NeuralNetworks
{
    public enum Method { Sgd, Momentum, Adam }

    /// <summary> Moves the weights of a network against the gradients it has added up </summary>
    public class Optimizer
    {
        public Method Method;
        public float Rate;
        /// <summary> Pulls every weight a little towards zero, which keeps the network from learning by heart </summary>
        public float Decay;
        /// <summary> Longest step in gradient length; 0 for no limit </summary>
        public float MaxNorm;

        readonly Network network;
        readonly float[][] first, second; // running averages of the gradient and of its square
        int steps;

        public Optimizer(Network network, Method method, float rate)
        {
            this.network = network; Method = method; Rate = rate;
            int n = network.Weights.Length;
            first = new float[n * 2][]; second = new float[n * 2][];
            for (int l = 0; l < n; l++)
            {
                first[l * 2] = new float[network.Weights[l].Length]; second[l * 2] = new float[network.Weights[l].Length];
                first[l * 2 + 1] = new float[network.Biases[l].Length]; second[l * 2 + 1] = new float[network.Biases[l].Length];
            }
        }

        /// <summary> One step with the average gradient of <paramref name="examples"/> examples, and clears it </summary>
        public void Step(int examples)
        {
            steps++;
            float scale = 1f / Math.Max(1, examples);
            if (MaxNorm > 0f)
            {
                double sum = 0;
                for (int l = 0; l < network.Weights.Length; l++)
                {
                    foreach (float g in network.WeightGradients[l]) sum += g * g;
                    foreach (float g in network.BiasGradients[l]) sum += g * g;
                }
                float norm = (float)Math.Sqrt(sum) * scale;
                if (norm > MaxNorm) scale *= MaxNorm / norm;
            }
            for (int l = 0; l < network.Weights.Length; l++)
            {
                Apply(network.Weights[l], network.WeightGradients[l], first[l * 2], second[l * 2], scale, Decay);
                Apply(network.Biases[l], network.BiasGradients[l], first[l * 2 + 1], second[l * 2 + 1], scale, 0f);
            }
        }

        void Apply(float[] w, float[] g, float[] m, float[] v, float scale, float decay)
        {
            switch (Method)
            {
                case Method.Sgd:
                    for (int i = 0; i < w.Length; i++) { w[i] -= Rate * (g[i] * scale + decay * w[i]); g[i] = 0f; }
                    break;
                case Method.Momentum:
                    for (int i = 0; i < w.Length; i++)
                    {
                        m[i] = 0.9f * m[i] + g[i] * scale + decay * w[i];
                        w[i] -= Rate * m[i];
                        g[i] = 0f;
                    }
                    break;
                default:
                    // Both averages start at zero, so the first steps are corrected for it
                    float rate = Rate * (float)(Math.Sqrt(1 - Math.Pow(0.999, steps)) / (1 - Math.Pow(0.9, steps)));
                    for (int i = 0; i < w.Length; i++)
                    {
                        float d = g[i] * scale;
                        m[i] += 0.1f * (d - m[i]);
                        v[i] += 0.001f * (d * d - v[i]);
                        w[i] -= rate * m[i] / ((float)Math.Sqrt(v[i]) + 1e-7f) + Rate * decay * w[i];
                        g[i] = 0f;
                    }
                    break;
            }
        }
    }
}
