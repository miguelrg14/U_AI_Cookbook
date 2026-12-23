// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.AntColony
{
    public enum Ground { Open, TwoBridges, Maze }

    public struct Ant { public float X, Y, Way, Age, Drift; public bool Carries, Lost; }

    /// <summary>
    ///     Ants that know nothing but what they smell in front of them. Those that look for food leave a scent of home, and those
    ///     that carry some leave a scent of food, both weaker the longer they have been walking. Nobody plans the road that comes out.
    /// </summary>
    public sealed class Colony
    {
        public const int Wide = 160, High = 132, Most = 1400;
        public const float Dt = 1f / 30f, Speed = 11f, Fades = 24f;
        public const float Faintest = 0.03f, Patience = 30f; // what they cannot smell, and the seconds after which they stop believing now and then
        const float Reach = 5.5f, Angle = 0.62f, NestSize = 5f;

        public readonly float[] Home = new float[Wide * High], Food = new float[Wide * High];
        public readonly bool[] Wall = new bool[Wide * High];
        public readonly byte[] Pile = new byte[Wide * High];
        public readonly Ant[] Ants = new Ant[Most];
        public int Count, Delivered, Left; public float Time; public bool Scents = true, Grows = true; public float Stays = 22f; // seconds until half of a scent is gone
        public float NestX, NestY; public Ground Ground { get; }
        public readonly List<int> PerMinute = new List<int>(); int tick, last;
        readonly Random random;

        public Colony(int seed, Ground ground, int ants = 300)
        {
            random = new Random(seed); Ground = ground; NestX = Wide * 0.5f; NestY = High * 0.5f; if (ground == Ground.TwoBridges) Bridges(); else if (ground == Ground.Maze) Maze(); else Field();
            Count = 0; for (int i = 0; i < ants; i++) Hatch();
        }

        public static int At(float x, float y) => (int)y * Wide + (int)x;
        public static bool Inside(float x, float y) => x >= 1f && y >= 1f && x < Wide - 1 && y < High - 1;
        public bool Blocked(float x, float y) => !Inside(x, y) || Wall[At(x, y)];

        void Hatch() { if (Count >= Most) return; float a = (float)random.NextDouble() * 6.2832f; Ants[Count++] = new Ant { X = NestX, Y = NestY, Way = a }; }

        // ───────────────────────────── Grounds ─────────────────────────────

        void Field()
        {
            for (int i = 0; i < 6; i++) { float a = i * 1.0472f + (float)random.NextDouble() * 0.7f, r = 38f + (float)random.NextDouble() * 17f; Drop(NestX + (float)Math.Cos(a) * r * 1.15f, NestY + (float)Math.Sin(a) * r, 4.5f, 14); }
            for (int i = 0; i < 9; i++) { float a = i * 0.698f + 0.3f, r = 21f + (float)random.NextDouble() * 24f, x = NestX + (float)Math.Cos(a) * r, y = NestY + (float)Math.Sin(a) * r, t = (float)random.NextDouble() * 3.1f, l = 5f + (float)random.NextDouble() * 7f; for (float s = -l; s < l; s += 0.5f) Block(x + (float)Math.Cos(t) * s, y + (float)Math.Sin(t) * s, 1.6f, true); }
        }

        /// <summary> The experiment of Goss and Deneubourg: two ways to the same food, one twice as long as the other </summary>
        void Bridges()
        {
            NestX = 22f; for (int i = 0; i < Wall.Length; i++) Wall[i] = true; void Dig(float x0, float y0, float x1, float y1, float r) { float l = (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)); for (float s = 0; s <= l; s += 0.5f) Block(x0 + (x1 - x0) * s / l, y0 + (y1 - y0) * s / l, r, false); }
            float m = High * 0.5f; Block(22f, m, 15f, false); Block(138f, m, 15f, false); Dig(22f, m, 50f, m, 4f); Dig(110f, m, 138f, m, 4f);
            Dig(50f, m, 58f, m - 10f, 4f); Dig(58f, m - 10f, 102f, m - 10f, 4f); Dig(102f, m - 10f, 110f, m, 4f); // the short one
            Dig(50f, m, 50f, m + 38f, 4f); Dig(50f, m + 38f, 110f, m + 38f, 4f); Dig(110f, m + 38f, 110f, m, 4f); Drop(142f, m, 7f, 200);
        }

        void Maze()
        {
            // Corridors by a random walk that never closes a loop, and a few walls less so that there are several ways
            const int nx = 10, ny = 8, size = 16; for (int i = 0; i < Wall.Length; i++) Wall[i] = true; var seen = new bool[nx, ny]; var stack = new Stack<(int x, int y)>(); stack.Push((0, 0)); seen[0, 0] = true;
            float X(int i) => 8f + i * size; float Y(int j) => 10f + j * size; void Open(int a, int b, int c, int d) { for (float s = 0; s <= 1f; s += 0.04f) Block(X(a) + (X(c) - X(a)) * s, Y(b) + (Y(d) - Y(b)) * s, 5.6f, false); }
            while (stack.Count > 0) { var (x, y) = stack.Peek(); var free = new List<(int x, int y)>(); foreach (var (a, b) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) }) if (a >= 0 && b >= 0 && a < nx && b < ny && !seen[a, b]) free.Add((a, b)); if (free.Count == 0) { stack.Pop(); continue; } var n = free[random.Next(free.Count)]; seen[n.x, n.y] = true; Open(x, y, n.x, n.y); stack.Push(n); }
            for (int k = 0; k < 16; k++) { int x = random.Next(nx - 1), y = random.Next(ny - 1); if (k % 2 == 0) Open(x, y, x + 1, y); else Open(x, y, x, y + 1); }
            NestX = X(5); NestY = Y(4); Drop(X(0), Y(0), 5f, 14); Drop(X(9), Y(7), 5f, 14); Drop(X(9), Y(0), 5f, 14); Drop(X(0), Y(7), 5f, 14);
        }

        /// <summary> Builds or takes away a round piece of wall. The nest is never covered </summary>
        public void Block(float cx, float cy, float r, bool on)
        {
            for (int y = (int)(cy - r); y <= cy + r; y++) for (int x = (int)(cx - r); x <= cx + r; x++) { if (x < 1 || y < 1 || x >= Wide - 1 || y >= High - 1 || Sq(x + 0.5f - cx, y + 0.5f - cy) > r * r) continue; if (on && Sq(x + 0.5f - NestX, y + 0.5f - NestY) < (NestSize + 2f) * (NestSize + 2f)) continue; int i = y * Wide + x; Wall[i] = on; if (on) { Left -= Pile[i]; Pile[i] = 0; Home[i] = Food[i] = 0f; } }
        }

        public void Drop(float cx, float cy, float r, int each)
        {
            for (int y = (int)(cy - r); y <= cy + r; y++) for (int x = (int)(cx - r); x <= cx + r; x++) { if (x < 1 || y < 1 || x >= Wide - 1 || y >= High - 1 || Sq(x + 0.5f - cx, y + 0.5f - cy) > r * r) continue; int i = y * Wide + x; if (Wall[i]) continue; Left += each - Pile[i]; Pile[i] = (byte)each; }
        }

        public void Wipe(float cx, float cy, float r) { for (int y = Math.Max(0, (int)(cy - r)); y <= Math.Min(High - 1, cy + r); y++) for (int x = Math.Max(0, (int)(cx - r)); x <= Math.Min(Wide - 1, cx + r); x++) if (Sq(x - cx, y - cy) < r * r) Home[y * Wide + x] = Food[y * Wide + x] = 0f; }

        static float Sq(float x, float y) => x * x + y * y;

        // ───────────────────────────── One step ─────────────────────────────

        public void Step()
        {
            Time += Dt; tick++; if (tick % 6 == 0) { float keep = (float)Math.Pow(0.5, Dt * 6f / Stays); for (int i = 0; i < Home.Length; i++) { float h = Home[i], f = Food[i]; if (h > 0f) Home[i] = h < 0.002f ? 0f : h * keep; if (f > 0f) Food[i] = f < 0.002f ? 0f : f * keep; } }
            for (int i = 0; i < Count; i++) Move(ref Ants[i]);
            if (tick % 1800 == 0) { PerMinute.Add(Delivered - last); last = Delivered; }
        }

        public void Run(float seconds) { for (int k = (int)(seconds / Dt); k > 0; k--) Step(); }

        /// <summary> The strongest whiff in a small patch, and less than nothing where there is a wall </summary>
        public float Smell(float[] scent, float x, float y) { if (!Inside(x, y)) return -1f; int c = At(x, y); if (Wall[c]) return -1f; float best = 0f; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) best = Math.Max(best, scent[c + j * Wide + i]); return best < Faintest ? 0f : best; }

        void Move(ref Ant a)
        {
            a.Age += Dt; float want = float.NaN;
            if (a.Carries)
            {
                float dx = NestX - a.X, dy = NestY - a.Y, d = dx * dx + dy * dy; if (d < NestSize * NestSize) { a.Carries = false; a.Age = 0f; a.Way += 3.1416f; Delivered++; if (Grows && Delivered % 4 == 0) Hatch(); } else if (d < 144f && Clear(a.X, a.Y, NestX, NestY)) want = (float)Math.Atan2(dy, dx);
            }
            else
            {
                if (Sq(NestX - a.X, NestY - a.Y) < NestSize * NestSize) a.Age = 0f; int c = At(a.X, a.Y);
                if (Pile[c] > 0) { Pile[c]--; Left--; a.Carries = true; a.Age = 0f; a.Way += 3.1416f; }
                else if (Look(a, out float fx, out float fy)) want = (float)Math.Atan2(fy - a.Y, fx - a.X);
            }
            if (float.IsNaN(want))
            {
                a.Drift += ((float)random.NextDouble() - 0.5f) * 1.5f; a.Drift *= 0.9f; float turn = a.Drift * 2.6f;
                if (Scents && (a.Age < Patience || a.Age % 12f > 5f))
                {
                    var scent = a.Carries ? Home : Food; float m = Smell(scent, a.X + (float)Math.Cos(a.Way) * Reach, a.Y + (float)Math.Sin(a.Way) * Reach), l = Smell(scent, a.X + (float)Math.Cos(a.Way + Angle) * Reach, a.Y + (float)Math.Sin(a.Way + Angle) * Reach), r = Smell(scent, a.X + (float)Math.Cos(a.Way - Angle) * Reach, a.Y + (float)Math.Sin(a.Way - Angle) * Reach);
                    a.Lost = Math.Max(m, Math.Max(l, r)) <= 0f; if (l > m && l > r) turn += 7f; else if (r > m && r > l) turn -= 7f; else if (m < 0f) turn += a.Drift > 0f ? 7f : -7f;
                }
                a.Way += turn * Dt;
            }
            else { float t = want - a.Way; t -= (float)Math.Round(t / 6.2832f) * 6.2832f; a.Way += Math.Max(-14f * Dt, Math.Min(14f * Dt, t)); a.Lost = false; }
            float nx = a.X + (float)Math.Cos(a.Way) * Speed * Dt, ny = a.Y + (float)Math.Sin(a.Way) * Speed * Dt;
            if (Blocked(nx, ny)) { if (Blocked(a.X, a.Y)) Out(ref a); else if (!Blocked(nx, a.Y)) { a.X = nx; a.Way = (float)Math.Atan2(-Math.Sin(a.Way) * 0.3f, Math.Cos(a.Way)); } else if (!Blocked(a.X, ny)) { a.Y = ny; a.Way = (float)Math.Atan2(Math.Sin(a.Way), -Math.Cos(a.Way) * 0.3f); } else a.Way += 3.1416f + ((float)random.NextDouble() - 0.5f); } else { a.X = nx; a.Y = ny; }
            // Only the freshest news stay: the scent says how far it is by the shortest way anybody has walked
            float strong = (float)Math.Exp(-a.Age / Fades); int at = At(a.X, a.Y); var mine = a.Carries ? Food : Home; if (mine[at] < strong) mine[at] = strong;
        }

        /// <summary> Somebody has built a wall on top of it: to the nearest open place </summary>
        void Out(ref Ant a) { for (float r = 1f; r < 60f; r += 1f) for (int k = 0; k < 16; k++) { float x = a.X + (float)Math.Cos(k * 0.3927f) * r, y = a.Y + (float)Math.Sin(k * 0.3927f) * r; if (!Blocked(x, y)) { a.X = x; a.Y = y; return; } } }

        bool Look(in Ant a, out float x, out float y)
        {
            x = y = 0f; float best = 26f; int cx = (int)a.X, cy = (int)a.Y; for (int j = -5; j <= 5; j++) for (int i = -5; i <= 5; i++) { int px = cx + i, py = cy + j; if (px < 0 || py < 0 || px >= Wide || py >= High || Pile[py * Wide + px] == 0) continue; float d = Sq(px + 0.5f - a.X, py + 0.5f - a.Y); if (d < best && Clear(a.X, a.Y, px + 0.5f, py + 0.5f)) { best = d; x = px + 0.5f; y = py + 0.5f; } } return best < 26f;
        }

        bool Clear(float x0, float y0, float x1, float y1) { float dx = x1 - x0, dy = y1 - y0; int n = (int)(Math.Sqrt(dx * dx + dy * dy) * 1.5f) + 1; for (int i = 1; i < n; i++) if (Blocked(x0 + dx * i / n, y0 + dy * i / n)) return false; return true; }

        /// <summary> In the experiment of the bridges, how many are on each one now </summary>
        public (int near, int far) OnBridges() { int a = 0, b = 0; float m = High * 0.5f; for (int i = 0; i < Count; i++) { ref var t = ref Ants[i]; if (t.X < 58f || t.X > 102f) continue; if (t.Y < m) a++; else if (t.Y > m + 20f) b++; } return (a, b); }
    }
}
