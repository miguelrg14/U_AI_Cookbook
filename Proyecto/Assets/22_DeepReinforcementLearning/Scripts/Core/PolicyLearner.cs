// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using AICookbook.NeuralNetworks;

namespace AICookbook.DeepReinforcementLearning
{
    public enum Algorithm { Reinforce, ActorCritic, Ppo }

    /// <summary>
    ///     Learns to land by trial and error with two networks: the actor says how likely each action should be, and the critic
    ///     how much reward is still to come. A fleet of rockets flies for a while; then every action that turned out better than
    ///     the critic expected becomes more likely, and the others less.
    ///     <list type="bullet">
    ///         <item>REINFORCE: no critic. An action is judged by all the reward that came after it, which is very noisy</item>
    ///         <item>Actor-critic: judged against what the critic expected. The actor learns only once from each flight</item>
    ///         <item>PPO: learns several times from each flight, and stops pushing an action once it has changed enough</item>
    ///     </list>
    /// </summary>
    public class PolicyLearner
    {
        public readonly Algorithm Algorithm;
        public readonly Rocket[] Fleet;
        public readonly Network Actor, Critic;

        public float Gamma = 0.99f, Lambda = 0.95f, Clip = 0.2f, Curiosity = 0.01f;
        public float Rate = 0.001f;
        public float Wind;
        /// <summary> A different wind in each flight, up to <see cref="Wind"/> to either side, instead of always the same </summary>
        public bool WindVaries;

        const int Horizon = 64, Minibatch = 256;
        int Epochs => Algorithm == Algorithm.Reinforce ? 1 : 5;

        /// <summary> Decisions taken so far by all the rockets, and flights finished </summary>
        public int Steps { get; private set; }
        public int Flights { get; private set; }
        /// <summary> Times the networks have learned from a new set of flights </summary>
        public int Updates { get; private set; }
        /// <summary> Share of landings in the last 100 flights </summary>
        public float LandedShare => recent.Count == 0 ? 0f : landed / (float)recent.Count;
        /// <summary> One value for each update </summary>
        public readonly List<float> History = new List<float>();
        public bool Learning => minibatch >= 0;

        readonly Queue<bool> recent = new Queue<bool>();
        int landed;

        readonly Optimizer actorStep, criticStep;
        readonly Random random;
        readonly float[][] states;
        readonly int[] actions;
        readonly float[] logs, rewards, values, advantages, returns;
        readonly bool[] ends;
        readonly int[] order;
        readonly float[] state = new float[Rocket.Observations], probabilities = new float[Rocket.Actions], gradient = new float[Rocket.Actions], one = new float[1];
        readonly float[] gusts;
        int tick, epoch, minibatch = -1;

        public PolicyLearner(Algorithm algorithm, int rockets, int seed)
        {
            Algorithm = algorithm;
            random = new Random(seed);
            Actor = new Network(seed * 2 + 1, Activation.Tanh, Rocket.Observations, 24, 24, Rocket.Actions);
            Critic = new Network(seed * 2 + 2, Activation.Tanh, Rocket.Observations, 24, 24, 1);
            // Nearly equal chances for all actions at the start
            float[] last = Actor.Weights[Actor.Weights.Length - 1];
            for (int i = 0; i < last.Length; i++) last[i] *= 0.05f;
            actorStep = new Optimizer(Actor, Method.Adam, Rate) { MaxNorm = 0.5f };
            criticStep = new Optimizer(Critic, Method.Adam, Rate) { MaxNorm = 0.5f };

            Fleet = new Rocket[rockets];
            for (int i = 0; i < rockets; i++) { Fleet[i] = new Rocket(); Fleet[i].Reset(random); }

            gusts = new float[rockets];
            int n = rockets * Horizon;
            states = new float[n][];
            for (int i = 0; i < n; i++) states[i] = new float[Rocket.Observations];
            actions = new int[n]; logs = new float[n]; rewards = new float[n]; advantages = new float[n]; returns = new float[n]; ends = new bool[n];
            values = new float[n + rockets];
            order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
        }

        /// <summary> A small piece of work: one decision of the whole fleet, or learning from one small batch </summary>
        public void Work()
        {
            if (minibatch < 0) FlyOnce();
            else LearnOnce();
        }

        /// <summary> Works until the networks have learned from one more set of flights </summary>
        public void Update()
        {
            int goal = Updates + 1;
            while (Updates < goal) Work();
        }

        // ---------------------------------------------------------------- flying

        void FlyOnce()
        {
            int n = Fleet.Length;
            for (int r = 0; r < n; r++)
            {
                var rocket = Fleet[r];
                if (rocket.Ending != Ending.Flying)
                {
                    rocket.Reset(random);
                    gusts[r] = (float)random.NextDouble() * 2f - 1f;
                }
                rocket.Wind = WindVaries ? Wind * gusts[r] : Wind;
                int i = tick * n + r;
                rocket.Observe(states[i]);
                Network.Softmax(Actor.Forward(states[i]), probabilities, Rocket.Actions);
                int action = Sample(probabilities, random);
                actions[i] = action;
                logs[i] = (float)Math.Log(Math.Max(probabilities[action], 1e-8f));
                values[i] = Algorithm == Algorithm.Reinforce ? 0f : Critic.Forward(states[i])[0];
                rewards[i] = rocket.Advance(action);
                ends[i] = rocket.Ending != Ending.Flying;
                Steps++;
                if (ends[i]) Count(rocket.Ending == Ending.Landed);
            }
            if (++tick < Horizon) return;

            // The flights cut short by the end of the set: the critic says how they would have gone on
            for (int r = 0; r < n; r++)
            {
                Fleet[r].Observe(state);
                values[Horizon * n + r] = Algorithm == Algorithm.Reinforce ? 0f : Critic.Forward(state)[0];
            }
            Judge();
            tick = 0; epoch = 0; minibatch = 0;
            Shuffle();
        }

