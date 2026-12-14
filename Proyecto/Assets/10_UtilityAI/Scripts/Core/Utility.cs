// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.UtilityAI
{
    /// <summary>
    ///     Response curve: turns an input in [0, 1] (how hungry, how close...) into how much it matters, also in [0, 1].
    ///     The shape is where the design lives: a quadratic curve ignores mild hunger and reacts strongly to starvation,
    ///     a logistic one behaves almost like a threshold.
    /// </summary>
    public readonly struct ResponseCurve
    {
        public enum Shape { Linear, Power, Logistic }

        public readonly Shape Kind;
        /// <summary> Power: exponent. Logistic: steepness. </summary>
        public readonly float K;
        /// <summary> Logistic: input where the output is 0.5 </summary>
        public readonly float Midpoint;
        /// <summary> Output 1 - f(x): for "the closer, the better" </summary>
        public readonly bool Inverted;

        public ResponseCurve(Shape kind, float k = 1f, float midpoint = 0.5f, bool inverted = false)
        {
            Kind = kind;
            K = k;
            Midpoint = midpoint;
            Inverted = inverted;
        }

        public static ResponseCurve Linear(bool inverted = false) => new ResponseCurve(Shape.Linear, inverted: inverted);
        public static ResponseCurve Power(float exponent, bool inverted = false) => new ResponseCurve(Shape.Power, exponent, inverted: inverted);
        public static ResponseCurve Logistic(float steepness, float midpoint, bool inverted = false) => new ResponseCurve(Shape.Logistic, steepness, midpoint, inverted);

        public float Evaluate(float x)
        {
            x = Clamp01(x);
            float y = Kind switch
            {
                Shape.Power => (float)Math.Pow(x, K),
                Shape.Logistic => 1f / (1f + (float)Math.Exp(-K * (x - Midpoint))),
                _ => x,
            };
            return Clamp01(Inverted ? 1f - y : y);
        }

        internal static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : float.IsNaN(v) ? 0f : v;
    }

    /// <summary> One factor of a decision: an input read from the context and the curve that scores it </summary>
    public class Consideration<TContext>
    {
        public readonly string Name;
        public readonly Func<TContext, float> Input;
        public readonly ResponseCurve Curve;

        public Consideration(string name, Func<TContext, float> input, ResponseCurve curve)
        {
            Name = name;
            Input = input;
            Curve = curve;
        }

        public float Score(TContext context) => Curve.Evaluate(Input(context));
    }

    /// <summary>
    ///     Something an agent can do, scored by multiplying its considerations: any consideration at 0 vetoes the action.
    ///     Multiplying many factors below 1 punishes actions with more considerations, so the product is corrected
    ///     with a compensation factor (Dave Mark, "Building a Better Centaur", GDC 2015).
    /// </summary>
    public class UtilityAction<TContext>
    {
        public readonly string Name;
        public readonly float Weight;
        public readonly List<Consideration<TContext>> Considerations = new List<Consideration<TContext>>();

        public UtilityAction(string name, float weight = 1f)
        {
            Name = name;
            Weight = weight;
        }

        public UtilityAction<TContext> Consider(string name, Func<TContext, float> input, ResponseCurve curve)
        {
            Considerations.Add(new Consideration<TContext>(name, input, curve));
            return this;
        }

        public float Score(TContext context) => Combine(Considerations.Count, i => Considerations[i].Score(context)) * Weight;

        /// <summary> Product of <paramref name="count"/> scores with the compensation factor </summary>
        public static float Combine(int count, Func<int, float> score)
        {
            if (count == 0) return 0f;
            float product = 1f;
            for (int i = 0; i < count; i++)
            {
                product *= score(i);
                if (product <= 0f) return 0f;
            }
            float modification = 1f - 1f / count;
            float makeUp = (1f - product) * modification;
            return product + makeUp * product;
        }
    }

    /// <summary>
    ///     Scores every action and keeps the best one. The current action gets a small bonus (inertia) so the agent
    ///     doesn't switch back and forth between two actions with almost the same score.
    ///     It holds no per-agent state, so one reasoner serves every agent of a species.
    /// </summary>
    public class Reasoner<TContext, TAction>
    {
        public readonly List<UtilityAction<TContext>> Actions = new List<UtilityAction<TContext>>();
        /// <summary> What each action of <see cref="Actions"/> is, in the same order </summary>
        public readonly List<TAction> Kinds = new List<TAction>();
        public float Inertia = 0.1f;

        public Reasoner<TContext, TAction> Add(TAction kind, UtilityAction<TContext> action)
        {
            Kinds.Add(kind);
            Actions.Add(action);
            return this;
        }

        /// <summary>
        ///     Best action for <paramref name="context"/>. Writes every score (without the inertia bonus)
        ///     to <paramref name="scores"/>, which must have one slot per action.
        /// </summary>
        public TAction Decide(TContext context, TAction current, float[] scores)
        {
            int best = 0;
            float bestScore = float.NegativeInfinity;
            var comparer = EqualityComparer<TAction>.Default;
            for (int i = 0; i < Actions.Count; i++)
            {
                float score = Actions[i].Score(context);
                scores[i] = score;
                float ranked = comparer.Equals(Kinds[i], current) ? score * (1f + Inertia) : score;
                if (ranked > bestScore)
                {
                    bestScore = ranked;
                    best = i;
                }
            }
            return Kinds[best];
        }
    }
}
