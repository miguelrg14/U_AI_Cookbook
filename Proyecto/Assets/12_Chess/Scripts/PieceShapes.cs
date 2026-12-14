// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.Chess
{
    /// <summary>
    ///     The chess pieces, drawn with GL from a few convex shapes each (circles, trapezoids...). Every shape is
    ///     drawn once enlarged in the outline colour and then in the fill colour, so overlapping shapes read as one
    ///     silhouette with a single outline. Coordinates are in a 1×1 square with (0, 0) at the bottom left.
    /// </summary>
    public static class PieceShapes
    {
        public class Shape
        {
            public readonly List<Vector2[]> Body = new List<Vector2[]>();
            /// <summary> Small marks drawn on top in the outline colour (eyes, slits) </summary>
            public readonly List<Vector2[]> Details = new List<Vector2[]>();
        }

        static readonly Shape[] Shapes = Build();

        public static Shape Of(int type) => Shapes[type];

        static Shape[] Build()
        {
            var shapes = new Shape[7];
            Vector2[] Base() => Poly((0.2f, 0.08f), (0.8f, 0.08f), (0.8f, 0.15f), (0.72f, 0.2f), (0.28f, 0.2f), (0.2f, 0.15f));

            var pawn = shapes[Piece.Pawn] = new Shape();
            pawn.Body.Add(Poly((0.27f, 0.1f), (0.73f, 0.1f), (0.73f, 0.16f), (0.66f, 0.2f), (0.34f, 0.2f), (0.27f, 0.16f)));
            pawn.Body.Add(Poly((0.37f, 0.2f), (0.63f, 0.2f), (0.56f, 0.46f), (0.44f, 0.46f)));
            pawn.Body.Add(Ellipse(0.5f, 0.47f, 0.14f, 0.035f));
            pawn.Body.Add(Ellipse(0.5f, 0.6f, 0.12f, 0.12f));

            var rook = shapes[Piece.Rook] = new Shape();
            rook.Body.Add(Base());
            rook.Body.Add(Poly((0.31f, 0.2f), (0.69f, 0.2f), (0.66f, 0.6f), (0.34f, 0.6f)));
            rook.Body.Add(Poly((0.28f, 0.6f), (0.72f, 0.6f), (0.72f, 0.7f), (0.28f, 0.7f)));
            rook.Body.Add(Poly((0.28f, 0.69f), (0.38f, 0.69f), (0.38f, 0.8f), (0.28f, 0.8f)));
            rook.Body.Add(Poly((0.45f, 0.69f), (0.55f, 0.69f), (0.55f, 0.8f), (0.45f, 0.8f)));
            rook.Body.Add(Poly((0.62f, 0.69f), (0.72f, 0.69f), (0.72f, 0.8f), (0.62f, 0.8f)));
            rook.Details.Add(Poly((0.33f, 0.585f), (0.67f, 0.585f), (0.67f, 0.605f), (0.33f, 0.605f)));

            var knight = shapes[Piece.Knight] = new Shape();
            knight.Body.Add(Base());
            knight.Body.Add(Poly((0.32f, 0.2f), (0.74f, 0.2f), (0.7f, 0.5f), (0.6f, 0.76f), (0.44f, 0.8f), (0.36f, 0.6f)));
            knight.Body.Add(Poly((0.2f, 0.5f), (0.3f, 0.44f), (0.42f, 0.56f), (0.5f, 0.78f), (0.4f, 0.76f)));
            knight.Body.Add(Poly((0.5f, 0.76f), (0.6f, 0.76f), (0.58f, 0.9f)));
            knight.Details.Add(Ellipse(0.42f, 0.67f, 0.028f, 0.028f));
            knight.Details.Add(Ellipse(0.26f, 0.5f, 0.016f, 0.016f));

            var bishop = shapes[Piece.Bishop] = new Shape();
            bishop.Body.Add(Base());
            bishop.Body.Add(Poly((0.38f, 0.2f), (0.62f, 0.2f), (0.56f, 0.36f), (0.44f, 0.36f)));
            bishop.Body.Add(Ellipse(0.5f, 0.37f, 0.15f, 0.035f));
            bishop.Body.Add(Ellipse(0.5f, 0.57f, 0.15f, 0.2f));
            bishop.Body.Add(Ellipse(0.5f, 0.82f, 0.055f, 0.055f));
            bishop.Details.Add(Segment(new Vector2(0.52f, 0.5f), new Vector2(0.6f, 0.66f), 0.032f));

            var queen = shapes[Piece.Queen] = new Shape();
            queen.Body.Add(Base());
            queen.Body.Add(Poly((0.32f, 0.2f), (0.68f, 0.2f), (0.6f, 0.56f), (0.4f, 0.56f)));
            queen.Body.Add(Poly((0.36f, 0.55f), (0.64f, 0.55f), (0.72f, 0.67f), (0.28f, 0.67f)));
            float[] tipX = { 0.25f, 0.375f, 0.5f, 0.625f, 0.75f };
            float[] tipY = { 0.8f, 0.85f, 0.87f, 0.85f, 0.8f };
            for (int i = 0; i < tipX.Length; i++)
            {
                float baseX = 0.5f + (tipX[i] - 0.5f) * 0.78f;
                queen.Body.Add(Poly((baseX - 0.055f, 0.64f), (baseX + 0.055f, 0.64f), (tipX[i], tipY[i])));
                queen.Body.Add(Ellipse(tipX[i], tipY[i], 0.035f, 0.035f));
            }
            queen.Details.Add(Poly((0.37f, 0.545f), (0.63f, 0.545f), (0.63f, 0.565f), (0.37f, 0.565f)));

            var king = shapes[Piece.King] = new Shape();
            king.Body.Add(Base());
            king.Body.Add(Poly((0.32f, 0.2f), (0.68f, 0.2f), (0.6f, 0.56f), (0.4f, 0.56f)));
            king.Body.Add(Poly((0.34f, 0.55f), (0.66f, 0.55f), (0.7f, 0.66f), (0.3f, 0.66f)));
            king.Body.Add(Ellipse(0.5f, 0.67f, 0.17f, 0.06f));
            king.Body.Add(Poly((0.465f, 0.7f), (0.535f, 0.7f), (0.535f, 0.95f), (0.465f, 0.95f)));
            king.Body.Add(Poly((0.39f, 0.81f), (0.61f, 0.81f), (0.61f, 0.875f), (0.39f, 0.875f)));
            king.Details.Add(Poly((0.35f, 0.545f), (0.65f, 0.545f), (0.65f, 0.565f), (0.35f, 0.565f)));

            return shapes;
        }

        /// <summary> Draws a piece centred on <paramref name="centre"/> with the given size. Call inside GL.Begin(GL.TRIANGLES) </summary>
        public static void Draw(int type, Vector2 centre, float size, Color fill, Color outline, float outlineWidth)
        {
            Shape shape = Shapes[type];
            Vector2 origin = centre - new Vector2(0.5f, 0.5f) * size;
            GL.Color(outline);
            foreach (var polygon in shape.Body) Fan(Inflate(polygon, outlineWidth), origin, size);
            GL.Color(fill);
            foreach (var polygon in shape.Body) Fan(polygon, origin, size);
            GL.Color(outline);
            foreach (var polygon in shape.Details) Fan(polygon, origin, size);
        }

        static void Fan(Vector2[] polygon, Vector2 origin, float size)
        {
            Vector2 first = origin + polygon[0] * size;
            for (int i = 1; i < polygon.Length - 1; i++)
            {
                GL.Vertex(first);
                GL.Vertex(origin + polygon[i] * size);
                GL.Vertex(origin + polygon[i + 1] * size);
            }
        }

        // ---------------------------------------------------------------- shape helpers

        static Vector2[] Poly(params (float x, float y)[] points)
        {
            var polygon = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++) polygon[i] = new Vector2(points[i].x, points[i].y);
            return CounterClockwise(polygon);
        }

        static Vector2[] Ellipse(float x, float y, float radiusX, float radiusY, int segments = 22)
        {
            var polygon = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                polygon[i] = new Vector2(x + Mathf.Cos(angle) * radiusX, y + Mathf.Sin(angle) * radiusY);
            }
            return polygon;
        }

        /// <summary> A thick line as a thin rectangle </summary>
        static Vector2[] Segment(Vector2 a, Vector2 b, float width)
        {
            Vector2 side = Vector2.Perpendicular((b - a).normalized) * width * 0.5f;
            return CounterClockwise(new[] { a - side, a + side, b + side, b - side });
        }

        static Vector2[] CounterClockwise(Vector2[] polygon)
        {
            float area = 0f;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
                area += a.x * b.y - b.x * a.y;
            }
            if (area < 0f) System.Array.Reverse(polygon);
            return polygon;
        }

        /// <summary> The convex polygon grown by <paramref name="width"/> on every side </summary>
        static Vector2[] Inflate(Vector2[] polygon, float width)
        {
            int n = polygon.Length;
            var grown = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 previous = polygon[(i + n - 1) % n], current = polygon[i], next = polygon[(i + 1) % n];
                Vector2 normalIn = Outward(current - previous), normalOut = Outward(next - current);
                Vector2 bisector = (normalIn + normalOut).normalized;
                float along = Mathf.Max(Vector2.Dot(bisector, normalIn), 0.35f); // limit the spike on sharp corners
                grown[i] = current + bisector * (width / along);
            }
            return grown;
        }

        // for a counter-clockwise polygon the outside is on the right of each edge
        static Vector2 Outward(Vector2 edge) => new Vector2(edge.y, -edge.x).normalized;
    }
}
