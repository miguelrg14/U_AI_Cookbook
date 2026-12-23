// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.BellWarden
{
    /// <summary> The court where the fight happens: a ring of old slabs, broken arches, braziers, a great bell and the night </summary>
    sealed class Court
    {
        public readonly Vector3[] Fires = new Vector3[6];
        readonly List<Transform> standing = new List<Transform>();

        static float Hash(float n) { float v = Mathf.Sin(n * 91.7f + 2.1f) * 43758.547f; return v - Mathf.Floor(v); }

        public Court(Transform parent, Material stone, Material sky)
        {
            var s = new Shapes();
            var root = new GameObject("Court").transform;
            root.SetParent(parent, false);
            var slabs = new[] { new Paint(0x5c5a66), new Paint(0x65626c), new Paint(0x54545f), new Paint(0x6b6568), new Paint(0x595c66) };
            Paint joint = new Paint(0x1a1a22), trim = new Paint(0x8a6c3e, 0.6f), rock = new Paint(0x4b4956), pale = new Paint(0x6c6874), moss = new Paint(0x34453a);

            // The floor: rings of slabs, each a little its own
            s.Turn(joint, Shapes.Profile(30f, -0.06f, 0f, -0.06f), 72);
            float[] rings = { 0f, 1.5f, 3f, 4.6f, 6.3f, 8f, 9.8f, 11.6f, 12.3f, 14.4f };
            for (int r = 0; r < rings.Length - 1; r++)
            {
                float inner = rings[r] + 0.035f, outer = rings[r + 1] - 0.035f;
                int n = r == 0 ? 6 : Mathf.RoundToInt(outer * 2f * Mathf.PI / 1.9f);
                for (int i = 0; i < n; i++)
                {
                    float gap = 2.6f / Mathf.Max(outer, 1f), a = (i + Hash(r) * 3f) * 360f / n + gap * 0.5f, b = a + 360f / n - gap;
                    float y = -0.015f * Hash(r * 40f + i);
                    var paint = r == 7 ? trim.Times(0.5f) : slabs[(int)(Hash(r * 17f + i) * 4.99f)].Times(0.82f + 0.34f * Hash(i * 3f + r));
                    if (r > 7 && Hash(i + r * 9f) < 0.14f) continue;
                    s.Turn(paint, Shapes.Profile(outer, y, inner, y), 5, a, b);
                }
            }
            // The mark in the middle: a bell, seen from above, and its sound going out
            foreach (var r in new[] { 0.95f, 2.25f, 7.15f, 11.95f })
                s.Turn(trim.Times(r > 7f ? 0.8f : 1f), Shapes.Profile(r + (r > 7f ? 0.09f : 0.05f), 0.005f, r, 0.006f), 96);
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f;
                s.Turn(trim.Times(0.75f), Shapes.Profile(i % 2 == 0 ? 2.15f : 1.75f, 0.006f, 1.05f, 0.006f), 1, a - 1.3f, a + 1.3f);
            }
            s.Turn(trim, Shapes.Profile(0.55f, 0.008f, 0.38f, 0.008f), 40);
            s.Turn(trim, Shapes.Profile(0.14f, 0.009f, 0f, 0.009f), 20);
            // Rubble at the edge
            for (int i = 0; i < 150; i++)
            {
                float a = Hash(i) * Mathf.PI * 2f, r = 12.2f + Hash(i + 50f) * 5f, size = 0.06f + 0.3f * Hash(i + 90f) * Hash(i + 3f);
                var at = new Vector3(Mathf.Sin(a) * r, size * 0.3f, Mathf.Cos(a) * r);
                s.At = Matrix4x4.TRS(at, Quaternion.Euler(Hash(i + 7f) * 40f, Hash(i + 11f) * 360f, Hash(i + 13f) * 40f), Vector3.one);
                s.Blob(Hash(i + 4f) < 0.2f ? moss : rock, Vector3.zero, new Vector3(size, size * 0.6f, size * 1.3f), 0.4f, 8, 4);
            }
            s.Part("Floor", root, stone);

            // Pillars with what is left of their arches
            const int pillars = 14;
            for (int i = 0; i < pillars; i++)
            {
                float a = i * Mathf.PI * 2f / pillars + 0.22f, r = 15.8f;
                var at = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                float height = 3.4f + 3.6f * Hash(i + 60f);
                bool whole = Hash(i + 61f) > 0.35f;
                if (whole) height = 6.2f;
                s.Turn(rock, Shapes.Profile(0.95f, 0f, 0.95f, 0.45f, 0.7f, 0.6f), 8);
                s.Turn(pale.Times(0.85f + 0.2f * Hash(i)), Shapes.Profile(0.62f, 0.6f, 0.55f, height), 8);
                for (float y = 1.7f; y < height - 0.4f; y += 1.25f) s.Turn(rock, Shapes.Profile(0.66f, y, 0.66f, y + 0.12f), 8);
                if (whole)
                {
                    s.Turn(rock, Shapes.Profile(0.55f, height, 0.85f, height + 0.35f, 0.85f, height + 0.6f, 0f, height + 0.6f), 8);
                    // Half an arch towards each side
                    Vector3 side = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));
                    for (int d = -1; d <= 1; d += 2)
                    {
                        int pieces = Hash(i * 3f + d) > 0.5f ? 7 : 3;
                        for (int k = 0; k < pieces; k++)
                        {
                            float u = k / 7f * 1.45f, v = (k + 1) / 7f * 1.45f;
                            Vector3 p = side * (d * 3.4f * (1f - Mathf.Cos(u))) + Vector3.up * (height + 0.5f + 2.4f * Mathf.Sin(u));
                            Vector3 q = side * (d * 3.4f * (1f - Mathf.Cos(v))) + Vector3.up * (height + 0.5f + 2.4f * Mathf.Sin(v));
                            s.Tube(pale.Times(0.7f + 0.25f * Hash(i * 9f + k)), p, q, 0.34f, 0.32f, 6);
                        }
                    }
                }
                else s.Blob(rock, new Vector3(0.1f, height, 0f), new Vector3(0.55f, 0.35f, 0.55f), 0.45f, 8, 5);
                var pillar = s.Part("Pillar" + i, root, stone, at);
                standing.Add(pillar);
            }

            // Braziers
            for (int i = 0; i < Fires.Length; i++)
            {
                float a = i * Mathf.PI * 2f / Fires.Length + 0.52f, r = 13.1f;
                var at = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                var iron = new Paint(0x34343e, 0.7f);
                s.Turn(iron, Shapes.Profile(0.45f, 0f, 0.14f, 0.2f, 0.1f, 1.1f, 0.2f, 1.25f), 10);
                s.Turn(iron, Shapes.Profile(0.2f, 1.25f, 0.55f, 1.55f, 0.6f, 1.7f), 12);
                s.Turn(trim, Shapes.Profile(0.61f, 1.68f, 0.64f, 1.76f, 0.56f, 1.76f), 12);
                s.Turn(new Paint(0xff7a22, 0f, 1f), Shapes.Profile(0.55f, 1.62f, 0.3f, 1.72f, 0f, 1.74f), 12);
                standing.Add(s.Part("Brazier" + i, root, stone, at));
                Fires[i] = at + Vector3.up * 2f;
            }

            // The great bell of the court, silent on its frame, and the tower behind
            Paint old = new Paint(0x6d5a38, 0.7f), beam = new Paint(0x33261d);
            var bell = new Vector3(0f, 0f, 27f);
            s.Place(new Vector3(0f, 2.2f, 0f));
            s.Turn(old, Shapes.Profile(4.4f, 0f, 4.3f, 0.35f, 3.4f, 1.1f, 2.9f, 3.2f, 2.6f, 4.8f, 1.9f, 5.8f, 0f, 6.1f), 32);
            s.Turn(trim, Shapes.Profile(4.45f, 0f, 4.5f, 0.2f, 4.3f, 0.4f), 32);
            s.Turn(trim.Times(0.7f), Shapes.Profile(3.0f, 2.9f, 3.05f, 3.1f, 2.93f, 3.3f), 32);
            s.Turn(joint, Shapes.Profile(0f, 0.1f, 4.2f, 0.05f), 32);
            s.At = Matrix4x4.identity;
            for (int side = -1; side <= 1; side += 2)
            {
                s.Tube(beam, new Vector3(side * 6.2f, -0.5f, 0f), new Vector3(side * 4.6f, 9.6f, 0f), 0.55f, 0.45f, 8);
                s.Tube(beam, new Vector3(side * 1.2f, 8.2f, 0f), new Vector3(side * 0.6f, 9.1f, 0f), 0.2f, 0.2f, 6);
            }
            s.Tube(beam, new Vector3(-6.2f, 9.3f, 0f), new Vector3(6.2f, 9.3f, 0f), 0.6f, 0.6f, 8);
            standing.Add(s.Part("GreatBell", root, stone, bell));

            // Night: a dome from a dim violet at the rim to deep blue, stars, a moon and far towers
            Color low = new Color(0.075f, 0.075f, 0.135f).linear, mid = new Color(0.05f, 0.05f, 0.12f).linear, high = new Color(0.012f, 0.016f, 0.045f).linear;
            var dome = new[] { new Vector2(80f, -12f), new Vector2(79f, 2f), new Vector2(72f, 18f), new Vector2(50f, 46f), new Vector2(0f, 70f) };
            var tints = new[] { low, low, mid, high, high };
            for (int i = 0; i < dome.Length - 1; i++) s.Turn(new Paint(Color.Lerp(tints[i], tints[i + 1], 0.5f), 0f, 1f), new[] { dome[i], dome[i + 1] }, 40);
            for (int i = 0; i < 260; i++)
            {
                float a = Hash(i + 200f) * Mathf.PI * 2f, u = 0.08f + Hash(i + 300f) * 1.2f, r = 68f;
                s.Blob(new Paint(Color.white * (0.12f + 0.5f * Hash(i + 1f) * Hash(i + 2f)), 0f, 0.5f), new Vector3(Mathf.Sin(a) * Mathf.Cos(u) * r, Mathf.Sin(u) * r, Mathf.Cos(a) * Mathf.Cos(u) * r), Vector3.one * (0.07f + 0.12f * Hash(i + 5f)), 1f, 4, 3);
            }
            s.Blob(new Paint(new Color(0.62f, 0.66f, 0.74f), 0f, 0.5f), new Vector3(-24f, 22f, 58f), Vector3.one * 3.6f, 1f, 28, 18);
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 40f + Hash(i) * 0.1f, r = 42f + 14f * Hash(i + 4f), h = 4f + 11f * Hash(i + 8f) * Hash(i + 9f), w = 1f + 2f * Hash(i + 12f);
                var at = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                var dark = new Paint(Color.Lerp(low, high, 0.45f), 0f, 0.5f);
                s.Turn(dark, Shapes.Profile(w, -1f, w * 0.85f, h), 6);
                s.Turn(dark, Shapes.Profile(w, h, 0f, h + w * 2f), 6);
                if (Hash(i + 15f) > 0.6f) s.Blob(new Paint(0xc98a45, 0f, 0.45f), new Vector3(0f, h * 0.7f, 0f) - at.normalized * w * 0.9f, new Vector3(0.14f, 0.3f, 0.14f), 1f, 4, 3);
                var tower = s.Part("Tower" + i, root, sky, at);
                tower.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var back = s.Part("Sky", root, sky).GetComponent<MeshRenderer>();
            back.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            back.receiveShadows = false;
        }

        /// <summary> Whatever stands between the eye and the fight is taken away while it does </summary>
        public void Clear(Vector3 eye, Vector3 at)
        {
            Vector2 a = new Vector2(eye.x, eye.z), d = new Vector2(at.x, at.z) - a;
            foreach (var t in standing)
            {
                Vector2 p = new Vector2(t.position.x, t.position.z) - a;
                float u = Mathf.Clamp(Vector2.Dot(p, d) / d.sqrMagnitude, -0.2f, 0.85f);
                bool bell = t.position.z > 25f;
                t.gameObject.SetActive((p - d * u).magnitude > (bell ? 7f : 3.2f));
            }
        }
    }
}
