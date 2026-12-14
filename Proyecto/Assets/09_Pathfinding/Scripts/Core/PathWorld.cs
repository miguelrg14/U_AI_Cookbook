// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.Pathfinding
{
    public enum ObstacleKind { Rock, Tree, Wall }

    /// <summary> Something that blocks the way, standing on the ground </summary>
    public readonly struct ObstacleSpec
    {
        public readonly ObstacleKind Kind;
        /// <summary> Centre on the ground plane (x, z) </summary>
        public readonly Vector2 Position;
        /// <summary> Footprint along its own x and z </summary>
        public readonly Vector2 Size;
        public readonly float Height;
        /// <summary> Rotation around the vertical axis, in degrees </summary>
        public readonly float Angle;

        public ObstacleSpec(ObstacleKind kind, Vector2 position, Vector2 size, float height, float angle)
        {
            Kind = kind;
            Position = position;
            Size = size;
            Height = height;
            Angle = angle;
        }
    }

    /// <summary> Bridge where a road crosses the river: a deck from one bank to the other </summary>
    public readonly struct BridgeSpec
    {
        public readonly Vector2 From;
        public readonly Vector2 To;
        public readonly float Width;

        public BridgeSpec(Vector2 from, Vector2 to, float width)
        {
            From = from;
            To = to;
            Width = width;
        }
    }

    /// <summary>
    ///     The valley of the demo, described with functions so the same world is built every time: rolling ground, a river
    ///     with two bridges, roads, mud, a flat-topped hill with one ramp, a stone wall with a gap, a wood and some rocks.
    ///     The demo builds the meshes and colliders from it; the grid is then filled by scanning those colliders.
    /// </summary>
    public static class PathWorld
    {
        public const int Columns = 64;
        public const int Rows = 44;
        public const float WaterLevel = 0.1f;

        // Flat-topped hill: steep on every side but one, where a ramp goes down towards the east
        public static readonly Vector2 HillCentre = new Vector2(11f, 31f);
        const float HillRadius = 4.5f;
        const float HillHeight = 3f;

        static readonly Vector2[][] Roads =
        {
            new[] { new Vector2(0f, 10f), new Vector2(13f, 12f), new Vector2(26f, 9f), new Vector2(46f, 12f), new Vector2(52f, 15.5f), new Vector2(64f, 18f) },
            new[] { new Vector2(26f, 9f), new Vector2(25f, 22f), new Vector2(27f, 34f) },
            new[] { new Vector2(24f, 44f), new Vector2(27f, 34f), new Vector2(46f, 33f), new Vector2(58f, 40f), new Vector2(64f, 41f) },
        };

        // Mud: centre and radii of each ellipse
        static readonly (Vector2 centre, Vector2 radius)[] Mud =
        {
            (new Vector2(44f, 24f), new Vector2(4.5f, 3.5f)),
            (new Vector2(8f, 18f), new Vector2(3.5f, 3f)),
            (new Vector2(56f, 24f), new Vector2(3f, 3.5f)),
        };

        public static readonly Vector2[] Spawns =
        {
            new Vector2(3f, 5f), new Vector2(3f, 12.5f), new Vector2(4f, 21f), new Vector2(4f, 27f), new Vector2(10f, 31f),
        };

        public static readonly Vector2 DefaultGoal = new Vector2(60f, 34f);

        public static readonly ObstacleSpec[] Obstacles;
        public static readonly BridgeSpec[] Bridges;

        static PathWorld()
        {
            Bridges = BuildBridges();
            Obstacles = BuildObstacles();
        }

        /// <summary> x of the middle of the river at depth <paramref name="z"/> </summary>
        public static float RiverX(float z) => 36f + 2.5f * Mathf.Sin(z * 0.2f);

        /// <summary> Height of the ground at (x, z), without bridges or obstacles </summary>
        public static float Height(float x, float z)
        {
            float h = 1f
                      + 0.45f * Mathf.Sin(x * 0.16f + 0.5f) * Mathf.Cos(z * 0.21f)
                      + 0.3f * Mathf.Sin(x * 0.07f - z * 0.09f + 1.3f);

            // A round hill in the south-east, gentle enough to walk over
            float hx = x - 57f, hz = z - 8f;
            h += 2f * Mathf.Exp(-(hx * hx + hz * hz) / 30f);

            // The flat-topped hill: the slope is spread over 0.9 m on its sides and over 10.5 m on the ramp
            Vector2 offset = new Vector2(x, z) - HillCentre;
            float distance = offset.magnitude;
            float towardsEast = distance > 1e-4f ? offset.x / distance : 0f;
            float ramp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.97f, towardsEast));
            float edge = Mathf.Lerp(0.9f, 10.5f, ramp);
            h += HillHeight * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HillRadius, HillRadius + edge, distance)));

            // River bed
            float river = Mathf.Abs(x - RiverX(z));
            h -= 1.7f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 3.4f, river)));
            return h;
        }

        /// <summary> What the ground is made of at (x, z), without bridges </summary>
        public static Region RegionAt(float x, float z)
        {
            if (Height(x, z) < WaterLevel) return Region.Water;
            if (RoadDistance(x, z) < 1.05f) return Region.Road;
            foreach (var (centre, radius) in Mud)
            {
                float dx = (x - centre.x) / radius.x, dz = (z - centre.y) / radius.y;
                if (dx * dx + dz * dz < 1f) return Region.Mud;
            }
            return Region.Grass;
        }

        /// <summary> Distance from (x, z) to the middle of the nearest road </summary>
        public static float RoadDistance(float x, float z)
        {
            var point = new Vector2(x, z);
            float best = float.MaxValue;
            foreach (Vector2[] road in Roads)
                for (int i = 1; i < road.Length; i++)
                    best = Mathf.Min(best, SegmentDistance(point, road[i - 1], road[i]));
            return best;
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary> A bridge wherever a road segment crosses the middle of the river </summary>
        static BridgeSpec[] BuildBridges()
        {
            var bridges = new List<BridgeSpec>();
            foreach (Vector2[] road in Roads)
            {
                for (int i = 1; i < road.Length; i++)
                {
                    Vector2 a = road[i - 1], b = road[i];
                    float sideA = a.x - RiverX(a.y), sideB = b.x - RiverX(b.y);
                    if (Mathf.Sign(sideA) == Mathf.Sign(sideB)) continue;

                    // Bisection for the crossing point
                    float lo = 0f, hi = 1f;
                    for (int k = 0; k < 30; k++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        Vector2 m = Vector2.Lerp(a, b, mid);
                        if (Mathf.Sign(m.x - RiverX(m.y)) == Mathf.Sign(sideA)) lo = mid; else hi = mid;
                    }
                    Vector2 centre = Vector2.Lerp(a, b, lo);
                    Vector2 direction = (b - a).normalized;
                    bridges.Add(new BridgeSpec(centre - direction * 4.6f, centre + direction * 4.6f, 2.6f));
                }
            }
            return bridges.ToArray();
        }

        static ObstacleSpec[] BuildObstacles()
        {
            var obstacles = new List<ObstacleSpec>();

            // Stone wall along x = 50 with a gap where the southern road goes through
            const float wallX = 50f;
            AddWall(obstacles, wallX, 3f, 12.6f, 3);
            AddWall(obstacles, wallX, 16.1f, 29f, 4);

            var random = new System.Random(9);

            // A wood west of the river, cut by the north-south road
            for (int tries = 0, placed = 0; placed < 26 && tries < 2000; tries++)
            {
                var p = new Vector2(Range(random, 14f, 32f), Range(random, 13f, 28f));
                if (!Free(p, obstacles, 2f, 2.2f)) continue;
                obstacles.Add(new ObstacleSpec(ObstacleKind.Tree, p, new Vector2(0.9f, 0.9f), Range(random, 3f, 4.2f), Range(random, 0f, 360f)));
                placed++;
            }

            // Rocks scattered over the whole valley
            for (int tries = 0, placed = 0; placed < 12 && tries < 2000; tries++)
            {
                var p = new Vector2(Range(random, 2f, Columns - 2f), Range(random, 2f, Rows - 2f));
                if (!Free(p, obstacles, 3f, 2.6f)) continue;
                float size = Range(random, 1f, 2f);
                obstacles.Add(new ObstacleSpec(ObstacleKind.Rock, p, new Vector2(size, size * Range(random, 0.7f, 1.2f)), size * 0.8f, Range(random, 0f, 360f)));
                placed++;
            }
            return obstacles.ToArray();
        }

        static void AddWall(List<ObstacleSpec> obstacles, float x, float fromZ, float toZ, int pieces)
        {
            float length = (toZ - fromZ) / pieces;
            for (int i = 0; i < pieces; i++)
            {
                float z = fromZ + length * (i + 0.5f);
                obstacles.Add(new ObstacleSpec(ObstacleKind.Wall, new Vector2(x, z), new Vector2(0.8f, length), 2f, 0f));
            }
        }

        /// <summary> Whether an obstacle can go at <paramref name="p"/>: off roads, the river, the hill, the spawns and the goal </summary>
        static bool Free(Vector2 p, List<ObstacleSpec> placed, float roadClearance, float spacing)
        {
            if (RoadDistance(p.x, p.y) < roadClearance) return false;
            if (Mathf.Abs(p.x - RiverX(p.y)) < 4.5f) return false;
            if (Vector2.Distance(p, HillCentre) < 15f) return false;
            if (Vector2.Distance(p, DefaultGoal) < 4f) return false;
            foreach (Vector2 spawn in Spawns)
                if (Vector2.Distance(p, spawn) < 3f) return false;
            foreach (ObstacleSpec other in placed)
                if (Vector2.Distance(p, other.Position) < spacing + (other.Kind == ObstacleKind.Wall ? 1f : 0f)) return false;
            return true;
        }

        static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}
