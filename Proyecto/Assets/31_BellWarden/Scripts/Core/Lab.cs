// Miguel Rodríguez Gallego
using System;

namespace AICookbook.BellWarden
{
    /// <summary> Keeps the fight near a wanted win rate by changing the tempo between fights, never the damage </summary>
    public sealed class Director
    {
        public float Tempo = 0.5f;
        /// <summary> Share of the fights the hero should win </summary>
        public float Target = 0.5f;
        public int Fights { get; private set; }

        public void After(bool heroWon)
        {
            float step = Math.Max(0.06f, 0.28f / (1f + Fights * 0.2f));
            Tempo = Math.Max(0f, Math.Min(1f, Tempo + step * ((heroWon ? 1f : 0f) - Target)));
            Fights++;
        }

        public void Reset() { Tempo = 0.5f; Fights = 0; }
    }

    /// <summary> Runs one fight with a stand-in hero </summary>
    public static class Arena
    {
        public static void Play(Fight f, Bot bot, int seed, bool keepHabits = true)
        {
            f.Reset(seed, keepHabits);
            bot.Reset(seed);
            while (f.Winner == 0) f.Step(bot.Act(f));
        }

        /// <summary>
        ///     A minute and a half of a hero that only defends and cannot die, a third in each phase. Every blow that
        ///     lands on an ideal one of these could not be avoided.
        /// </summary>
        public static int Defend(Fight f, Bot bot, int seed)
        {
            f.Reset(seed, false);
            bot.Reset(seed);
            const int third = 30 * Fight.Second;
            for (int i = 0; i < 3 * third; i++)
            {
                if (i == third) f.Boss.Hp = Boss.MaxHp * 0.6f;
                if (i == 2 * third) f.Boss.Hp = Boss.MaxHp * 0.3f;
                f.Hero.Hp = Hero.MaxHp;
                f.Step(bot.Act(f));
            }
            return f.Record.Landed;
        }
    }

    /// <summary> The sum of many fights </summary>
    public sealed class Tally
    {
        public int Fights, Wins, Landed, Unfair, Ticks;
        public float Taken, Tempo;
        public readonly int[] Used = new int[MoveDef.Count];
        public readonly float[] Damage = new float[MoveDef.Count];

        public void Clear()
        {
            Fights = Wins = Landed = Unfair = Ticks = 0; Taken = Tempo = 0f;
            Array.Clear(Used, 0, Used.Length); Array.Clear(Damage, 0, Damage.Length);
        }

        public void Add(Fight f)
        {
            var r = f.Record;
            Fights++; if (f.Winner > 0) Wins++;
            Landed += r.Landed; Unfair += r.Unfair; Ticks += r.Ticks; Taken += r.Taken; Tempo += f.Tempo;
            for (int i = 0; i < MoveDef.Count; i++) { Used[i] += r.Used[i]; Damage[i] += r.Damage[i]; }
        }

        public float WinRate => Fights == 0 ? 0f : Wins / (float)Fights;
        public float UnfairShare => Landed == 0 ? 0f : Unfair / (float)Landed;
        public float DamagePerMinute => Ticks == 0 ? 0f : Taken / (Ticks / 3600f);
        public float HitsPerMinute => Ticks == 0 ? 0f : Landed / (Ticks / 3600f);
        public float Seconds => Fights == 0 ? 0f : Ticks / 60f / Fights;
        public float MeanTempo => Fights == 0 ? 0f : Tempo / Fights;
        public int Attacks { get { int n = 0; foreach (int u in Used) n += u; return n; } }
        /// <summary> Share of the attacks that hurt </summary>
        public float Accuracy => Attacks == 0 ? 0f : Landed / (float)Attacks;

        /// <summary> Variety of the attacks chosen, in bits </summary>
        public float Entropy
        {
            get
            {
                float all = Attacks, h = 0f;
                foreach (int u in Used) if (u > 0) h -= u / all * (float)Math.Log(u / all, 2.0);
                return h;
            }
        }
    }

    /// <summary> Hundreds of fights: each kind of boss against each stand-in, one fight at a time so that a frame can stop anywhere </summary>
    public sealed class Lab
    {
        public static readonly string[] Bosses = { "Bell Warden", "Picks at random", "No learning", "No attack budget", "No human delay", "No wind-ups", "With director" };
        /// <summary> Three levels, the one with a habit, and the one that only defends </summary>
        public const int Columns = 5, Habit = 3, Guard = 4;

        public readonly Tally[,] Table = new Tally[Bosses.Length, Columns];
        readonly int perCell, guards;
        readonly Fight fight = new Fight();
        readonly Bot bot = new Bot(Player.Novice, 1);
        readonly Director director = new Director();
        int row, column, index;
        public int Done { get; private set; }

        public Lab(int perCell)
        {
            this.perCell = perCell;
            guards = Math.Max(2, perCell / 8);
            fight.Brain.Tracing = false;
            for (int b = 0; b < Bosses.Length; b++) for (int c = 0; c < Columns; c++) Table[b, c] = new Tally();
        }

        public int Total => Bosses.Length * (4 * perCell + guards);
        public bool Finished => row >= Bosses.Length;

        public static Switches Of(int boss)
        {
            var s = Switches.All;
            if (boss == 1) { s.Random = true; s.Learns = false; }
            else if (boss == 2) s.Learns = false;
            else if (boss == 3) s.Budget = false;
            else if (boss == 4) s.Delay = false;
            else if (boss == 5) s.Telegraphs = false;
            else if (boss == 6) s.Director = true;
            return s;
        }

        /// <summary> One more fight </summary>
        public void Step()
        {
            if (Finished) return;
            fight.On = Of(row);
            bot.Player = column == Habit ? Player.Predictable : column == Guard ? Player.Guard : Player.Levels[column];
            var tally = Table[row, column];
            if (column == Guard)
            {
                fight.Tempo = 0.5f;
                Arena.Defend(fight, bot, 700 + index);
                tally.Add(fight);
            }
            else
            {
                if (index == 0)
                {
                    director.Reset();
                    // The director takes a few fights to find the tempo: those are played and not counted
                    if (fight.On.Director)
                        for (int k = 0; k < 16; k++) { fight.Tempo = director.Tempo; Arena.Play(fight, bot, 5000 + k, k > 0); director.After(fight.Winner > 0); }
                }
                fight.Tempo = fight.On.Director ? director.Tempo : 0.5f;
                Arena.Play(fight, bot, 100 + index, index > 0);
                if (fight.On.Director) director.After(fight.Winner > 0);
                tally.Add(fight);
            }
            Done++;
            if (++index < (column == Guard ? guards : perCell)) return;
            index = 0;
            if (++column < Columns) return;
            column = 0;
            row++;
        }
    }
}
