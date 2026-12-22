// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AICookbook.NeuralNetworks.Tests
{
    public class NeuralNetworkTests
    {
        static float Error(Network network, float[] input, int label)
        {
            var p = new float[network.Output.Length];
            Network.Softmax(network.Forward(input), p, p.Length);
            return Network.CrossEntropy(p, label, new float[p.Length]);
        }

        static void Learn(Network network, float[] input, int label, bool toInput = false)
        {
            float[] p = new float[network.Output.Length], g = new float[network.Output.Length];
            Network.Softmax(network.Forward(input), p, p.Length);
            Network.CrossEntropy(p, label, g);
            network.Backward(g, toInput);
        }

        // The test that matters: the gradients must be the slope measured by moving each weight a little
        [TestCase(Activation.Tanh)]
        [TestCase(Activation.Sigmoid)]
        [TestCase(Activation.Relu)]
        public void Gradients_MatchTheMeasuredSlope(Activation activation)
        {
            var network = new Network(1, activation, 3, 6, 5, 4);
            float[] input = { 0.4f, -0.7f, 0.9f };
            Learn(network, input, 2, true);
            const float h = 0.001f; // small, and with a seed where no ReLU is near its corner
            for (int l = 0; l < network.Weights.Length; l++)
                foreach (var (values, gradients) in new[] { (network.Weights[l], network.WeightGradients[l]), (network.Biases[l], network.BiasGradients[l]) })
                    for (int i = 0; i < values.Length; i++)
                    {
                        float old = values[i];
                        values[i] = old + h; float up = Error(network, input, 2);
                        values[i] = old - h; float down = Error(network, input, 2);
                        values[i] = old;
                        Assert.That(gradients[i], Is.EqualTo((up - down) / (2f * h)).Within(0.003f), $"layer {l}, value {i}");
                    }
            for (int i = 0; i < input.Length; i++)
            {
                float old = input[i];
                input[i] = old + h; float up = Error(network, input, 2);
                input[i] = old - h; float down = Error(network, input, 2);
                input[i] = old;
                Assert.That(network.InputGradient[i], Is.EqualTo((up - down) / (2f * h)).Within(0.003f), $"input {i}");
            }
        }

        [Test]
        public void Gradients_OfSeveralExamples_AddUp_AndAStepClearsThem()
        {
            float[] a = { 0.2f, 0.5f }, b = { -0.6f, 0.1f };
            Network one = new Network(1, Activation.Tanh, 2, 4, 2), two = new Network(1, Activation.Tanh, 2, 4, 2), both = new Network(1, Activation.Tanh, 2, 4, 2);
            Learn(one, a, 0); Learn(two, b, 1); Learn(both, a, 0); Learn(both, b, 1);
            for (int i = 0; i < 8; i++)
                Assert.That(both.WeightGradients[0][i], Is.EqualTo(one.WeightGradients[0][i] + two.WeightGradients[0][i]).Within(1e-5f));
            new Optimizer(both, Method.Sgd, 0.1f).Step(2);
            Assert.That(both.WeightGradients[0], Is.All.EqualTo(0f));
        }

        [Test]
        public void Softmax_AddsUpToOne_EvenWithHugeNumbers()
        {
            var p = new float[3];
            Network.Softmax(new[] { 1000f, 999f, -1000f }, p, 3);
            Assert.That(p[0] + p[1] + p[2], Is.EqualTo(1f).Within(1e-5f));
            Assert.That(p[0], Is.EqualTo(0.731f).Within(0.001f));
        }

        [Test]
        public void SameSeed_SameNetwork_AndSizesAreChecked()
        {
            Assert.That(new Network(3, Activation.Tanh, 4, 5, 2).Weights[0], Is.EqualTo(new Network(3, Activation.Tanh, 4, 5, 2).Weights[0]));
            Assert.That(new Network(3, Activation.Tanh, 4, 5, 2).ParameterCount, Is.EqualTo(4 * 5 + 5 + 5 * 2 + 2));
            Assert.Throws<ArgumentException>(() => new Network(1, Activation.Tanh, 4));
        }

        [Test]
        public void Optimizer_LimitsTheLengthOfTheStep()
        {
            var network = new Network(1, Activation.Tanh, 1, 1);
            float before = network.Weights[0][0];
            network.WeightGradients[0][0] = 1000f;
            new Optimizer(network, Method.Sgd, 1f) { MaxNorm = 0.5f }.Step(1);
            Assert.That(before - network.Weights[0][0], Is.EqualTo(0.5f).Within(1e-3f));
        }

        [Test]
        public void EveryMethod_LearnsEveryPattern([Values] Method method, [Values] Pattern pattern)
        {
            float rate = method == Method.Adam ? 0.01f : method == Method.Momentum ? 0.03f : 0.2f;
            var trainer = new Trainer(new Network(1, Activation.Relu, 2, 8, 8, 2), new PointExamples(pattern, 300, 3), method, rate, 1) { Batch = 16 };
            for (int i = 0; i < 4000; i++) trainer.TrainBatch();
            Assert.That(trainer.Exam(600, 9), Is.GreaterThan(0.94f));
        }

        [Test]
        public void WithoutHiddenLayers_RingsCantBeSplit()
        {
            // A single layer only draws one straight border
            var trainer = new Trainer(new Network(1, Activation.Tanh, 2, 2), new PointExamples(Pattern.Rings, 300, 3), Method.Adam, 0.01f, 1);
            for (int i = 0; i < 2000; i++) trainer.TrainBatch();
            Assert.That(trainer.Exam(600, 9), Is.LessThan(0.75f));
        }

        [Test]
        public void Digits_FromAnotherSeed_AreReadAfterTraining()
        {
            var trainer = new Trainer(new Network(1, Activation.Tanh, Digits.Pixels, 40, 24, 10), new DigitExamples(), Method.Adam, 0.002f, 1);
            Assert.That(trainer.Exam(300, 99), Is.LessThan(0.35f), "it can't know them before learning");
            for (int i = 0; i < 500; i++) trainer.TrainBatch();
            var confusion = new int[10, 10];
            Assert.That(trainer.Exam(500, 99, confusion), Is.GreaterThan(0.95f));
            int total = 0;
            foreach (int n in confusion) total += n;
            Assert.That(total, Is.EqualTo(500));
        }

        [Test]
        public void Drawing_IsCentred_WhereverAndHoweverBigItIs()
        {
            float[] small = new float[Digits.Pixels], large = new float[Digits.Pixels];
            Digits.Draw(new List<Vector2[]> { new[] { new Vector2(0.1f, 0.1f), new Vector2(0.2f, 0.25f) } }, small);
            Digits.Draw(new List<Vector2[]> { new[] { new Vector2(0.3f, 0.2f), new Vector2(0.7f, 0.8f) } }, large);
            for (int i = 0; i < small.Length; i++) Assert.That(small[i], Is.EqualTo(large[i]).Within(0.01f));
            Digits.Draw(new List<Vector2[]>(), small);
            Assert.That(small, Is.All.EqualTo(0f));
        }

        [Test]
        public void Digits_StayInsideTheGrid_AndAreNeverEmpty()
        {
            var random = new System.Random(2);
            var pixels = new float[Digits.Pixels];
            for (int i = 0; i < 300; i++)
            {
                Digits.Make(random, i % 10, pixels, 1.5f);
                float ink = 0f, edge = 0f;
                for (int k = 0; k < pixels.Length; k++)
                {
                    Assert.That(pixels[k], Is.InRange(0f, 1f));
                    ink += pixels[k];
                    if (k % Digits.Side == 0 || k % Digits.Side == Digits.Side - 1 || k < Digits.Side || k >= Digits.Pixels - Digits.Side) edge += pixels[k];
                }
                Assert.That(ink, Is.GreaterThan(8f));
                Assert.That(edge, Is.LessThan(1f));
            }
        }

        [Test]
        public void Trainer_RemembersOnlyTheLastAnswers()
        {
            var trainer = new Trainer(new Network(1, Activation.Tanh, 2, 4, 2), new PointExamples(Pattern.Moons, 100, 1), Method.Sgd, 0.1f, 1);
            for (int i = 0; i < 100; i++) trainer.TrainBatch();
            int total = 0;
            foreach (int n in trainer.Answers) total += n;
            Assert.That(total, Is.EqualTo(Trainer.Remembered));
        }
    }
}
