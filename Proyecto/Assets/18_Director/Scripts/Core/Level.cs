// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Director
{
    /// <summary>
    ///     A corridor the survivor walks from start to end, laid out as a snake so it fits on screen. Positions on it are
    ///     given by the distance travelled along its centre line (s) and a sideways offset
    /// </summary>
    public class Level
    {
        public const float HalfWidth = 2.2f;

        public readonly List<Vector2> Points = new List<Vector2>();
        readonly List<float> starts = new List<float>();
        public float Length { get; private set; }

        public Level(IEnumerable<Vector2> points)
        {
            Points.AddRange(points);
            if (Points.Count < 2) throw new ArgumentException("A level needs at least two points");
            for (int i = 0; i < Points.Count - 1; i++)
            {
                starts.Add(Length);
                Length += Vector2.Distance(Points[i], Points[i + 1]);
            }
        }

        /// <summary> <paramref name="rows"/> straight rows of <paramref name="rowLength"/> metres, joined at alternate ends </summary>
        public static Level Snake(int rows = 3, float rowLength = 60f, float rowGap = 12f)
        {
            var points = new List<Vector2>();
            for (int r = 0; r < rows; r++)
            {
                float y = -r * rowGap;
                bool right = r % 2 == 0;
                points.Add(new Vector2(right ? 0f : rowLength, y));
                points.Add(new Vector2(right ? rowLength : 0f, y));
            }
            return new Level(points);
        }

        int Segment(float s)
        {
            s = Math.Clamp(s, 0f, Length);
            int i = starts.BinarySearch(s);
            if (i < 0) i = ~i - 1;
            return Math.Clamp(i, 0, Points.Count - 2);
        }

        public Vector2 At(float s)
        {
            int i = Segment(s);
            float length = Vector2.Distance(Points[i], Points[i + 1]);
            float t = length > 0f ? Math.Clamp((Math.Clamp(s, 0f, Length) - starts[i]) / length, 0f, 1f) : 0f;
            return Vector2.Lerp(Points[i], Points[i + 1], t);
        }

        public Vector2 Direction(float s)
        {
            int i = Segment(s);
            return Vector2.Normalize(Points[i + 1] - Points[i]);
        }

        /// <summary> A point <paramref name="lateral"/> metres to the left of the centre line at <paramref name="s"/> </summary>
        public Vector2 Place(float s, float lateral)
        {
            Vector2 d = Direction(s);
            return At(s) + new Vector2(-d.Y, d.X) * lateral;
        }
    }
}
