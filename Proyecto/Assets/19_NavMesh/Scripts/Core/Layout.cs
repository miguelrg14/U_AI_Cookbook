// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.NavMesh
{
    /// <summary> A convex obstacle: a shape around its centre, turned by an angle </summary>
    public class Obstacle
    {
        public Vector2 Centre;
        public float Angle;
        /// <summary> Counter-clockwise, around (0, 0) </summary>
        public readonly List<Vector2> Shape;

        public Obstacle(Vector2 centre, float angle, List<Vector2> shape)
        {
            Centre = centre;
            Angle = angle;
            Shape = shape;
        }

        public List<Vector2> World() => WorldAt(Centre, Angle);

        public List<Vector2> WorldAt(Vector2 centre, float angle)
        {
            float c = MathF.Cos(angle), s = MathF.Sin(angle);
            var points = new List<Vector2>(Shape.Count);
            foreach (Vector2 p in Shape) points.Add(centre + new Vector2(p.X * c - p.Y * s, p.X * s + p.Y * c));
            return points;
        }

        public static List<Vector2> Box(float width, float height) => new List<Vector2>
        {
            new Vector2(-width / 2f, -height / 2f), new Vector2(width / 2f, -height / 2f),
            new Vector2(width / 2f, height / 2f), new Vector2(-width / 2f, height / 2f),
        };

        public static List<Vector2> Regular(int sides, float radius)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < sides; i++)
            {
                float a = MathF.PI * 2f * i / sides + MathF.PI / sides;
                points.Add(new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius);
            }
            return points;
        }
    }

    /// <summary> The floor, its obstacles and the agent's radius: everything the mesh is built from </summary>
    public class Layout
    {
        public const float MinX = -16f, MinY = -9f, MaxX = 16f, MaxY = 9f;
        /// <summary> Grown obstacles must stay this far apart, and from the walls, so the free space stays one piece with holes </summary>
        public const float Gap = 0.15f;

        public readonly List<Obstacle> Obstacles = new List<Obstacle>();
        public float Radius = 0.4f;
        public bool Delaunay = true, Merge = true;

        public NavigationMesh Build()
        {
            var shapes = new List<IReadOnlyList<Vector2>>();
            foreach (Obstacle o in Obstacles) shapes.Add(o.World());
            return new NavigationMesh(MinX, MinY, MaxX, MaxY, shapes, Radius, Delaunay, Merge);
        }

        /// <summary> Could obstacle <paramref name="index"/> be at this centre and angle, with this agent radius? </summary>
        public bool Fits(int index, Vector2 centre, float angle, float radius)
        {
            List<Vector2> grown = Geometry.Inflate(Obstacles[index].WorldAt(centre, angle), radius);
            foreach (Vector2 p in grown)
            {
                if (p.X < MinX + radius + Gap || p.X > MaxX - radius - Gap || p.Y < MinY + radius + Gap || p.Y > MaxY - radius - Gap) return false;
            }
            for (int i = 0; i < Obstacles.Count; i++)
            {
                if (i == index) continue;
                if (Geometry.ConvexOverlap(grown, Geometry.Inflate(Obstacles[i].World(), radius), Gap)) return false;
            }
            return true;
        }

        /// <summary> Does every obstacle fit with this agent radius? </summary>
        public bool AllFit(float radius)
        {
            for (int i = 0; i < Obstacles.Count; i++)
                if (!Fits(i, Obstacles[i].Centre, Obstacles[i].Angle, radius)) return false;
            return true;
        }

        public static Layout Default()
        {
            var layout = new Layout();
            void Add(float x, float y, float degrees, List<Vector2> shape) =>
                layout.Obstacles.Add(new Obstacle(new Vector2(x, y), degrees * MathF.PI / 180f, shape));
            Add(-11f, 4.5f, 0f, Obstacle.Box(3f, 5f));
            Add(-10.5f, -4.5f, 20f, Obstacle.Regular(6, 2f));
            Add(-5f, 0.5f, 0f, Obstacle.Box(1f, 11f));
            Add(0.5f, 5.5f, -15f, Obstacle.Box(5f, 1.2f));
            Add(0f, -4f, 0f, Obstacle.Regular(3, 2.2f));
            Add(1.5f, 1.2f, 45f, Obstacle.Box(2.2f, 2.2f));
            Add(6f, -1f, 0f, Obstacle.Box(1f, 12f));
            Add(10.5f, 5f, 10f, Obstacle.Regular(5, 1.8f));
            Add(11f, -4.5f, -30f, Obstacle.Box(4.5f, 1.4f));
            Add(13f, 0.8f, 0f, Obstacle.Regular(8, 1.1f));
            return layout;
        }
    }
}
