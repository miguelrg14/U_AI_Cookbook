// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Stealth
{
    /// <summary>
    ///     Where the intruder could be, as a probability for every walkable cell (Isla, "Probabilistic Target Tracking
    ///     and Search Using Occupancy Maps", 2006). It starts at the place the intruder was last seen; every step a part of
    ///     each cell's probability spreads to its neighbours, because the intruder may have moved; every cell a guard can
    ///     see and finds empty drops to zero, and the rest is scaled back up so it still adds up to one. The guards share
    ///     it and search the cells where the intruder is most likely to be.
    /// </summary>
    public class OccupancyMap
    {
        readonly StealthMap map;
        public float[] Probability { get; private set; }
        float[] next;
        /// <summary> Fraction of a cell's probability that moves to its neighbours per second </summary>
        public float SpreadRate = 1.2f;
        public bool Active { get; private set; }

        public OccupancyMap(StealthMap map)
        {
            this.map = map;
            Probability = new float[StealthMap.Width * StealthMap.Height];
            next = new float[Probability.Length];
        }

        /// <summary> All the probability on the cell of <paramref name="p"/> </summary>
        public void Seed(Vector2 p)
        {
            Array.Clear(Probability, 0, Probability.Length);
            if (!map.CellOf(p, out int x, out int y) || !map.Walkable(x, y)) return;
            Probability[map.Index(x, y)] = 1f;
            Active = true;
        }

        public void Stop()
        {
            Array.Clear(Probability, 0, Probability.Length);
            Active = false;
        }

        public void Spread(float dt)
        {
            if (!Active) return;
            float share = Math.Min(0.5f, SpreadRate * dt);
            Array.Clear(next, 0, next.Length);
            for (int y = 0; y < StealthMap.Height; y++)
            {
                for (int x = 0; x < StealthMap.Width; x++)
                {
                    int index = map.Index(x, y);
                    float p = Probability[index];
                    if (p <= 0f) continue;
                    int neighbours = 0;
                    if (map.Walkable(x + 1, y)) neighbours++;
                    if (map.Walkable(x - 1, y)) neighbours++;
                    if (map.Walkable(x, y + 1)) neighbours++;
                    if (map.Walkable(x, y - 1)) neighbours++;
                    if (neighbours == 0)
                    {
                        next[index] += p;
                        continue;
                    }
                    float moving = p * share, each = moving / neighbours;
                    next[index] += p - moving;
                    if (map.Walkable(x + 1, y)) next[map.Index(x + 1, y)] += each;
                    if (map.Walkable(x - 1, y)) next[map.Index(x - 1, y)] += each;
                    if (map.Walkable(x, y + 1)) next[map.Index(x, y + 1)] += each;
                    if (map.Walkable(x, y - 1)) next[map.Index(x, y - 1)] += each;
                }
            }
            (Probability, next) = (next, Probability);
        }

        /// <summary> The cells were looked at and the intruder wasn't there: they drop to zero and the rest is renormalised </summary>
        public void Clear(IEnumerable<int> seenCells)
        {
            if (!Active) return;
            foreach (int index in seenCells) Probability[index] = 0f;
            float sum = 0f;
            foreach (float p in Probability) sum += p;
            if (sum <= 1e-6f)
            {
                // Every place it could be has been looked at: nothing left to search
                Stop();
                return;
            }
            for (int i = 0; i < Probability.Length; i++) Probability[i] /= sum;
        }

        public float Sum()
        {
            float sum = 0f;
            foreach (float p in Probability) sum += p;
            return sum;
        }

        /// <summary>
        ///     Where a guard at <paramref name="from"/> should search: the most likely cell, discounted by how far it is,
        ///     and away from the cells other guards are already heading to
        /// </summary>
        public bool BestCell(Vector2 from, IReadOnlyList<Vector2> takenByOthers, out Vector2 target)
        {
            target = from;
            float best = 0f;
            for (int index = 0; index < Probability.Length; index++)
            {
                float p = Probability[index];
                if (p <= 1e-5f) continue;
                Vector2 c = map.CellCentre(index % StealthMap.Width, index / StealthMap.Width);
                bool taken = false;
                foreach (Vector2 other in takenByOthers)
                    if (Vector2.DistanceSquared(other, c) < 9f) taken = true;
                float score = p / (1f + 0.12f * Vector2.Distance(from, c)) * (taken ? 0.15f : 1f);
                if (score <= best) continue;
                best = score;
                target = c;
            }
            return best > 0f;
        }
    }
}
