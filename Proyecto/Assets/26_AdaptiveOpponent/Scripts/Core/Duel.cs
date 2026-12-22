// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.AdaptiveOpponent
{
    /// <summary> A strike catches a feint, a feint fools a parry and a parry stops a strike </summary>
    public enum Act { Strike, Parry, Feint }

    public static class Fence
    {
        /// <summary> What beats it </summary>
        public static Act Counter(Act a) => a == Act.Strike ? Act.Parry : a == Act.Parry ? Act.Feint : Act.Strike;
        /// <summary> What it beats </summary>
        public static Act Prey(Act a) => a == Act.Strike ? Act.Feint : a == Act.Parry ? Act.Strike : Act.Parry;
        /// <summary> 1 if the first wins, -1 if the second does </summary>
        public static int Result(Act mine, Act theirs) => mine == theirs ? 0 : Counter(theirs) == mine ? 1 : -1;
    }

    /// <summary> Every exchange so far, seen from the one who learns: what they did and what I did </summary>
    public sealed class History
    {
        public readonly List<Act> Theirs = new List<Act>(), Mine = new List<Act>();
        public int Count => Theirs.Count;
        public void Add(Act theirs, Act mine) { Theirs.Add(theirs); Mine.Add(mine); }
        public void Clear() { Theirs.Clear(); Mine.Clear(); }
    }

    /// <summary> One way of guessing what comes next: looks at the present, finds the same in the past, says what followed </summary>
    public abstract class Habit
    {
        public readonly string Name;
        public readonly float[] Guess = { 1f / 3f, 1f / 3f, 1f / 3f };
        /// <summary> How much of the past is kept at each exchange </summary>
        public float Keep = 0.96f;
        readonly Dictionary<int, float[]> seen = new Dictionary<int, float[]>();

        protected Habit(string name) { Name = name; }

        /// <summary> A number for the situation just before the exchange <paramref name="i"/>; negative if there is not enough past </summary>
        protected abstract int Situation(History h, int i);

        public void Predict(History h)
        {
            int s = Situation(h, h.Count);
            if (s < 0 || !seen.TryGetValue(s, out var counts)) { Guess[0] = Guess[1] = Guess[2] = 1f / 3f; return; }
            const float doubt = 0.6f; // as if each act had been seen a bit already
            float sum = counts[0] + counts[1] + counts[2] + 3f * doubt;
            for (int a = 0; a < 3; a++) Guess[a] = (counts[a] + doubt) / sum;
        }

        /// <summary> The last exchange has just been added to the history </summary>
        public void Learn(History h)
        {
            int s = Situation(h, h.Count - 1);
            if (s < 0) return;
            if (!seen.TryGetValue(s, out var counts)) seen[s] = counts = new float[3];
            // Old times fade only when the same situation comes back
            for (int a = 0; a < 3; a++) counts[a] *= Keep;
            counts[(int)h.Theirs[h.Count - 1]] += 1f;
        }

        public void Forget() { seen.Clear(); Guess[0] = Guess[1] = Guess[2] = 1f / 3f; }
    }

    sealed class Favourite : Habit
    {
        public Favourite() : base("Favourite act") { }
        protected override int Situation(History h, int i) => 0;
    }

    /// <summary> What follows their last acts </summary>
    sealed class Sequence : Habit
    {
        readonly int length;
        public Sequence(int length) : base(length == 1 ? "After their last act" : $"After their last {length}") { this.length = length; }
        protected override int Situation(History h, int i)
        {
            if (i < length) return -1;
            int s = 0;
            for (int k = 1; k <= length; k++) s = s * 3 + (int)h.Theirs[i - k];
            return s;
        }
    }

    /// <summary> What they do after I do something </summary>
    sealed class Reaction : Habit
    {
        readonly int length;
        public Reaction(int length) : base(length == 1 ? "Answer to my act" : $"Answer to my last {length}") { this.length = length; }
        protected override int Situation(History h, int i)
        {
            if (i < length) return -1;
            int s = 0;
            for (int k = 1; k <= length; k++) s = s * 3 + (int)h.Mine[i - k];
            return s;
        }
    }

    /// <summary> Winners repeat and losers change: their last act and how it went </summary>
    sealed class Mood : Habit
    {
        public Mood() : base("After winning or losing") { }
        protected override int Situation(History h, int i) => i < 1 ? -1 : (int)h.Theirs[i - 1] * 3 + (int)h.Mine[i - 1];
    }

    /// <summary>
    ///     An opponent that learns how you play. Several simple habits guess at once; those that have been right lately are
    ///     listened to. Then it plays what beats the guess, as often as its skill says.
    /// </summary>
    public sealed class Mind
    {
        public readonly Habit[] Habits = { new Favourite(), new Sequence(1), new Sequence(2), new Sequence(3), new Sequence(4), new Reaction(1), new Reaction(2), new Mood() };
        public readonly float[] Trust;
        public readonly float[] Guess = { 1f / 3f, 1f / 3f, 1f / 3f };
        public readonly History Past = new History();
        readonly Random random;

        /// <summary> 1: always uses what it knows. 0: plays at random. -1: loses on purpose </summary>
        public float Skill = 1f;
        /// <summary> Moves its skill so that the other one wins the share wanted </summary>
        public bool Adapts;
        public float Wanted = 0.5f;
        /// <summary> How fast it stops trusting a habit that was right long ago. 1: never </summary>
        public float Memory = 0.93f;

        public Mind(int seed)
        {
            random = new Random(seed);
            Trust = new float[Habits.Length];
            Forget();
        }

        public void Forget()
        {
            foreach (var h in Habits) h.Forget();
            for (int i = 0; i < Trust.Length; i++) Trust[i] = 1f / Trust.Length;
            Past.Clear();
            Think();
        }

        void Think()
        {
            Guess[0] = Guess[1] = Guess[2] = 0f;
            for (int i = 0; i < Habits.Length; i++)
            {
                Habits[i].Predict(Past);
                for (int a = 0; a < 3; a++) Guess[a] += Trust[i] * Habits[i].Guess[a];
            }
        }

        /// <summary> What the act is worth on average against the guess: wins minus losses </summary>
        public float Worth(Act mine) => Guess[(int)Fence.Prey(mine)] - Guess[(int)Fence.Counter(mine)];

        public Act Best()
        {
            Act best = Act.Strike;
            foreach (Act a in new[] { Act.Parry, Act.Feint }) if (Worth(a) > Worth(best)) best = a;
            return best;
        }

        Act Worst()
        {
            Act worst = Act.Strike;
            foreach (Act a in new[] { Act.Parry, Act.Feint }) if (Worth(a) < Worth(worst)) worst = a;
            return worst;
        }

        /// <summary> Decides before knowing what the other one does </summary>
        public Act Choose()
        {
            float edge = Worth(Best());
            // With nothing learned it plays at random, which nobody can exploit
            float sure = Math.Clamp((edge - 0.04f) * 8f, 0f, 1f);
            if (random.NextDouble() < Math.Abs(Skill) * sure) return Skill > 0f ? Best() : Worst();
            return (Act)random.Next(3);
        }

        public void Learn(Act theirs, Act mine)
        {
            const float faith = 2.2f;
            float sum = 0f;
            for (int i = 0; i < Trust.Length; i++)
            {
                // Right guesses add up and old ones fade: yesterday's best habit must keep earning it
                Trust[i] = MathF.Pow(Trust[i], Memory) * MathF.Exp(faith * (Habits[i].Guess[(int)theirs] - 1f / 3f));
                sum += Trust[i];
            }
            for (int i = 0; i < Trust.Length; i++) Trust[i] = Math.Max(1e-6f, Trust[i] / sum);
            Past.Add(theirs, mine);
            foreach (var h in Habits) h.Learn(Past);
            if (Adapts)
            {
                int won = Fence.Result(theirs, mine);
                if (won != 0) Skill = Math.Clamp(Skill + 0.07f * ((won > 0 ? 1f : 0f) - Wanted), -1f, 1f);
            }
            Think();
        }
    }

    public enum Style { You, Random, Fan, Loop, Stubborn, Copycat, Thinker, Changing }

    /// <summary> Ways of playing that people fall into, to let the opponent learn from somebody </summary>
    public sealed class Bot
    {
        public Style Style;
        readonly Random random;
        static readonly Act[] Song = { Act.Strike, Act.Strike, Act.Parry, Act.Feint, Act.Parry };
        public Bot(Style style, int seed) { Style = style; random = new Random(seed); }

        public Style Playing(History h) => Style != Style.Changing ? Style : (Style)((int)Style.Fan + h.Count / 60 % 5);

        /// <summary> The history is the opponent's: Theirs are this bot's acts </summary>
        public Act Choose(History h)
        {
            Act any = (Act)random.Next(3);
            if (random.NextDouble() < 0.15) return any; // nobody is a machine
            int n = h.Count;
            switch (Playing(h))
            {
                case Style.Fan: return random.NextDouble() < 0.5 ? Act.Strike : any;
                case Style.Loop: return Song[n % Song.Length];
                case Style.Stubborn:
                    if (n == 0) return any;
                    int went = Fence.Result(h.Theirs[n - 1], h.Mine[n - 1]);
                    return went > 0 ? h.Theirs[n - 1] : went < 0 ? Fence.Counter(h.Mine[n - 1]) : any;
                case Style.Copycat: return n == 0 ? any : h.Mine[n - 1];
                case Style.Thinker:
                    var c = new int[3];
                    for (int i = Math.Max(0, n - 12); i < n; i++) c[(int)h.Mine[i]]++;
                    int most = c[0] >= c[1] && c[0] >= c[2] ? 0 : c[1] >= c[2] ? 1 : 2;
                    return Fence.Counter((Act)most);
                default: return any;
            }
        }
    }
}
