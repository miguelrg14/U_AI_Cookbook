// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.PlanetRoutes
{
    public sealed class Ship { public int From, To; public Route Route; public float Done, Speed; public Vector3 At, Ahead; public int Leg; public float Rest; }

    /// <summary> Land that could be sea: which cells to dig, and how much all the ways between ports would lose </summary>
    public sealed class Canal { public int[] Land = new int[0]; public float Before, After; public float Saves => Before - After; }

    /// <summary> Ports on the coast of the greatest sea, ships that go from one to another, and somebody who wonders where to dig </summary>
    public sealed class Trade
    {
        public readonly Planet Planet; public readonly Router Router; public readonly List<int> Ports = new List<int>(); public readonly List<Ship> Ships = new List<Ship>();
        /// <summary> From each port, how far everything is by sea </summary>
        public float[][] Far { get; private set; } = new float[0][];
        readonly Random random; int known = -1, measured; float[][] coming; readonly Queue<Ship> waiting = new Queue<Ship>();
        public int Arrived { get; private set; }

        public Trade(Planet planet, Router router, int seed, int ports = 14, int ships = 40)
        {
            Planet = planet; Router = router; random = new Random(seed * 31 + 5); var sea = Greatest(); var coast = new List<int>(); for (int i = 0; i < planet.Count; i++) if (sea[i]) for (int k = 0; k < 6; k++) { int n = planet.Near[i * 6 + k]; if (n >= 0 && !planet.Sea(n)) { coast.Add(i); break; } }
            if (coast.Count == 0) return; Ports.Add(coast[random.Next(coast.Count)]); var d = new float[coast.Count]; for (int i = 0; i < d.Length; i++) d[i] = 9f;
            while (Ports.Count < ports) { int best = 0; float most = -1f; for (int i = 0; i < d.Length; i++) { d[i] = MathF.Min(d[i], Planet.Angle(planet.At[coast[i]], planet.At[Ports[Ports.Count - 1]])); float s = d[i] * (0.6f + 0.4f * (float)random.NextDouble()); if (s > most) { most = s; best = i; } } Ports.Add(coast[best]); }
            for (int i = 0; i < ships; i++) { var s = new Ship { From = random.Next(ports), Speed = 0.045f + 0.02f * (float)random.NextDouble() }; s.At = planet.At[Ports[s.From]]; Ships.Add(s); Send(s); }
        }

        bool[] Greatest()
        {
            var group = new int[Planet.Count]; int best = 0, most = 0, n = 0; var stack = new Stack<int>(); for (int i = 0; i < group.Length; i++) { if (group[i] != 0 || !Planet.Sea(i)) continue; n++; int size = 0; group[i] = n; stack.Push(i); while (stack.Count > 0) { int c = stack.Pop(); size++; for (int k = 0; k < 6; k++) { int q = Planet.Near[c * 6 + k]; if (q >= 0 && group[q] == 0 && Planet.Sea(q)) { group[q] = n; stack.Push(q); } } } if (size > most) { most = size; best = n; } }
            var sea = new bool[group.Length]; for (int i = 0; i < sea.Length; i++) sea[i] = group[i] == best && best > 0; return sea;
        }

        void Send(Ship s) { do s.To = random.Next(Ports.Count); while (s.To == s.From); s.Route = null; s.Leg = 0; s.Done = 0f; waiting.Enqueue(s); }

        /// <summary> The distances from the ports, some at a time. True when they are all known for the world as it is </summary>
        public bool Measure(int ports)
        {
            if (known == Planet.Version) return true; if (coming == null || measured < 0 || version != Planet.Version) { coming = new float[Ports.Count][]; measured = 0; version = Planet.Version; }
            for (; ports > 0 && measured < Ports.Count; ports--, measured++) coming[measured] = Router.Spread(Who.Ship, Ports[measured]); if (measured < Ports.Count) return false; Far = coming; coming = null; known = Planet.Version; Router.Learn(Far); return true;
        }
        int version = -1; public bool Measured => known == Planet.Version;

        /// <summary> The ground has changed: everybody looks for a way again, from where they are </summary>
        public void Changed() { waiting.Clear(); foreach (var s in Ships) waiting.Enqueue(s); }
        public int Waiting => waiting.Count;

        /// <summary> Finds the way of some of those who wait. The first cell is where the ship is </summary>
        public void Plan(int ships)
        {
            for (; ships > 0 && waiting.Count > 0; ships--) { var s = waiting.Dequeue(); int here = Planet.Cell(s.At, Ports[s.From]); if (!Planet.Sea(here)) { here = Ports[s.From]; s.At = Planet.At[here]; } var r = Router.Find(Who.Ship, here, Ports[s.To], Guess.Marks); if (!r.Found) { s.Route = null; s.Rest = 1f; continue; } r.Corners[0] = s.At; s.Route = r; s.Leg = 0; s.Done = 0f; }
        }

        public void Step(float dt)
        {
            foreach (var s in Ships)
            {
                if (s.Route == null || s.Route.Corners.Length < 2) { if (s.Rest > 0f && (s.Rest -= dt) <= 0f) waiting.Enqueue(s); continue; } if (s.Rest > 0f) { s.Rest -= dt; continue; } s.Done += dt * s.Speed; var c = s.Route.Corners;
                while (true) { float leg = Planet.Angle(c[s.Leg], c[s.Leg + 1]); if (s.Done <= leg) { float t = leg < 1e-6f ? 1f : s.Done / leg; s.At = Planet.Between(c[s.Leg], c[s.Leg + 1], t); var ahead = c[s.Leg + 1] - c[s.Leg]; ahead -= s.At * Vector3.Dot(ahead, s.At); if (ahead.LengthSquared() > 1e-10f) { ahead = Vector3.Normalize(ahead); s.Ahead = s.Ahead == Vector3.Zero ? ahead : Vector3.Normalize(Vector3.Lerp(s.Ahead - s.At * Vector3.Dot(s.Ahead, s.At), ahead, MathF.Min(1f, dt * 4f)) + ahead * 0.001f); } break; } s.Done -= leg; if (++s.Leg < c.Length - 1) continue; s.At = c[c.Length - 1]; s.From = s.To; Arrived++; s.Rest = 0.8f; Send(s); break; }
            }
        }

        /// <summary> All the ways between ports added up, in radians </summary>
        public float Total() { float s = 0f; for (int p = 0; p < Ports.Count; p++) for (int q = p + 1; q < Ports.Count; q++) if (!float.IsInfinity(Far[p][Ports[q]])) s += Far[p][Ports[q]]; return s; }

        /// <summary>
        /// Every place where the sea is on both sides of a strip of land no wider than some cells. With the distances from each
        /// port to both shores it is known at once what each canal would save, without digging it
        /// </summary>
        public Canal Dig(int widest = 7)
        {
            var c = new Canal { Before = Total() }; c.After = c.Before; int n = Ports.Count; var steps = new int[Planet.Count]; var back = new int[Planet.Count]; var len = new float[Planet.Count]; for (int i = 0; i < steps.Length; i++) steps[i] = -1; var queue = new Queue<int>(); var touched = new List<int>(); float best = 0f;
            for (int a = 0; a < Planet.Count; a++)
            {
                if (!Planet.Sea(a) || float.IsInfinity(Far[0][a])) continue; bool coast = false; for (int k = 0; k < 6; k++) { int q = Planet.Near[a * 6 + k]; coast |= q >= 0 && !Planet.Sea(q); } if (!coast) continue;
                queue.Clear(); touched.Clear(); queue.Enqueue(a); steps[a] = 0; back[a] = -1; len[a] = 0f; touched.Add(a);
                while (queue.Count > 0)
                {
                    int at = queue.Dequeue(); if (steps[at] > widest) continue; for (int k = 0; k < 6; k++)
                    {
                        int q = Planet.Near[at * 6 + k]; if (q < 0 || steps[q] >= 0) continue; if (at == a && Planet.Sea(q)) continue; steps[q] = steps[at] + 1; back[q] = at; len[q] = len[at] + Planet.Far[at * 6 + k]; touched.Add(q); if (!Planet.Sea(q)) { queue.Enqueue(q); continue; }
                        if (q < a || float.IsInfinity(Far[0][q])) continue; float w = len[q], saves = 0f; if (MathF.Abs(Far[0][a] - Far[0][q]) < w && MathF.Abs(Far[n / 2][a] - Far[n / 2][q]) < w && MathF.Abs(Far[n - 1][a] - Far[n - 1][q]) < w) continue;
                        for (int p = 0; p < n; p++) for (int r = p + 1; r < n; r++) { float now = Far[p][Ports[r]], then = MathF.Min(Far[p][a] + w + Far[r][q], Far[p][q] + w + Far[r][a]); if (then < now) saves += now - then; }
                        float worth = saves - 0.06f * steps[q]; if (worth <= best) continue; best = worth; c.After = c.Before - saves; var l = new List<int>(); for (int x = back[q]; x != a; x = back[x]) l.Add(x); c.Land = l.ToArray();
                    }
                }
                foreach (int t in touched) steps[t] = -1;
            }
            return c;
        }
    }
}
