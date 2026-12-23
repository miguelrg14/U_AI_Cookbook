// Miguel Rodríguez Gallego
using System;

namespace AICookbook.BellWarden
{
    /// <summary> How a stand-in hero plays </summary>
    public sealed class Player
    {
        public string Name;
        /// <summary> Ticks before it sees an announcement </summary>
        public int React;
        /// <summary> Chance of answering a threat badly </summary>
        public float Miss;
        /// <summary> Chance of answering with a parry rather than a roll, and of walking out when there is time </summary>
        public float Parry, Walk;
        /// <summary> Chance of going in when the boss gives no clear opening </summary>
        public float Daring;
        /// <summary> Never strikes or drinks: only keeps itself safe </summary>
        public bool Defends;
        public float HealBelow = 45f;
        /// <summary> Rolls by the rhythm of the attack and not by the marked ground: always left and early, or anyhow </summary>
        public bool Habit, Scattered;

        public static readonly Player Novice = new Player { Name = "Novice", React = 25, Miss = 0.26f, Parry = 0.12f, Walk = 0.35f, Daring = 0.5f, HealBelow = 40f };
        public static readonly Player Regular = new Player { Name = "Regular", React = 19, Miss = 0.14f, Parry = 0.25f, Walk = 0.55f, Daring = 0.25f };
        public static readonly Player Expert = new Player { Name = "Expert", React = 15, Miss = 0.05f, Parry = 0.5f, Walk = 0.7f, Daring = 0.1f };
        public static readonly Player Guard = new Player { Name = "Guard", React = 15, Parry = 1f, Defends = true };
        public static readonly Player Ideal = new Player { Name = "Ideal", React = 15, Miss = 0f, Parry = 1f, Walk = 0.5f, Daring = 0f, HealBelow = 55f };
        public static readonly Player Predictable = new Player { Name = "One habit", React = 15, Miss = 0.04f, Daring = 0.2f, Habit = true };
        public static readonly Player Scatter = new Player { Name = "No habit", React = 15, Miss = 0.04f, Daring = 0.2f, Scattered = true };
        public static readonly Player[] Levels = { Novice, Regular, Expert };
    }

    /// <summary> A stand-in hero: it sees only what is shown, a little late, and presses the same buttons </summary>
    public sealed class Bot
    {
        enum Plan { Nothing, Walk, Roll, Parry }

        public Player Player;
        readonly Dice dice = new Dice(1);
        readonly int[] known = new int[16], lead = new int[16];
        readonly Plan[] plans = new Plan[16];
        readonly float[] side = new float[16];
        int combo, wanting;
        bool raised;

        public Bot(Player player, int seed) { Player = player; Reset(seed); }

        public void Reset(int seed)
        {
            dice.Reset(seed * 17 + 3);
            for (int i = 0; i < known.Length; i++) known[i] = -1;
            combo = wanting = 0; raised = false;
        }

        void Think(int i, Hazard h)
        {
            known[i] = h.Id;
            bool rhythm = Player.Habit || Player.Scattered;
            side[i] = Player.Habit ? 1f : dice.Chance(0.5f) ? 1f : -1f;
            if (Player.Habit) { plans[i] = Plan.Roll; lead[i] = 26; }
            else if (Player.Scattered) { plans[i] = Plan.Roll; lead[i] = 6 + (int)(dice.Next() * 30f); }
            else
            {
                plans[i] = dice.Chance(Player.Walk) ? Plan.Walk : dice.Chance(Player.Parry) ? Plan.Parry : Plan.Roll;
                lead[i] = plans[i] == Plan.Parry ? 6 : 12;
            }
            if (!dice.Chance(Player.Miss)) return;
            if (dice.Chance(0.4f)) plans[i] = Plan.Nothing;
            else { lead[i] = dice.Chance(0.5f) ? 34 : 1; if (!rhythm) plans[i] = Plan.Roll; }
        }

        /// <summary> Which way is out, and how far </summary>
        static float Way(Hazard h, V at, out V way)
        {
            V d = at - h.From;
            if (h.Shape == Shape.Line)
            {
                float across = V.Cross(h.Along, d);
                way = h.Along.Turned((float)Math.PI / 2f) * (across >= 0f ? 1f : -1f);
                return h.Half + Hazard.Body - Math.Abs(across);
            }
            way = d.Unit;
            return h.Shape == Shape.Wave ? 99f : h.Range + Hazard.Body - d.Length;
        }

