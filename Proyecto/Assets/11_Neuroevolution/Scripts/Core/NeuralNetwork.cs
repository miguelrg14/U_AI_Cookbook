// Miguel Rodríguez Gallego
using System;

namespace AICookbook.Neuroevolution
{
    /// <summary>
    ///     Small fully connected feed-forward network with tanh activations. It is never trained with gradients:
    ///     all its weights and biases live in one flat array (the genome) that the genetic algorithm evolves.
    /// </summary>
    public class NeuralNetwork
    {
        public readonly int[] Layers;
        /// <summary> Weights and biases, layer by layer: for each neuron its incoming weights, then its bias </summary>
        public readonly float[] Genome;

        readonly float[][] activations;

        public NeuralNetwork(int[] layers, float[] genome = null)
        {
            if (layers.Length < 2) throw new ArgumentException("A network needs at least an input and an output layer");
            Layers = (int[])layers.Clone();
            int count = WeightCount(layers);
            if (genome != null && genome.Length != count) throw new ArgumentException($"Genome has {genome.Length} values, the network needs {count}");
            Genome = genome ?? new float[count];

            activations = new float[layers.Length][];
            for (int i = 0; i < layers.Length; i++) activations[i] = new float[layers[i]];
        }

        /// <summary> Number of weights and biases of a network with these layer sizes </summary>
        public static int WeightCount(int[] layers)
        {
            int count = 0;
            for (int i = 1; i < layers.Length; i++)
                count += (layers[i - 1] + 1) * layers[i];
            return count;
        }

        /// <summary> Activation of every neuron in the last <see cref="Forward"/> (for the network diagram) </summary>
        public float Activation(int layer, int neuron) => activations[layer][neuron];

        /// <summary> Index in <see cref="Genome"/> of the weight from <paramref name="from"/> (layer - 1) to <paramref name="to"/> (layer) </summary>
        public int WeightIndex(int layer, int to, int from)
        {
            int offset = 0;
            for (int i = 1; i < layer; i++) offset += (Layers[i - 1] + 1) * Layers[i];
            return offset + to * (Layers[layer - 1] + 1) + from;
        }

        /// <summary> Runs the network. <paramref name="outputs"/> receives values in (-1, 1). </summary>
        public void Forward(float[] inputs, float[] outputs)
        {
            Array.Copy(inputs, activations[0], Layers[0]);
            int w = 0;
            for (int layer = 1; layer < Layers.Length; layer++)
            {
                float[] previous = activations[layer - 1];
                float[] current = activations[layer];
                for (int neuron = 0; neuron < current.Length; neuron++)
                {
                    float sum = 0f;
                    for (int i = 0; i < previous.Length; i++)
                        sum += previous[i] * Genome[w++];
                    sum += Genome[w++]; // bias
                    current[neuron] = (float)Math.Tanh(sum);
                }
            }
            Array.Copy(activations[Layers.Length - 1], outputs, outputs.Length);
        }
    }
}
