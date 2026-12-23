// Miguel Rodríguez Gallego
using System;

namespace AICookbook.BellWarden
{
    /// <summary>
    ///     What the boss has noticed about how the hero plays, from the same old pictures it fights with. Old habits fade.
    ///     The answers it gives are limited: it leans its aim and holds some blows, it never reads a button.
    /// </summary>
    public sealed class Habits
    {
        const float Keep = 0.93f;
        float left, right, away, early, timely, heals, healAt, greedy, calm, blocked, open;
        HeroState last;
        int lastT, combo;

        /// <summary> Positive: rolls to their left; negative: to their right. From -1 to 1 </summary>
        public float Side => (left - right) / (left + right + away + 2f);
        /// <summary> Share of rolls that go away from the boss </summary>
        public float Away => away / (left + right + away + 2f);
        /// <summary> Share of rolls started long before the blow </summary>
        public float Early => early / (early + timely + 2f);
        /// <summary> Distance at which they drink, or -1 while unknown </summary>
        public float HealDistance => heals < 0.5f ? -1f : healAt / heals;
        /// <summary> Share of openings in which they stay for more than one blow </summary>
        public float Greed => greedy / (greedy + calm + 2f);
        public float Turtle => blocked / (blocked + open + 3f);
        public int Rolls { get; private set; }

        public void Forget()
        {
            left = right = away = early = timely = heals = healAt = greedy = calm = blocked = open = 0f;
            Rolls = 0; NewFight();
        }

        public void NewFight() { last = HeroState.Free; lastT = 0; combo = 0; }

        public void Watch(Fight f)
        {
            var seen = f.Perceived;
            bool began = seen.State != last || seen.T < lastT;
            last = seen.State; lastT = seen.T;
            if (!began) return;
            V toBoss = (f.Boss.Pos - seen.Pos).Unit;
            if (seen.State == HeroState.Roll)
            {
                Rolls++;
                left *= Keep; right *= Keep; away *= Keep;
                float side = V.Cross(toBoss, seen.RollDir), ahead = V.Dot(toBoss, seen.RollDir);
                if (side > 0.6f) left++; else if (side < -0.6f) right++; else if (ahead < 0f) away++;
                // How long before the blow did they move?
                int to = int.MaxValue;
                foreach (var h in f.Hazards) if (h.Live && !h.Spent && h.At >= f.Tick - 20) to = Math.Min(to, h.At - f.Tick + Fight.ReactionTicks);
                if (to != int.MaxValue) { early *= Keep; timely *= Keep; if (to > 21) early++; else timely++; }
            }
            else if (seen.State == HeroState.Heal)
            {
                heals = heals * 0.8f + 1f;
                healAt = healAt * 0.8f + (f.Boss.Pos - seen.Pos).Length;
            }
            else if (seen.State == HeroState.Light || seen.State == HeroState.Heavy)
            {
                if (f.Boss.Move != Move.None && f.Boss.T > f.Boss.Wind || f.Boss.Reel > 0) combo++;
            }
        }

        /// <summary> A blow of the boss has ended: what did they do with the opening, and with the threat? </summary>
        public void Closed(bool wasBlocking)
        {
            if (combo > 0) { greedy *= Keep; calm *= Keep; if (combo > 1) greedy++; else calm++; }
            combo = 0;
            blocked *= Keep; open *= Keep;
            if (wasBlocking) blocked++; else open++;
        }
    }
}