        void Count(bool success)
        {
            Flights++;
            recent.Enqueue(success);
            if (success) landed++;
            if (recent.Count > 100 && recent.Dequeue()) landed--;
        }

        static int Sample(float[] chances, Random dice)
        {
            float pick = (float)dice.NextDouble();
            for (int a = 0; a < chances.Length - 1; a++)
                if ((pick -= chances[a]) < 0f) return a;
            return chances.Length - 1;
        }

        /// <summary>
        ///     How much better each action went than expected (generalised advantage estimation): the surprises of the following
        ///     steps, each one counting less than the one before.
        /// </summary>
        void Judge()
        {
            int n = Fleet.Length;
            float lambda = Algorithm == Algorithm.Reinforce ? 1f : Lambda;
            for (int r = 0; r < n; r++)
            {
                float sum = 0f;
                for (int t = Horizon - 1; t >= 0; t--)
                {
                    int i = t * n + r;
                    float next = ends[i] ? 0f : values[i + n];
                    float surprise = rewards[i] + Gamma * next - values[i];
                    sum = surprise + (ends[i] ? 0f : Gamma * lambda * sum);
                    advantages[i] = sum;
                    returns[i] = sum + values[i];
                }
            }
            // Same scale in every update, however large the rewards are
            double mean = 0, spread = 0;
            foreach (float a in advantages) mean += a;
            mean /= advantages.Length;
            foreach (float a in advantages) spread += (a - mean) * (a - mean);
            float deviation = (float)Math.Sqrt(spread / advantages.Length) + 1e-6f;
            for (int i = 0; i < advantages.Length; i++) advantages[i] = (float)(advantages[i] - mean) / deviation;
        }

        // ---------------------------------------------------------------- learning

        void LearnOnce()
        {
            actorStep.Rate = criticStep.Rate = Rate;
            int from = minibatch * Minibatch, to = Math.Min(order.Length, from + Minibatch);
            // Without the brake of PPO, learning twice from the same flight pushes the actor too far
            bool actorLearns = Algorithm == Algorithm.Ppo || epoch == 0;
            for (int k = from; k < to; k++)
            {
                int i = order[k];
                if (Algorithm != Algorithm.Reinforce)
                {
                    one[0] = Critic.Forward(states[i])[0] - returns[i];
                    Critic.Backward(one);
                }
                if (!actorLearns) continue;

                int action = actions[i];
                Network.Softmax(Actor.Forward(states[i]), probabilities, Rocket.Actions);
                float ratio = (float)Math.Exp(Math.Log(Math.Max(probabilities[action], 1e-8f)) - logs[i]);
                float advantage = advantages[i];
                // Changed enough already in the direction this action asks for: leave it
                bool enough = Algorithm == Algorithm.Ppo && (advantage > 0f ? ratio > 1f + Clip : ratio < 1f - Clip);
                float push = enough ? 0f : advantage * (Algorithm == Algorithm.Ppo ? ratio : 1f);

                float entropy = 0f;
                for (int a = 0; a < Rocket.Actions; a++) entropy -= probabilities[a] * (float)Math.Log(probabilities[a] + 1e-8f);
                for (int a = 0; a < Rocket.Actions; a++)
                {
                    float p = probabilities[a];
                    gradient[a] = -push * ((a == action ? 1f : 0f) - p);
                    gradient[a] += Curiosity * p * ((float)Math.Log(p + 1e-8f) + entropy); // keeps trying things
                }
                Actor.Backward(gradient);
            }
            if (actorLearns) actorStep.Step(to - from);
            if (Algorithm != Algorithm.Reinforce) criticStep.Step(to - from);

            minibatch++;
            if (minibatch * Minibatch < order.Length) return;
            minibatch = 0;
            if (++epoch < Epochs) { Shuffle(); return; }
            minibatch = -1;
            Updates++;
            History.Add(LandedShare);
        }

        void Shuffle()
        {
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
        }

        // ---------------------------------------------------------------- using what it learned

        /// <summary> The action it likes most, without trying anything; <see cref="Chances"/> keeps how likely each one was </summary>
        public int Best(Rocket rocket)
        {
            rocket.Observe(state);
            Network.Softmax(Actor.Forward(state), Chances, Rocket.Actions);
            return Network.Largest(Chances);
        }

        /// <summary>
        ///     An action drawn with the chances the actor gives, as in training. While it is still unsure this flies better than
        ///     <see cref="Best"/>, which may stay hovering because coasting never becomes its favourite.
        /// </summary>
        public int Try(Rocket rocket, Random dice)
        {
            Best(rocket);
            return Sample(Chances, dice);
        }

        public readonly float[] Chances = new float[Rocket.Actions];

        /// <summary> Share of landings in new flights without exploring </summary>
        public float Exam(int flights, int seed, float wind = 0f)
        {
            var other = new Random(seed);
            var rocket = new Rocket();
            int good = 0;
            for (int f = 0; f < flights; f++)
            {
                rocket.Reset(other);
                rocket.Wind = wind;
                while (rocket.Ending == Ending.Flying) rocket.Advance(Best(rocket));
                if (rocket.Ending == Ending.Landed) good++;
            }
            return good / (float)flights;
        }

        /// <summary> What the critic expects from being there, at that speed and upright </summary>
        public float Value(float side, float height, UnityEngine.Vector2 velocity)
        {
            Rocket.Observe(state, side, height, velocity, 0f, 0f);
            return Critic.Forward(state)[0];
        }
    }
}
