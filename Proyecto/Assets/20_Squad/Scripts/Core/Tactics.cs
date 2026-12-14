// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Squad
{
    public enum Formation { Wedge, Line, Column }

    /// <summary> A place a soldier could stand, judged against the enemies still alive </summary>
    public struct Spot
    {
        public Vector2 Position;
        /// <summary> How many enemies it can shoot at </summary>
        public int Sees;
        /// <summary> How many of those it sees past their cover: it is on their flank </summary>
        public int Flanks;
        /// <summary> Every enemy that can shoot at it has to shoot over a low wall </summary>
        public bool Covered;
        /// <summary> Distance to the nearest enemy </summary>
        public float Nearest;
    }

    /// <summary> The squad's shared reading of the ground: where it is dangerous, where to fire from, how to stand together </summary>
    public static class Tactics
    {
        /// <summary> How much more a step in full view of one enemy costs than a safe one </summary>
        public const float DangerWeight = 8f;

        /// <summary>
        ///     For every cell, how dangerous it is to walk through: each enemy that could shoot at it adds the weight,
        ///     less if the cell is behind cover from it or the enemy is pinned down
        /// </summary>
        public static float[] Danger(Battle battle, float weight = DangerWeight)
        {
            Map map = battle.Map;
            var danger = new float[map.Columns * map.Rows];
            for (int y = 0; y < map.Rows; y++)
            for (int x = 0; x < map.Columns; x++)
            {
                if (map.Blocked(x, y)) continue;
                Vector2 p = map.CellCentre(x, y);
                float d = 0f;
                foreach (Soldier enemy in battle.Alive(battle.Defenders))
                {
                    if (!battle.CanShoot(enemy.Position, p)) continue;
                    float threat = enemy.Pinned ? 0.3f : 1f;
                    if (map.Covered(enemy.Position, p)) threat *= 0.2f;
                    d += threat;
                }
                danger[y * map.Columns + x] = d * weight;
            }
            return danger;
        }

        /// <summary> Every free spot on a 1 m grid, judged against the defenders still alive </summary>
        public static List<Spot> Spots(Battle battle)
        {
            Map map = battle.Map;
            var spots = new List<Spot>();
            for (float y = 0.5f; y < Map.Height; y += 1f)
            for (float x = 0.5f; x < Map.Width; x += 1f)
            {
                var p = new Vector2(x, y);
                if (map.Blocked(p)) continue;
                var spot = new Spot { Position = p, Covered = true, Nearest = float.MaxValue };
                foreach (Soldier enemy in battle.Alive(battle.Defenders))
                {
                    spot.Nearest = MathF.Min(spot.Nearest, Vector2.Distance(p, enemy.Position));
                    if (!battle.CanShoot(p, enemy.Position)) continue;
                    spot.Sees++;
                    if (!map.Covered(p, enemy.Position)) spot.Flanks++;
                    if (!map.Covered(enemy.Position, p)) spot.Covered = false;
                }
                spots.Add(spot);
            }
            return spots;
        }

        public static Vector2 EnemyCentre(Battle battle)
        {
            Vector2 sum = Vector2.Zero;
            int n = 0;
            foreach (Soldier enemy in battle.Alive(battle.Defenders))
            {
                sum += enemy.Position;
                n++;
            }
            return n == 0 ? new Vector2(Map.Width - 5f, Map.Height / 2f) : sum / n;
        }

        public static float PathCost(List<Vector2> path, float[] danger, Map map)
        {
            float cost = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                float length = Vector2.Distance(path[i - 1], path[i]);
                int samples = Math.Max(1, (int)(length / Map.Cell));
                for (int s = 0; s < samples; s++)
                {
                    var (x, y) = map.CellOf(Vector2.Lerp(path[i - 1], path[i], (s + 0.5f) / samples));
                    cost += length / samples * (1f + danger[y * map.Columns + x]);
                }
            }
            return cost;
        }

        // ---------------------------------------------------------------- formations

        /// <summary> Where each of four soldiers stands, in metres forward and to the left of the formation's point </summary>
        public static Vector2[] Offsets(Formation formation) => formation switch
        {
            Formation.Line => new[] { new Vector2(0f, 2.4f), new Vector2(0f, 0.8f), new Vector2(0f, -0.8f), new Vector2(0f, -2.4f) },
            Formation.Column => new[] { new Vector2(0f, 0f), new Vector2(-1.5f, 0f), new Vector2(-3f, 0f), new Vector2(-4.5f, 0f) },
            _ => new[] { new Vector2(0f, 0f), new Vector2(-1.6f, 1.6f), new Vector2(-1.6f, -1.6f), new Vector2(-3.2f, 0f) },
        };

        /// <summary> The slots of a formation in the world, with its point at anchor and facing along heading </summary>
        public static List<Vector2> Slots(Formation formation, Vector2 anchor, Vector2 heading)
        {
            Vector2 forward = heading.LengthSquared() > 1e-6f ? Vector2.Normalize(heading) : Vector2.UnitX;
            var left = new Vector2(-forward.Y, forward.X);
            var slots = new List<Vector2>();
            foreach (Vector2 o in Offsets(formation)) slots.Add(anchor + forward * o.X + left * o.Y);
            return slots;
        }

        /// <summary>
        ///     Which soldier takes which slot, so that the soldiers walk the least in all: tries every way of pairing them
        ///     (24 for four), which is plenty fast for a squad. result[i] is the slot of soldier i
        /// </summary>
        public static int[] AssignSlots(IReadOnlyList<Vector2> soldiers, IReadOnlyList<Vector2> slots)
        {
            int n = soldiers.Count;
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            int[] best = (int[])order.Clone();
            float bestCost = float.MaxValue;
            Permute(order, 0);
            return best;

            void Permute(int[] a, int k)
            {
                if (k == n)
                {
                    float cost = 0f;
                    for (int i = 0; i < n; i++) cost += Vector2.Distance(soldiers[i], slots[a[i]]);
                    if (cost < bestCost - 1e-5f)
                    {
                        bestCost = cost;
                        best = (int[])a.Clone();
                    }
                    return;
                }
                for (int i = k; i < n; i++)
                {
                    (a[k], a[i]) = (a[i], a[k]);
                    Permute(a, k + 1);
                    (a[k], a[i]) = (a[i], a[k]);
                }
            }
        }
    }
}
