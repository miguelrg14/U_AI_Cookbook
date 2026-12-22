// Miguel Rodríguez Gallego
using System;

namespace AICookbook.NeuralNetworks
{
    public enum Activation { Tanh, Relu, Sigmoid }

    /// <summary>
    ///     Fully connected network that learns by backpropagation, written without any library.
    ///     <see cref="Forward"/> computes the output and remembers what every neuron did; <see cref="Backward"/> takes how the
    ///     error changes with each output and works backwards, with the chain rule, to how it changes with each weight. The
    ///     gradients of several examples add up until an <see cref="Optimizer"/> uses them.
    /// </summary>
    public class Network
    {
        public readonly int[] Sizes;
        public readonly Activation Hidden;

        /// <summary> Weights[l][to * inputs + from]: from layer l to layer l + 1 </summary>
        public readonly float[][] Weights, Biases;
        public readonly float[][] WeightGradients, BiasGradients;

        /// <summary> Output of every neuron in the last forward pass; layer 0 is the input </summary>
        public readonly float[][] Outputs;
        readonly float[][] deltas;

        public int Layers => Sizes.Length;
        public float[] Output => Outputs[Outputs.Length - 1];

        /// <summary> How the error changes with each input, after a backward pass that asked for it </summary>
        public float[] InputGradient => deltas[0];

        public int ParameterCount
        {
            get
            {
                int count = 0;
                for (int l = 0; l < Weights.Length; l++) count += Weights[l].Length + Biases[l].Length;
                return count;
            }
        }

        public Network(int seed, Activation hidden, params int[] sizes)
        {
            if (sizes.Length < 2) throw new ArgumentException("A network needs at least an input and an output layer");
            Sizes = (int[])sizes.Clone();
            Hidden = hidden;
            int links = sizes.Length - 1;
            Weights = new float[links][]; Biases = new float[links][];
            WeightGradients = new float[links][]; BiasGradients = new float[links][];
            Outputs = new float[sizes.Length][]; deltas = new float[sizes.Length][];
            for (int l = 0; l < sizes.Length; l++) { Outputs[l] = new float[sizes[l]]; deltas[l] = new float[sizes[l]]; }

            var random = new Random(seed);
            for (int l = 0; l < links; l++)
            {
                Weights[l] = new float[sizes[l] * sizes[l + 1]]; WeightGradients[l] = new float[Weights[l].Length];
                Biases[l] = new float[sizes[l + 1]]; BiasGradients[l] = new float[sizes[l + 1]];
                // Xavier (He for ReLU): signals neither fade nor blow up from layer to layer
                double spread = hidden == Activation.Relu ? Math.Sqrt(2.0 / sizes[l]) : Math.Sqrt(2.0 / (sizes[l] + sizes[l + 1]));
                for (int i = 0; i < Weights[l].Length; i++) Weights[l][i] = (float)(Gaussian(random) * spread);
            }
        }

        /// <summary> Runs the network. The last layer is linear: its raw numbers go to a softmax or are used as they are </summary>
        public float[] Forward(float[] input)
        {
            Array.Copy(input, Outputs[0], Sizes[0]);
            for (int l = 0; l < Weights.Length; l++)
            {
                float[] from = Outputs[l], to = Outputs[l + 1], w = Weights[l], b = Biases[l];
                int n = from.Length;
                bool last = l == Weights.Length - 1;
                for (int j = 0, k = 0; j < to.Length; j++, k += n)
                {
                    float sum = b[j];
                    for (int i = 0; i < n; i++) sum += w[k + i] * from[i];
                    to[j] = last ? sum : Activate(sum);
                }
            }
            return Output;
        }

        /// <summary> Adds the gradients of the last forward pass, given how the error changes with each output </summary>
        public void Backward(float[] outputGradient, bool toInput = false)
        {
            Array.Copy(outputGradient, deltas[deltas.Length - 1], outputGradient.Length);
            for (int l = Weights.Length - 1; l >= 0; l--)
            {
                float[] from = Outputs[l], delta = deltas[l + 1], below = deltas[l];
                float[] w = Weights[l], gw = WeightGradients[l], gb = BiasGradients[l];
                int n = from.Length;
                bool pass = l > 0 || toInput;
                if (pass) Array.Clear(below, 0, n);
                for (int j = 0, k = 0; j < delta.Length; j++, k += n)
                {
                    float d = delta[j];
                    if (d == 0f) continue;
                    gb[j] += d;
                    if (pass)
                        for (int i = 0; i < n; i++) { gw[k + i] += d * from[i]; below[i] += d * w[k + i]; }
                    else
                        for (int i = 0; i < n; i++) gw[k + i] += d * from[i];
                }
                if (l > 0)
                    for (int i = 0; i < n; i++) below[i] *= Slope(from[i]);
            }
        }

        public void ClearGradients()
        {
            for (int l = 0; l < Weights.Length; l++)
            {
                Array.Clear(WeightGradients[l], 0, WeightGradients[l].Length);
                Array.Clear(BiasGradients[l], 0, BiasGradients[l].Length);
            }
        }

        float Activate(float x)
        {
            switch (Hidden)
            {
                case Activation.Relu: return x > 0f ? x : 0f;
                case Activation.Sigmoid: return 1f / (1f + (float)Math.Exp(-x));
                default: return (float)Math.Tanh(x);
            }
        }

        /// <summary> Slope of the activation, written with its result: that is all that is kept from the forward pass </summary>
        float Slope(float y)
        {
            switch (Hidden)
            {
                case Activation.Relu: return y > 0f ? 1f : 0f;
                case Activation.Sigmoid: return y * (1f - y);
                default: return 1f - y * y;
            }
        }

        // ---------------------------------------------------------------- helpers

        /// <summary> Turns any numbers into probabilities that add up to one </summary>
        public static void Softmax(float[] values, float[] result, int count)
        {
            float max = values[0];
            for (int i = 1; i < count; i++) max = Math.Max(max, values[i]);
            float sum = 0f;
            for (int i = 0; i < count; i++) sum += result[i] = (float)Math.Exp(values[i] - max);
            for (int i = 0; i < count; i++) result[i] /= sum;
        }

        /// <summary>
        ///     Cross-entropy of a softmax against the right class. Its gradient is as simple as probability minus target.
        /// </summary>
        public static float CrossEntropy(float[] probabilities, int label, float[] gradient)
        {
            for (int i = 0; i < probabilities.Length; i++) gradient[i] = probabilities[i] - (i == label ? 1f : 0f);
            return -(float)Math.Log(Math.Max(probabilities[label], 1e-9f));
        }

        public static int Largest(float[] values)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++) if (values[i] > values[best]) best = i;
            return best;
        }

        public static double Gaussian(Random random) =>
            Math.Sqrt(-2.0 * Math.Log(1.0 - random.NextDouble())) * Math.Cos(2.0 * Math.PI * random.NextDouble());
    }
}
