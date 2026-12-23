// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.BellWarden
{
    /// <summary> A mesh made again every frame out of loose triangles </summary>
    sealed class Loose
    {
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        readonly Mesh mesh;

        public Loose(Transform parent, string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void Point(Vector3 p, Color c, Vector2 uv) { triangles.Add(points.Count); points.Add(p); colours.Add(c); uvs.Add(uv); }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc) { Point(a, ca, default); Point(b, cb, default); Point(c, cc, default); }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color) => Quad(a, b, c, d, color, color, color, color);
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd) { Triangle(a, b, c, ca, cb, cc); Triangle(a, c, d, ca, cc, cd); }

        /// <summary> A round soft spot spanned by two half axes </summary>
        public void Spot(Vector3 at, Vector3 x, Vector3 y, Color c)
        {
            Point(at - x - y, c, new Vector2(-1, -1)); Point(at - x + y, c, new Vector2(-1, 1)); Point(at + x + y, c, new Vector2(1, 1));
            Point(at - x - y, c, new Vector2(-1, -1)); Point(at + x + y, c, new Vector2(1, 1)); Point(at + x - y, c, new Vector2(1, -1));
        }

        public void Show()
        {
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            points.Clear(); colours.Clear(); uvs.Clear(); triangles.Clear();
        }

        public void Drop() => Object.Destroy(mesh);
    }

    /// <summary> Marked ground, dust, sparks, embers, mist and the trails of the blades </summary>
    sealed class Fx
    {
        struct Mote { public Vector3 At, Speed; public float Age, Life, Size, Grow, Fall; public Color Colour; public bool Bright; }
        sealed class Ribbon { public readonly Vector3[] Near = new Vector3[14], Far = new Vector3[14]; public readonly float[] Age = new float[14]; public int Next; }

        public readonly Loose Flat, Light;
        readonly Mote[] motes = new Mote[700];
        readonly Ribbon[] ribbons = { new Ribbon(), new Ribbon() };
        readonly System.Random random = new System.Random(7);
        int next;
        float embers;

        public Fx(Transform parent, Material flat, Material light)
        {
            Flat = new Loose(parent, "Marks", flat);
            Light = new Loose(parent, "Lights", light);
            foreach (var r in ribbons) for (int i = 0; i < r.Age.Length; i++) r.Age[i] = 9f;
        }

        float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
        Vector3 Ball() => new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f));
        static Color Ink(float r, float g, float b, float a) { var c = new Color(r, g, b).linear; c.a = a; return c; }
        static Color Fade(Color c, float a) { c.a *= a; return c; }

        void Add(Vector3 at, Vector3 speed, float life, float size, float grow, float fall, Color colour, bool bright)
        {
            motes[next] = new Mote { At = at, Speed = speed, Life = life, Size = size, Grow = grow, Fall = fall, Colour = colour, Bright = bright };
            next = (next + 1) % motes.Length;
        }

        public void Dust(Vector3 at, int count, float spread, float size)
        {
            for (int i = 0; i < count; i++)
            {
                float a = R(0f, 6.28f), v = R(0.3f, 1f) * spread;
                Add(at + new Vector3(R(-0.2f, 0.2f), R(0.05f, 0.2f), R(-0.2f, 0.2f)), new Vector3(Mathf.Cos(a) * v, R(0.1f, 0.8f), Mathf.Sin(a) * v), R(0.5f, 1.2f), size * R(0.6f, 1.3f), size * 1.3f, 0.6f, Ink(0.58f, 0.54f, 0.52f, 0.35f), false);
            }
        }

        public void Sparks(Vector3 at, int count, float r, float g, float b, float speed)
        {
            for (int i = 0; i < count; i++)
                Add(at, Ball().normalized * R(0.4f, 1f) * speed + Vector3.up * 1.5f, R(0.15f, 0.55f), R(0.035f, 0.09f), -0.08f, 9f, Ink(r, g, b, 1f), true);
        }

        public void Flash(Vector3 at, float size, float r, float g, float b) => Add(at, Vector3.zero, 0.18f, size, size * 3f, 0f, Ink(r, g, b, 0.8f), true);
        public void Rise(Vector3 at, float r, float g, float b) => Add(at + Ball() * 0.35f, Vector3.up * R(0.4f, 1.1f), R(0.5f, 0.9f), R(0.04f, 0.09f), 0f, 0f, Ink(r, g, b, 0.9f), true);

        /// <summary> Adds where the edge is now to one of the two trails, while the blade cuts </summary>
        public void Trail(int which, Vector3 near, Vector3 far)
        {
            var r = ribbons[which];
            r.Near[r.Next] = near; r.Far[r.Next] = far; r.Age[r.Next] = 0f;
            r.Next = (r.Next + 1) % r.Age.Length;
        }

        public void Draw(Camera cam, float dt, float time, Vector3[] fires)
        {
            Vector3 right = cam.transform.right, up = cam.transform.up;
            embers += dt * 26f;
            while (embers > 1f)
            {
                embers -= 1f;
                Vector3 f = fires[random.Next(fires.Length)];
                Add(f + new Vector3(R(-0.3f, 0.3f), -0.2f, R(-0.3f, 0.3f)), new Vector3(R(-0.2f, 0.2f), R(0.6f, 1.8f), R(-0.2f, 0.2f)), R(0.6f, 1.6f), R(0.02f, 0.05f), 0f, -0.2f, Ink(1f, 0.6f, 0.2f, 0.9f), true);
            }
            for (int i = 0; i < fires.Length; i++)
            {
                Vector3 f = fires[i];
                float flick = 0.85f + 0.15f * Mathf.Sin(time * 11f + i * 2f) + 0.07f * Mathf.Sin(time * 27f + i);
                Light.Spot(f, right * 2.2f * flick, up * 2.2f * flick, Ink(1f, 0.42f, 0.1f, 0.16f));
                for (int k = 0; k < 4; k++)
                {
                    float q = Mathf.Repeat(time * 1.8f + k * 0.25f + i * 0.17f, 1f), size = 0.42f * (1f - q * 0.75f);
                    Vector3 at = f + new Vector3(Mathf.Sin(time * 7f + k * 2f) * 0.1f * q, -0.25f + q * 0.95f, 0f);
                    Light.Spot(at, right * size * 0.75f, up * size * 1.3f, Ink(1f, 0.75f - q * 0.5f, 0.25f - q * 0.2f, 0.65f * (1f - q)));
                }
            }
            for (int i = 0; i < motes.Length; i++)
            {
                if (motes[i].Age >= motes[i].Life) continue;
                var m = motes[i];
                m.Age += dt;
                m.Speed.y -= m.Fall * dt;
                m.Speed *= Mathf.Exp(-(m.Bright ? 1f : 3f) * dt);
                m.At += m.Speed * dt;
                if (m.At.y < 0.02f) { m.At.y = 0.02f; m.Speed.y = -m.Speed.y * 0.3f; }
                motes[i] = m;
                float q = m.Age / m.Life, size = m.Size + m.Grow * q;
                if (size > 0f && q < 1f) (m.Bright ? Light : Flat).Spot(m.At, right * size, up * size, Fade(m.Colour, 1f - q * q));
            }
            // Low mist going round
            for (int i = 0; i < 22; i++)
            {
                float a = i * 2.4f + time * (0.025f + 0.004f * (i % 5)), r = 9f + (i * 37 % 11), size = 2.5f + (i % 4);
                Flat.Spot(new Vector3(Mathf.Sin(a) * r, 0.18f + 0.04f * (i % 3), Mathf.Cos(a) * r), Vector3.right * size, Vector3.forward * size, Ink(0.5f, 0.55f, 0.72f, r > 12f ? 0.11f : 0.05f));
            }
            for (int w = 0; w < ribbons.Length; w++)
            {
                var ribbon = ribbons[w];
                int n = ribbon.Age.Length;
                for (int i = 0; i < n; i++) ribbon.Age[i] += dt;
                const float life = 0.17f;
                for (int k = 0; k < n - 1; k++)
                {
                    int a = (ribbon.Next + k) % n, b = (a + 1) % n;
                    if (ribbon.Age[a] > life || ribbon.Age[b] > life) continue;
                    Color ca = w == 0 ? Ink(1f, 0.72f, 0.35f, 0.75f * (1f - ribbon.Age[a] / life)) : Ink(0.65f, 0.88f, 1f, 0.7f * (1f - ribbon.Age[a] / life));
                    Color cb = Fade(ca, (1f - ribbon.Age[b] / life) / Mathf.Max(0.05f, 1f - ribbon.Age[a] / life));
                    Light.Quad(ribbon.Near[a], ribbon.Far[a], ribbon.Far[b], ribbon.Near[b], Fade(ca, 0.05f), ca, cb, Fade(cb, 0.05f));
                }
            }
        }

        // ---------------------------------------------------------------- the ground

        static Vector3 G(V v, float y = 0.035f) => new Vector3(v.X, y, v.Y);

        /// <summary> A band between two radii through a range of angles (in radians from a direction) </summary>
        public void Sector(V at, V along, float inner, float outer, float half, Color near, Color far, float y = 0.035f, Loose into = null)
        {
            into ??= Flat;
            int n = Mathf.Max(8, (int)(half * 18f));
            for (int i = 0; i < n; i++)
            {
                V a = along.Turned(-half + 2f * half * i / n), b = along.Turned(-half + 2f * half * (i + 1) / n);
                into.Quad(G(at + a * inner, y), G(at + a * outer, y), G(at + b * outer, y), G(at + b * inner, y), near, far, far, near);
            }
        }

        void Strip(V a, V b, float half, Color c, float y = 0.045f)
        {
            V d = (b - a).Unit, side = new V(-d.Y, d.X) * half;
            Flat.Quad(G(a - side, y), G(a + side, y), G(b + side, y), G(b - side, y), c);
        }

        /// <summary> Exactly the ground that will hurt: faint at once, filling up until the blow, white at the last </summary>
        public void Threat(Hazard h, float tick)
        {
            float p = Mathf.Clamp01((tick - h.Born) / Mathf.Max(1, h.At - h.Born)), left = h.At - tick;
            bool now = left < 12f, locked = tick >= h.LockAt;
            float r = h.Heavy ? 1f : 1f, g = h.Heavy ? 0.2f : 0.66f, b = h.Heavy ? 0.1f : 0.12f;
            Color faint = Ink(r, g, b, now ? 0.24f : 0.13f), fill = Ink(r, g, b, 0.30f);
            Color rim = now && left > 0f ? Ink(1f, 0.97f, 0.85f, 0.95f) : Ink(r, Mathf.Min(1f, g + 0.15f), b + 0.08f, locked ? 0.95f : 0.6f);
            float edge = locked ? 0.09f : 0.05f, all = Mathf.PI;
            const float body = Hazard.Body;
            switch (h.Shape)
            {
                case Shape.Line:
                {
                    V side = new V(-h.Along.Y, h.Along.X) * (h.Half + body), a = h.From - h.Along * body, z = h.From + h.Along * (h.Range + body), mid = V.Lerp(a, z, p);
                    Flat.Quad(G(a - side), G(a + side), G(z + side), G(z - side), faint);
                    Flat.Quad(G(a - side, 0.04f), G(a + side, 0.04f), G(mid + side, 0.04f), G(mid - side, 0.04f), fill);
                    Strip(a - side, z - side, edge, rim); Strip(a + side, z + side, edge, rim); Strip(z - side, z + side, edge, rim); Strip(a - side, a + side, edge, rim);
                    break;
                }
                case Shape.Arc:
                {
                    float half = h.Half * Mathf.Deg2Rad, R = h.Range + body;
                    Sector(h.From, h.Along, 0f, R, half, faint, faint);
                    Sector(h.From, h.Along, 0f, R * p, half, Fade(fill, 0.5f), fill, 0.04f);
                    Sector(h.From, h.Along, 0f, 1.3f, all, faint, faint);
                    Sector(h.From, h.Along, R - edge * 2f, R, half, rim, rim, 0.045f);
                    for (int s = -1; s <= 1; s += 2) Strip(h.From + h.Along.Turned(s * half) * 1.3f, h.From + h.Along.Turned(s * half) * R, edge, rim);
                    break;
                }
                case Shape.Disc:
                {
                    float R = h.Range + body * 0.5f;
                    Sector(h.From, h.Along, 0f, R, all, faint, faint);
                    Sector(h.From, h.Along, 0f, R * p, all, Fade(fill, 0.4f), fill, 0.04f);
                    Sector(h.From, h.Along, R - edge * 2f, R, all, rim, rim, 0.045f);
                    break;
                }
                default:
                {
                    if (tick < h.At)
                    {
                        // Rings running outwards, more and more of them, from where the maul will land
                        for (int i = 0; i < 3; i++)
                        {
                            float q = Mathf.Repeat(p * 2.2f + i / 3f, 1f), R = 1f + q * 4.5f;
                            Sector(h.From, h.Along, R - 0.09f, R, all, Fade(rim, (1f - q) * p), Fade(rim, (1f - q) * p));
                        }
                        Sector(h.From, h.Along, 0f, 1.2f + p, all, faint, fill);
                    }
                    else
                    {
                        float R = (tick - h.At) * Hazard.WaveSpeed, w = h.Half + body * 0.5f, fade = 1f - Mathf.Clamp01((R - h.Range + 3f) / 3f);
                        if (R > h.Range) break;
                        Sector(h.From, h.Along, Mathf.Max(0f, R - w), R + w, all, Ink(r, 0.45f, 0.15f, 0.15f * fade), Ink(r, 0.6f, 0.25f, 0.8f * fade), 0.05f);
                        Sector(h.From, h.Along, R + w - 0.1f, R + w, all, Ink(1f, 0.93f, 0.7f, fade), Ink(1f, 0.93f, 0.7f, fade), 0.06f, Light);
                        for (int i = 0; i < 3; i++)
                        {
                            V d = h.Along.Turned(this.R(-all, all));
                            if (random.Next(3) == 0) Add(G(h.From + d * (R + w), 0.1f), Vector3.up * this.R(0.4f, 1.5f), 0.5f, 0.14f, 0.3f, 1f, Ink(0.7f, 0.6f, 0.5f, 0.4f * fade), false);
                        }
                    }
                    break;
                }
            }
        }

        public void Drop() { Flat.Drop(); Light.Drop(); }
    }
}
