// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace AICookbook.NavMesh.Tests
{
    public class NavMeshTests
    {
        static List<Vector2> Square(float cx, float cy, float half) => new List<Vector2>
        {
            new Vector2(cx - half, cy - half), new Vector2(cx + half, cy - half),
            new Vector2(cx + half, cy + half), new Vector2(cx - half, cy + half),
        };

        static float FreeArea(NavigationMesh mesh)
        {
            float area = Geometry.SignedArea(mesh.Boundary);
            foreach (List<Vector2> obstacle in mesh.Inflated) area -= Geometry.SignedArea(obstacle);
            return area;
        }

        static IEnumerable<(Vector2 a, Vector2 b)> RandomPairs(NavigationMesh mesh, int count, int seed)
        {
            var random = new Random(seed);
            int made = 0;
            while (made < count)
            {
                var a = new Vector2(Layout.MinX + 1f + 30f * (float)random.NextDouble(), Layout.MinY + 1f + 16f * (float)random.NextDouble());
                var b = new Vector2(Layout.MinX + 1f + 30f * (float)random.NextDouble(), Layout.MinY + 1f + 16f * (float)random.NextDouble());
                if (mesh.Locate(a) < 0 || mesh.Locate(b) < 0) continue;
                made++;
                yield return (a, b);
            }
        }

        // ---------------------------------------------------------------- geometry

        [Test]
        public void Inflate_KeepsEveryPointWithinTheRadiusOutside()
        {
            List<Vector2> square = Square(0f, 0f, 1f);
            List<Vector2> grown = Geometry.Inflate(square, 0.5f);
            Assert.IsTrue(Geometry.IsConvex(grown));
            Assert.Greater(Geometry.SignedArea(grown), 0f, "still counter-clockwise");
            // Every point at the radius from the square is inside or on the grown shape
            for (int i = 0; i < 64; i++)
            {
                float angle = MathF.PI * 2f * i / 64f;
                Vector2 direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                Vector2 edge = new Vector2(Math.Clamp(direction.X * 10f, -1f, 1f), Math.Clamp(direction.Y * 10f, -1f, 1f));
                Assert.IsTrue(Geometry.InConvex(grown, edge + direction * 0.49f, 1e-3f), $"angle {angle}");
            }
            // And it doesn't grow much more than that: less than the square grown by the radius times √2
            Assert.Less(Geometry.SignedArea(grown), (2f + 2f * 0.5f * 1.42f) * (2f + 2f * 0.5f * 1.42f));
        }

        // ---------------------------------------------------------------- triangulation

        [Test]
        public void Triangulate_ASquareWithAHole_CoversExactlyTheSpaceAroundIt()
        {
            var (vertices, triangles) = Triangulator.Triangulate(Square(0f, 0f, 5f), new List<IReadOnlyList<Vector2>> { Square(1f, -1f, 1.5f) });
            float area = 0f;
            foreach (int[] t in triangles)
            {
                float a = Geometry.Cross(vertices[t[0]], vertices[t[1]], vertices[t[2]]) / 2f;
                Assert.Greater(a, 0f, "every triangle counter-clockwise and not flat");
                area += a;
                Vector2 centroid = (vertices[t[0]] + vertices[t[1]] + vertices[t[2]]) / 3f;
                Assert.IsFalse(Geometry.InConvex(Square(1f, -1f, 1.5f), centroid, -1e-4f), "a triangle inside the hole");
            }
            Assert.AreEqual(100f - 9f, area, 1e-3f);
            Assert.AreEqual(8 + 2 * 1 - 2, triangles.Count, "n + 2h - 2 triangles for n vertices in all and h holes");
        }

        [Test]
        public void Mesh_OfTheDefaultLayout_IsExactConvexAndDelaunay([Values(0.2f, 0.4f, 0.7f)] float radius)
        {
            var layout = Layout.Default();
            layout.Radius = radius;
            Assert.IsTrue(layout.AllFit(radius));
            NavigationMesh mesh = layout.Build();

            Assert.AreEqual(FreeArea(mesh), mesh.Area(), 1e-2f, "the polygons cover the free space exactly");
            for (int p = 0; p < mesh.Polygons.Count; p++) Assert.IsTrue(Geometry.IsConvex(mesh.PolygonPoints(p)), $"polygon {p}");
            Assert.Less(mesh.Polygons.Count, mesh.Triangles.Count, "merging leaves fewer pieces");

            // Delaunay: across every shared edge, the far corner is outside the circle through the triangle
            var owner = new Dictionary<(int, int), int[]>();
            foreach (int[] t in mesh.Triangles)
                for (int k = 0; k < 3; k++) owner[(t[k], t[(k + 1) % 3])] = t;
            foreach (int[] t in mesh.Triangles)
            {
                for (int k = 0; k < 3; k++)
                {
                    if (!owner.TryGetValue((t[(k + 1) % 3], t[k]), out int[] other)) continue;
                    foreach (int d in other)
                    {
                        if (d == t[0] || d == t[1] || d == t[2]) continue;
                        Assert.IsFalse(InCircle(mesh.Vertices[t[0]], mesh.Vertices[t[1]], mesh.Vertices[t[2]], mesh.Vertices[d], 1e-3),
                            "an edge that should have been flipped");
                    }
                }
            }
        }

        static bool InCircle(Vector2 a, Vector2 b, Vector2 c, Vector2 d, double tolerance)
        {
            double ax = a.X - d.X, ay = a.Y - d.Y, bx = b.X - d.X, by = b.Y - d.Y, cx = c.X - d.X, cy = c.Y - d.Y;
            double det = (ax * ax + ay * ay) * (bx * cy - cx * by) - (bx * bx + by * by) * (ax * cy - cx * ay) + (cx * cx + cy * cy) * (ax * by - bx * ay);
            return det > tolerance;
        }

        [Test]
        public void Locate_FindsThePolygon_AndNothingInsideAnObstacle()
        {
            NavigationMesh mesh = Layout.Default().Build();
            int p = mesh.Locate(new Vector2(-14f, 0f));
            Assert.GreaterOrEqual(p, 0);
            Assert.IsTrue(Geometry.InConvex(mesh.PolygonPoints(p), new Vector2(-14f, 0f)));
            Assert.AreEqual(-1, mesh.Locate(new Vector2(-5f, 0.5f)), "the middle of the long wall");
            Assert.AreEqual(-1, mesh.Locate(new Vector2(-15.9f, 0f)), "closer to the outer wall than the radius");
        }

        // ---------------------------------------------------------------- the funnel

        [Test]
        public void Funnel_StraightThroughWidePortals_GivesAStraightLine()
        {
            var portals = new List<Portal>
            {
                new Portal { Left = Vector2.Zero, Right = Vector2.Zero },
                new Portal { Left = new Vector2(2f, 2f), Right = new Vector2(2f, -2f) },
                new Portal { Left = new Vector2(4f, 2f), Right = new Vector2(4f, -2f) },
                new Portal { Left = new Vector2(6f, 0f), Right = new Vector2(6f, 0f) },
            };
            CollectionAssert.AreEqual(new[] { Vector2.Zero, new Vector2(6f, 0f) }, NavigationMesh.Funnel(portals));
        }

        [Test]
        public void Funnel_RoundACorner_BendsExactlyAtIt()
        {
            // Going right, then the corridor turns up: the path bends at the inner corner (4, 1)
            var portals = new List<Portal>
            {
                new Portal { Left = Vector2.Zero, Right = Vector2.Zero },
                new Portal { Left = new Vector2(2f, 1f), Right = new Vector2(2f, -1f) },
                new Portal { Left = new Vector2(4f, 1f), Right = new Vector2(6f, 1f) },
                new Portal { Left = new Vector2(5f, 4f), Right = new Vector2(5f, 4f) },
            };
            List<Vector2> path = NavigationMesh.Funnel(portals);
            CollectionAssert.AreEqual(new[] { Vector2.Zero, new Vector2(4f, 1f), new Vector2(5f, 4f) }, path);
        }

        // ---------------------------------------------------------------- paths on the default layout

        [Test]
        public void Paths_StayInTheFreeSpace_AndAreNearlyTheShortest()
        {
            NavigationMesh mesh = Layout.Default().Build();
            int count = 0, exact = 0;
            float ratio = 0f;
            foreach (var (a, b) in RandomPairs(mesh, 150, 3))
            {
                MeshPath path = mesh.FindPath(a, b);
                Assert.IsTrue(path.Found, $"{a} to {b}");
                Assert.AreEqual(a, path.Points[0]);
                Assert.AreEqual(b, path.Points[path.Points.Count - 1]);
                for (int i = 1; i < path.Points.Count; i++)
                    Assert.IsTrue(mesh.Visible(path.Points[i - 1], path.Points[i]), "a straight stretch through an obstacle");

                float shortest = Geometry.PathLength(mesh.ShortestPath(a, b));
                Assert.GreaterOrEqual(path.Length, shortest - 1e-3f, "shorter than the shortest?");
                Assert.LessOrEqual(path.Length, path.MidpointLength + 1e-3f, "the funnel never makes a path longer");
                count++;
                ratio += path.Length / Math.Max(shortest, 1e-3f);
                if (path.Length <= shortest * 1.001f) exact++;
            }
            Assert.Less(ratio / count, 1.01f, "on average within 1% of the shortest path");
            Assert.Greater(exact, count * 0.9f, "and nearly all of them exactly the shortest");
        }

        [Test]
        public void OneGuessAlone_IsWorse_ThanTheBestOfThree()
        {
            NavigationMesh mesh = Layout.Default().Build();
            float one = 0f, three = 0f;
            foreach (var (a, b) in RandomPairs(mesh, 150, 4))
            {
                one += mesh.FindPath(a, b, NavigationMesh.Entry.TowardsGoal).Length;
                three += mesh.FindPath(a, b).Length;
            }
            Assert.Less(three, one);
        }

        [Test]
        public void Path_ToAPointInsideAnObstacle_IsNotFound()
        {
            NavigationMesh mesh = Layout.Default().Build();
            Assert.IsFalse(mesh.FindPath(new Vector2(-14f, 0f), new Vector2(-5f, 0.5f)).Found);
        }

        [Test]
        public void Path_AroundTheLongWall_BendsAtItsEnd()
        {
            NavigationMesh mesh = Layout.Default().Build();
            // From one side of the long wall at x = -5 to the other: it has to go round one of its ends
            MeshPath path = mesh.FindPath(new Vector2(-7f, 0f), new Vector2(-3f, 0f));
            Assert.IsTrue(path.Found);
            Assert.Greater(path.Points.Count, 2);
            float shortest = Geometry.PathLength(mesh.ShortestPath(new Vector2(-7f, 0f), new Vector2(-3f, 0f)));
            Assert.AreEqual(shortest, path.Length, 0.05f);
        }

        // ---------------------------------------------------------------- layout

        [Test]
        public void Layout_RejectsObstaclesThatWouldTouch()
        {
            Layout layout = Layout.Default();
            Vector2 other = layout.Obstacles[1].Centre;
            Assert.IsFalse(layout.Fits(0, other, 0f, layout.Radius), "on top of another obstacle");
            Assert.IsFalse(layout.Fits(0, new Vector2(Layout.MaxX, 0f), 0f, layout.Radius), "through the wall");
            Assert.IsTrue(layout.Fits(0, layout.Obstacles[0].Centre, layout.Obstacles[0].Angle, layout.Radius));
            Assert.IsFalse(layout.AllFit(3f), "a huge agent closes the gaps");
        }

        [Test]
        public void Mesh_RebuildsAfterAnObstacleMoves()
        {
            Layout layout = Layout.Default();
            Vector2 wall = layout.Obstacles[2].Centre;
            Assert.AreEqual(-1, layout.Build().Locate(wall));

            // Find somewhere else the long wall fits, lying down, and move it there
            Vector2 spot = default;
            bool found = false;
            for (float x = -12f; x <= 12f && !found; x += 0.5f)
            for (float y = -8f; y <= 8f && !found; y += 0.5f)
            {
                if (Vector2.Distance(new Vector2(x, y), wall) < 3f || !layout.Fits(2, new Vector2(x, y), MathF.PI / 2f, layout.Radius)) continue;
                spot = new Vector2(x, y);
                found = true;
            }
            Assert.IsTrue(found, "nowhere to put it");
            layout.Obstacles[2].Centre = spot;
            layout.Obstacles[2].Angle = MathF.PI / 2f;

            NavigationMesh after = layout.Build();
            Assert.GreaterOrEqual(after.Locate(wall), 0, "where the wall was is free now");
            Assert.AreEqual(-1, after.Locate(spot), "and where it is now is not");
            Assert.AreEqual(FreeArea(after), after.Area(), 1e-2f);
        }
    }
}
