// Miguel Rodríguez Gallego
namespace AICookbook.ReinforcementLearning
{
    /// <summary>
    ///     Expected SARSA (on-policy, like SARSA): instead of the value of the one action it will take next, it uses the
    ///     average value of the next state under the epsilon-greedy policy it follows. Same goal as SARSA, less noise:
    ///     a random exploring step no longer pulls the estimate around.
    ///     Q(s,a) ← Q(s,a) + α · [r + γ · Σ_a' π(a'|s') · Q(s',a') − Q(s,a)]
    /// </summary>
    public class ExpectedSarsa : TabularLearner
    {
        public ExpectedSarsa(GridWorld world, int seed = 0) : base(world, seed) { }

        public override string Name => "Expected SARSA";

        protected override int Learn(GridPos state, int action, StepResult result)
        {
            float target = result.Reward;
            if (!result.Terminal)
                target += Gamma * ExpectedValue(result.State);

            SetQ(state, action, Q(state, action) + Alpha * (target - Q(state, action)));
            return result.Terminal ? -1 : EpsilonGreedy(result.State);
        }

        /// <summary>
        ///     Value of a state under epsilon-greedy: every possible action has ε / n chance of being tried at random,
        ///     and the best ones share the remaining 1 − ε
        /// </summary>
        public float ExpectedValue(GridPos p)
        {
            int possible = 0, best = 0;
            float max = MaxQ(p), sum = 0f, bestSum = 0f;
            for (int a = 0; a < GridWorld.ActionCount; a++)
            {
                if (!World.CanMove(p, a)) continue;
                possible++;
                sum += Q(p, a);
                if (Q(p, a) == max)
                {
                    best++;
                    bestSum += Q(p, a);
                }
            }
            if (possible == 0) return 0f;
            return Epsilon * sum / possible + (1f - Epsilon) * bestSum / best;
        }
    }
}
