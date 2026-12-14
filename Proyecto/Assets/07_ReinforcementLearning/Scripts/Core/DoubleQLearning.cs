// Miguel Rodríguez Gallego
namespace AICookbook.ReinforcementLearning
{
    /// <summary>
    ///     Double Q-Learning (van Hasselt): two Q tables learn from different steps. Each update picks the best next
    ///     action with one table and values it with the other, so an estimate that is high only by chance is not both
    ///     chosen and believed. Plain Q-Learning takes the maximum of noisy estimates and so overrates them
    ///     (maximization bias). The agent acts on the average of both tables.
    ///     With probability ½: QA(s,a) ← QA(s,a) + α · [r + γ · QB(s', argmax_a' QA(s',a')) − QA(s,a)], otherwise the same
    ///     with A and B swapped.
    /// </summary>
    public class DoubleQLearning : TabularLearner
    {
        readonly float[,,] tableA, tableB;

        public DoubleQLearning(GridWorld world, int seed = 0) : base(world, seed)
        {
            tableA = new float[world.Rows, world.Columns, GridWorld.ActionCount];
            tableB = new float[world.Rows, world.Columns, GridWorld.ActionCount];
        }

        public override string Name => "Double Q-Learning";

        public float QA(GridPos p, int action) => tableA[p.Row, p.Column, action];
        public float QB(GridPos p, int action) => tableB[p.Row, p.Column, action];

        protected override int Learn(GridPos state, int action, StepResult result)
        {
            bool updateA = CoinFlip();
            float[,,] update = updateA ? tableA : tableB, other = updateA ? tableB : tableA;

            float target = result.Reward;
            if (!result.Terminal)
            {
                int best = BestIn(update, result.State);
                if (best >= 0) target += Gamma * other[result.State.Row, result.State.Column, best];
            }

            ref float value = ref update[state.Row, state.Column, action];
            value += Alpha * (target - value);
            // The agent acts on the average of both tables (the base class's table)
            SetQ(state, action, 0.5f * (tableA[state.Row, state.Column, action] + tableB[state.Row, state.Column, action]));

            return result.Terminal ? -1 : EpsilonGreedy(result.State);
        }

        int BestIn(float[,,] table, GridPos p)
        {
            int chosen = -1;
            float best = float.NegativeInfinity;
            for (int a = 0; a < GridWorld.ActionCount; a++)
            {
                if (!World.CanMove(p, a)) continue;
                float v = table[p.Row, p.Column, a];
                if (v > best)
                {
                    best = v;
                    chosen = a;
                }
            }
            return chosen;
        }

        public override void ClearCell(GridPos p)
        {
            base.ClearCell(p);
            for (int a = 0; a < GridWorld.ActionCount; a++)
            {
                tableA[p.Row, p.Column, a] = 0f;
                tableB[p.Row, p.Column, a] = 0f;
            }
        }
    }
}
