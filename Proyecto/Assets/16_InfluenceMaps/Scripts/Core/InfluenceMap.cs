// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.InfluenceMaps
{
    /// <summary> Something that projects influence: a unit (by its health) or a held control point </summary>
    public struct Source
    {
        public Vector2 Position;
        public float Strength;
        public Source(Vector2 position, float strength)
        {
            Position = position;
            Strength = strength;
        }
    }

    /// <summary>
    ///     How strongly each side controls every cell. Each source spreads its strength over the cells it can walk to,
    ///     fading linearly to zero at <see cref="Reach"/> metres of walking (so influence goes round walls, not through
    ///     them). The map then moves only part of the way to the new values each update (momentum), so it remembers
    ///     where units were a moment ago and doesn't flicker. From the two sides' maps come the classic combinations:
    ///     <list type="bullet">
    ///         <item>influence: ours minus theirs, who controls the cell</item>
    ///         <item>tension: ours plus theirs, how much is going on there</item>
    ///         <item>vulnerability: tension minus |influence|, high where both sides are strong: the contested front</item>
    ///     </list>
    /// </summary>
    public class InfluenceMap
    {
        public const int Sides = 2;
        public float Reach = 7f;
        /// <summary> 0: the map jumps to the new values; close to 1: it follows them slowly </summary>
        public float Momentum = 0.6f;

        public readonly float[][] Side = { new float[TacticalGrid.Width * TacticalGrid.Height], new float[TacticalGrid.Width * TacticalGrid.Height] };
        readonly float[][] target = { new float[TacticalGrid.Width * TacticalGrid.Height], new float[TacticalGrid.Width * TacticalGrid.Height] };
        readonly TacticalGrid grid;

        public InfluenceMap(TacticalGrid grid) => this.grid = grid;

        /// <summary> Rebuilds the target of each side from its sources, and moves the map towards it </summary>
        public void Update(IReadOnlyList<Source>[] sources)
        {
            for (int s = 0; s < Sides; s++)
            {
                float[] t = target[s];
                Array.Clear(t, 0, t.Length);
                foreach (Source source in sources[s])
                {
                    float strength = source.Strength, reach = Reach;
                    grid.Spread(source.Position, reach, (index, d) => t[index] += strength * (1f - d / reach));
                }
                float[] map = Side[s];
                float follow = 1f - Math.Clamp(Momentum, 0f, 0.98f);
                for (int i = 0; i < map.Length; i++) map[i] += (t[i] - map[i]) * follow;
            }
        }

        public void Clear()
        {
            for (int s = 0; s < Sides; s++)
            {
                Array.Clear(Side[s], 0, Side[s].Length);
                Array.Clear(target[s], 0, target[s].Length);
            }
        }

        /// <summary> Positive where <paramref name="side"/> is stronger, negative where its enemy is </summary>
        public float Influence(int side, int index) => Side[side][index] - Side[1 - side][index];
        public float Tension(int index) => Side[0][index] + Side[1][index];
        public float Vulnerability(int index) => Tension(index) - Math.Abs(Side[0][index] - Side[1][index]);

        public float Own(int side, Vector2 p) => Side[side][TacticalGrid.IndexOf(p)];
        public float Enemy(int side, Vector2 p) => Side[1 - side][TacticalGrid.IndexOf(p)];

        /// <summary> Cells next to a cell controlled by the other side: the front line </summary>
        public bool IsFront(int x, int y)
        {
            int index = TacticalGrid.Index(x, y);
            float here = Influence(0, index);
            if (Tension(index) < 0.15f) return false; // where neither side is, there is no front
            if (x + 1 < TacticalGrid.Width && grid.Walkable(x + 1, y) && Math.Sign(Influence(0, index + 1)) != Math.Sign(here)) return true;
            if (y + 1 < TacticalGrid.Height && grid.Walkable(x, y + 1) && Math.Sign(Influence(0, index + TacticalGrid.Width)) != Math.Sign(here)) return true;
            return false;
        }
    }
}
