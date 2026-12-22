// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.NeuralNetworks
{
    /// <summary> An example: what the network sees and the class it should answer </summary>
    public interface IExamples
    {
        int Inputs { get; }
        int Classes { get; }
        int Next(System.Random random, float[] input);
    }

    /// <summary> Digits, new ones each time: the network can't learn them by heart </summary>
    public class DigitExamples : IExamples
    {
        public float Wildness = 1f;
        public int Inputs => Digits.Pixels;
        public int Classes => 10;

        public int Next(System.Random random, float[] input)
        {
            int digit = random.Next(10);
            Digits.Make(random, digit, input, Wildness);
            return digit;
        }
    }

    public enum Pattern { Rings, Spirals, Corners, Moons }

    /// <summary> Points of two colours on a square from -1 to 1 </summary>
    public class PointExamples : IExamples
    {
        public readonly List<Vector3> Points = new List<Vector3>(); // x, y and the class
        public int Inputs => 2;
        public int Classes => 2;

        public PointExamples(Pattern pattern, int count, int seed, float noise = 0.05f)
        {
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            for (int i = 0; i < count; i++)
            {
                int c = i % 2;
                Vector2 p;
                switch (pattern)
                {
                    case Pattern.Rings:
                    {
                        float a = R() * Mathf.PI * 2f, r = c == 0 ? Mathf.Sqrt(R()) * 0.38f : 0.66f + R() * 0.24f;
                        p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                        break;
                    }
                    case Pattern.Spirals:
                    {
                        float t = Mathf.Sqrt(R()) * 0.96f + 0.04f, a = t * 7.5f + c * Mathf.PI;
                        p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * t * 0.92f;
                        break;
                    }
                    case Pattern.Corners:
                    {
                        float x = 0.08f + R() * 0.82f, y = 0.08f + R() * 0.82f;
                        bool flip = R() < 0.5f;
                        p = new Vector2(flip ? -x : x, (flip ? -y : y) * (c == 0 ? 1f : -1f));
                        break;
                    }
                    default:
                    {
                        float a = R() * Mathf.PI;
                        p = c == 0 ? new Vector2(Mathf.Cos(a) * 0.6f - 0.28f, Mathf.Sin(a) * 0.75f - 0.2f)
                                   : new Vector2(0.28f - Mathf.Cos(a) * 0.6f, 0.2f - Mathf.Sin(a) * 0.75f);
                        break;
                    }
                }
                p += new Vector2((float)Network.Gaussian(random), (float)Network.Gaussian(random)) * noise * (pattern == Pattern.Spirals ? 0.5f : 1f);
                Points.Add(new Vector3(p.x, p.y, c));
            }
        }

        public int Next(System.Random random, float[] input)
        {
            Vector3 p = Points[random.Next(Points.Count)];
            input[0] = p.x; input[1] = p.y;
            return (int)p.z;
        }
    }

    /// <summary>
    ///     Trains a network on examples in small batches and keeps the history. Exams use examples made from another seed,
    ///     never the ones it trains on.
    /// </summary>
    public class Trainer
    {
        public readonly Network Network;
        public readonly Optimizer Optimizer;
        public readonly IExamples Examples;
        public int Batch = 32;

        public int Seen { get; private set; }
        /// <summary> Average error of the last batches, and share of right answers in them </summary>
        public float Loss { get; private set; }
        public float Right { get; private set; }

        /// <summary> The last example it trained on, still in <see cref="Input"/>, and what it answered </summary>
        public int LastLabel { get; private set; }
        public int LastAnswer { get; private set; }
        /// <summary> [right, answer] in the last <see cref="Remembered"/> examples, all of them answered before learning from them </summary>
        public readonly int[,] Answers;
        public const int Remembered = 2000;
        readonly Queue<int> recent = new Queue<int>();

        public readonly float[] Input, Probabilities;
        readonly float[] gradient;
        readonly System.Random random;

        public Trainer(Network network, IExamples examples, Method method, float rate, int seed)
        {
            Network = network; Examples = examples;
            Optimizer = new Optimizer(network, method, rate);
            Input = new float[examples.Inputs];
            Probabilities = new float[examples.Classes];
            gradient = new float[examples.Classes];
            Answers = new int[examples.Classes, examples.Classes];
            random = new System.Random(seed);
            Loss = Mathf.Log(examples.Classes); // of answering at random
            Right = 1f / examples.Classes;
        }

        public void TrainBatch()
        {
            float loss = 0f;
            int right = 0;
            for (int i = 0; i < Batch; i++)
            {
                int label = Examples.Next(random, Input);
                Ask(Input);
                int answer = Network.Largest(Probabilities);
                if (answer == label) right++;
                Remember(label, answer);
                loss += Network.CrossEntropy(Probabilities, label, gradient);
                Network.Backward(gradient);
            }
            Optimizer.Step(Batch);
            Seen += Batch;
            float follow = Mathf.Max(0.02f, Batch / (float)Seen);
            Loss += (loss / Batch - Loss) * follow;
            Right += (right / (float)Batch - Right) * follow;
        }

        void Remember(int label, int answer)
        {
            LastLabel = label; LastAnswer = answer;
            recent.Enqueue(label * 100 + answer);
            Answers[label, answer]++;
            if (recent.Count <= Remembered) return;
            int old = recent.Dequeue();
            Answers[old / 100, old % 100]--;
        }

        /// <summary> Fills <see cref="Probabilities"/> with how sure the network is of each class </summary>
        public int Ask(float[] input)
        {
            Network.Softmax(Network.Forward(input), Probabilities, Probabilities.Length);
            return Network.Largest(Probabilities);
        }

        /// <summary> Share of right answers in <paramref name="count"/> new examples; counts them in confusion[right, answer] if given </summary>
        public float Exam(int count, int seed, int[,] confusion = null)
        {
            var other = new System.Random(seed);
            if (confusion != null) Array.Clear(confusion, 0, confusion.Length);
            int right = 0;
            for (int i = 0; i < count; i++)
            {
                int label = Examples.Next(other, Input), answer = Ask(Input);
                if (answer == label) right++;
                if (confusion != null) confusion[label, answer]++;
            }
            return right / (float)count;
        }

        /// <summary> For each input, how much more ink there would raise the answer <paramref name="label"/> </summary>
        public float[] Evidence(float[] input, int label)
        {
            Network.Forward(input);
            Array.Clear(gradient, 0, gradient.Length);
            gradient[label] = 1f;
            Network.Backward(gradient, true);
            Network.ClearGradients();
            return Network.InputGradient;
        }
    }
}
