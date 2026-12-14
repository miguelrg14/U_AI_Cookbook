// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.Neuroevolution
{
    /// <summary>
    ///     Closed circuit: a loop of centre points with a constant width. Generated from a seed by
    ///     bending an ellipse with a few random waves, so every seed is a different but always drivable track.
    /// </summary>
    public class Track
    {
        public readonly List<Vector2> Centre = new List<Vector2>();
        /// <summary> Distance along the centre line from point 0 to each point </summary>
        public readonly List<float> Distance = new List<float>();
        public readonly float Width;
        public float Length { get; private set; }

        public Track(int seed, float radiusX = 13f, float radiusY = 7f, float width = 2.6f, int points = 160)
        {
            Width = width;
            var random = new System.Random(seed);

            // A few waves of random frequency, amplitude and phase added to the radius
            const int waves = 3;
            var frequency = new int[waves];
            var amplitude = new float[waves];
            var phase = new float[waves];
            for (int i = 0; i < waves; i++)
            {
                frequency[i] = 2 + random.Next(4);
                amplitude[i] = 0.07f + (float)random.NextDouble() * 0.09f;
                phase[i] = (float)random.NextDouble() * Mathf.PI * 2f;
            }

            for (int i = 0; i < points; i++)
            {
                float angle = i * Mathf.PI * 2f / points;
                float scale = 1f;
                for (int w = 0; w < waves; w++) scale += amplitude[w] * Mathf.Sin(frequency[w] * angle + phase[w]);
                Centre.Add(new Vector2(Mathf.Cos(angle) * radiusX, Mathf.Sin(angle) * radiusY) * scale);
            }

            float length = 0f;
            for (int i = 0; i < Centre.Count; i++)
            {
                Distance.Add(length);
                length += Vector2.Distance(Centre[i], Centre[(i + 1) % Centre.Count]);
            }
            Length = length;
        }

        public int Count => Centre.Count;
        public Vector2 Point(int index) => Centre[((index % Count) + Count) % Count];

        /// <summary> Where a car starts: on point 0, facing along the track </summary>
        public Vector2 StartPosition => Centre[0];
        public Vector2 StartDirection => (Centre[1] - Centre[0]).normalized;

        /// <summary>
        ///     Closest point of the centre line to <paramref name="p"/>, searched around segment <paramref name="hint"/>
        ///     (cars move little between steps). Returns the segment, the distance to the centre line and
        ///     how far along the track that point is.
        /// </summary>
        public (int segment, float offCentre, float along) Locate(Vector2 p, int hint, int window = 6)
        {
            int bestSegment = hint;
            float bestSqr = float.PositiveInfinity;
            float bestAlong = 0f;
            for (int k = -window; k <= window; k++)
            {
                int i = ((hint + k) % Count + Count) % Count;
                Vector2 a = Centre[i], b = Point(i + 1);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                Vector2 closest = a + ab * t;
                float sqr = (p - closest).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestSegment = i;
                    bestAlong = Distance[i] + ab.magnitude * t;
                }
            }
            return (bestSegment, Mathf.Sqrt(bestSqr), bestAlong);
        }

        /// <summary> Same as <see cref="Locate(Vector2,int,int)"/> searching the whole track </summary>
        public (int segment, float offCentre, float along) Locate(Vector2 p) => Locate(p, 0, Count / 2);

        public bool OnTrack(Vector2 p, int hint) => Locate(p, hint).offCentre <= Width * 0.5f;

        /// <summary>
        ///     Distance from <paramref name="origin"/> along <paramref name="direction"/> to the edge of the track,
        ///     up to <paramref name="maxDistance"/> (marching in small steps)
        /// </summary>
        public float Raycast(Vector2 origin, Vector2 direction, float maxDistance, int hint, float step = 0.15f)
        {
            int segment = hint;
            for (float d = step; d <= maxDistance; d += step)
            {
                var located = Locate(origin + direction * d, segment, 3);
                segment = located.segment;
                if (located.offCentre > Width * 0.5f) return d - step * 0.5f;
            }
            return maxDistance;
        }

        /// <summary> Left and right edges of the track at each centre point (for drawing) </summary>
        public void Edges(List<Vector2> left, List<Vector2> right)
        {
            left.Clear();
            right.Clear();
            for (int i = 0; i < Count; i++)
            {
                Vector2 tangent = (Point(i + 1) - Point(i - 1)).normalized;
                Vector2 normal = new Vector2(-tangent.y, tangent.x);
                left.Add(Centre[i] + normal * Width * 0.5f);
                right.Add(Centre[i] - normal * Width * 0.5f);
            }
        }

        /// <summary> Signed distance travelled from <paramref name="fromAlong"/> to <paramref name="toAlong"/>, across the finish line too </summary>
        public float Delta(float fromAlong, float toAlong)
        {
            float delta = toAlong - fromAlong;
            if (delta > Length * 0.5f) delta -= Length;
            else if (delta < -Length * 0.5f) delta += Length;
            return delta;
        }
    }
}