        public Orders Act(Fight f)
        {
            var o = new Orders();
            var hero = f.Hero;
            var boss = f.Boss;
            V to = boss.Pos - hero.Pos;
            float dist = to.Length;
            V toward = to.Unit;

            int soonest = -1, when = int.MaxValue;
            for (int i = 0; i < f.Hazards.Length; i++)
            {
                var h = f.Hazards[i];
                if (!h.Live || h.Spent || f.Tick < h.Born + Player.React) continue;
                if (known[i] != h.Id) Think(i, h);
                int t = h.TicksTo(hero.Pos, f.Tick);
                if (t < 0) continue;
                // By rhythm: the blow is expected when it usually comes
                if ((Player.Habit || Player.Scattered) && h.Shape != Shape.Wave && boss.Delayed && h.Move == boss.Move) t = Math.Max(0, t - 20);
                if (t < when) { when = t; soonest = i; }
            }

            bool danger = soonest >= 0 && plans[soonest] != Plan.Nothing;
            if (danger)
            {
                var h = f.Hazards[soonest];
                var plan = plans[soonest];
                float out_ = Way(h, hero.Pos, out V way);
                if (plan == Plan.Walk && (hero.State != HeroState.Free || out_ / Hero.Speed > when - 5 || (hero.Pos + way * out_).Length > Fight.Arena - 0.3f))
                {
                    // No time to walk: answer it another way
                    if (when <= 14) plan = dice.Chance(Player.Parry) ? Plan.Parry : Plan.Roll;
                    lead[soonest] = plan == Plan.Parry ? 6 : 12;
                }
                switch (plan)
                {
                    case Plan.Walk: o.Move = way; break;
                    case Plan.Parry:
                        if (when <= lead[soonest]) o.Block = true;
                        break;
                    case Plan.Roll:
                        if (when <= lead[soonest] && !raised)
                        {
                            o.Roll = true;
                            V left = toward.Turned((float)Math.PI / 2f);
                            if (Player.Habit) o.Move = left;
                            else if (Player.Scattered) o.Move = left.Turned(dice.Range(-1.8f, 1.8f)) * side[soonest];
                            else o.Move = (way + left * (0.4f * side[soonest])).Unit;
                            if ((hero.Pos + o.Move * 3f).Length > Fight.Arena) o.Move = (o.Move - hero.Pos.Unit * 1.2f).Unit;
                            // A habit is one roll, not a second one to put it right
                            if ((Player.Habit || Player.Scattered) && hero.State == HeroState.Free && hero.Stamina >= 1f) plans[soonest] = Plan.Nothing;
                        }
                        break;
                }
                raised = o.Roll;
                if (when < 40 || plan == Plan.Walk) return o;
            }
            raised = false;
            if (Player.Defends)
            {
                // Moves only while nothing is announced, now near and now far, so that every attack gets its turn
                foreach (var h in f.Hazards) if (h.Live && !h.Spent && f.Tick <= h.End) return o;
                float keep = f.Tick / (8 * Fight.Second) % 2 == 0 ? 2.8f : 7f;
                if (dist > keep + 0.5f) o.Move = toward; else if (dist < keep - 0.5f) o.Move = (toward * -1f - hero.Pos.Unit * (hero.Pos.Length > 8f ? 1.3f : 0f)).Unit;
                return o;
            }

            bool open = boss.Reel > 0 || boss.Change == 0 && (boss.Move == Move.None || boss.T > boss.Wind + MoveDef.Of(boss.Move).Active);
            int room = boss.Reel > 0 ? boss.Reel : boss.Move == Move.None ? 30 : boss.Length - boss.T + 20;
            if (hero.Hp < Player.HealBelow && hero.Flasks > 0)
            {
                // One habit: always drinks at the same distance
                float keep = Player.Habit ? 6.5f : 5f;
                if (dist > keep - 0.5f || boss.Reel > 60) { if (!danger) o.Heal = true; return o; }
                o.Move = (toward * -1f - hero.Pos.Unit * (hero.Pos.Length > 9f ? 1.3f : 0f)).Unit;
                return o;
            }
            float reach = Boss.Radius + 1.35f;
            if (wanting > 0) wanting--;
            else if (dice.Chance(Player.Daring / 30f)) wanting = 40;
            bool go = open && room > Hero.LightHit + 6 || wanting > 0;
            if (!go)
            {
                // Waits near, ready
                if (dist > 4.6f) o.Move = toward; else if (dist < 2.6f) o.Move = toward * -1f;
                return o;
            }
            if (dist > reach) { o.Move = toward; return o; }
            if (hero.Stamina > 30f && (room > Hero.HeavyHit + 14 || boss.Reel > 30) && !o.Block) o.Heavy = true;
            else if (hero.Stamina > 12f) o.Light = true;
            return o;
        }
    }
}
