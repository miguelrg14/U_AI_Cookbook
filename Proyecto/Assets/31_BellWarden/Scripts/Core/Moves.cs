// Miguel Rodríguez Gallego
using System;

namespace AICookbook.BellWarden
{
    /// <summary> A point or a direction on the floor of the arena </summary>
    public struct V
    {
        public float X, Y;
        public V(float x, float y) { X = x; Y = y; }
        public static V operator +(V a, V b) => new V(a.X + b.X, a.Y + b.Y);
        public static V operator -(V a, V b) => new V(a.X - b.X, a.Y - b.Y);
        public static V operator *(V a, float k) => new V(a.X * k, a.Y * k);
        public float Length => (float)Math.Sqrt(X * X + Y * Y);
        public V Unit { get { float l = Length; return l > 1e-5f ? new V(X / l, Y / l) : new V(0f, 1f); } }
        public static float Dot(V a, V b) => a.X * b.X + a.Y * b.Y;
        public static float Cross(V a, V b) => a.X * b.Y - a.Y * b.X;
        public static V Lerp(V a, V b, float t) => a + (b - a) * t;
        /// <summary> Turned by an angle in radians, positive to the left </summary>
        public V Turned(float a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); return new V(X * c - Y * s, X * s + Y * c); }
        /// <summary> Degrees between two directions, never negative </summary>
        public static float Angle(V a, V b) => (float)Math.Abs(Math.Atan2(Cross(a, b), Dot(a, b)) * 180.0 / Math.PI);
    }

    public enum Move { None, Jab, Sweep, Backhand, Toll, Leap, Ring, Chain, Whirl, Bells }
    public enum Shape { Arc, Line, Disc, Wave }

    /// <summary> Numbers of one attack of the boss. Times in ticks of a sixtieth of a second </summary>
    public sealed class MoveDef
    {
        public string Name;
        public Shape Shape;
        public int Wind, Active, Recover;
        public float Damage, Range, Half;
        /// <summary> Heavy threats need more room around them, and blocking them helps less </summary>
        public bool Heavy;

        /// <summary> Ticks before the blow at which the aim stops following </summary>
        public const int Lock = 22;

        public static readonly MoveDef[] All =
        {
            new MoveDef { Name = "-" },
            new MoveDef { Name = "Butt jab", Shape = Shape.Line, Wind = 32, Active = 6, Recover = 34, Damage = 20, Range = 3.8f, Half = 0.7f },
            new MoveDef { Name = "Sweep", Shape = Shape.Arc, Wind = 46, Active = 8, Recover = 52, Damage = 28, Range = 4.1f, Half = 100f },
            new MoveDef { Name = "Backhand", Shape = Shape.Disc, Wind = 36, Active = 8, Recover = 44, Damage = 23, Range = 3.3f },
            new MoveDef { Name = "Great toll", Shape = Shape.Line, Wind = 58, Active = 6, Recover = 72, Damage = 47, Range = 5.4f, Half = 1.15f, Heavy = true },
            new MoveDef { Name = "Leap", Shape = Shape.Disc, Wind = 62, Active = 6, Recover = 62, Damage = 40, Range = 2.9f, Heavy = true },
            new MoveDef { Name = "Ring of bronze", Shape = Shape.Wave, Wind = 56, Active = 6, Recover = 56, Damage = 31, Range = 11f, Half = 0.35f, Heavy = true },
            new MoveDef { Name = "Chain bell", Shape = Shape.Line, Wind = 44, Active = 6, Recover = 46, Damage = 22, Range = 9.5f, Half = 0.55f },
            new MoveDef { Name = "Whirl", Shape = Shape.Disc, Wind = 52, Active = 70, Recover = 80, Damage = 37, Range = 3.5f, Heavy = true },
            new MoveDef { Name = "Falling bells", Shape = Shape.Disc, Wind = 70, Active = 6, Recover = 30, Damage = 31, Range = 1.8f, Heavy = true },
        };

        public const int Count = 10;
        public static MoveDef Of(Move m) => All[(int)m];
    }

    /// <summary> Ground that is going to hurt, from the moment it is announced </summary>
    public sealed class Hazard
    {
        public bool Live, Aimed;
        public int Id;
        public Move Move;
        public Shape Shape;
        /// <summary> Announced, aim fixed, first and last tick of the blow </summary>
        public int Born, LockAt, At, End;
        public V From, Along;
        public float Range, Half, Damage;
        /// <summary> Already dealt with: it cannot touch the hero twice </summary>
        public bool Spent, Heavy;

        public const float WaveSpeed = 9f / 60f, Body = 0.35f, WhirlSpeed = 3.4f / 60f;

        public bool Covers(V p, int tick)
        {
            V d = p - From;
            float r = d.Length;
            switch (Shape)
            {
                case Shape.Line:
                    float u = V.Dot(d, Along);
                    return u > -Body && u < Range + Body && Math.Abs(V.Cross(Along, d)) < Half + Body;
                case Shape.Arc:
                    return r < Range + Body && (r < 1.3f || V.Angle(Along, d) < Half);
                case Shape.Disc:
                    return r < Range + Body * 0.5f;
                default:
                    float at = (tick - At) * WaveSpeed;
                    return at >= 0f && at <= Range && Math.Abs(r - at) < Half + Body * 0.5f;
            }
        }

        /// <summary> Ticks until it would touch someone standing at <paramref name="p"/>, or -1 if it never will </summary>
        public int TicksTo(V p, int now)
        {
            if (!Live || Spent) return -1;
            if (Shape == Shape.Wave)
            {
                float r = (p - From).Length;
                if (r > Range) return -1;
                int first = At + (int)Math.Ceiling(Math.Max(0f, r - Half - Body * 0.5f) / WaveSpeed);
                int last = At + (int)((r + Half + Body * 0.5f) / WaveSpeed);
                return now > last ? -1 : Math.Max(0, first - now);
            }
            if (now > End) return -1;
            if (Move == Move.Whirl)
            {
                // It walks while it turns: ground just outside is not safe for long
                float gap = (p - From).Length - Range - Body * 0.5f;
                int to = Math.Max(Math.Max(0, At - now), (int)Math.Ceiling(Math.Max(0f, gap) / WhirlSpeed));
                return now + to > End ? -1 : to;
            }
            return !Covers(p, now) ? -1 : Math.Max(0, At - now);
        }
    }
}
