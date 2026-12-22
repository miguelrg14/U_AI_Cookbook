// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.SmartObjects
{
    /// <summary>
    ///     A village where the objects say what they give and people choose. Put a new object and they use it, though nobody
    ///     told them about it. Click on somebody to see what they were offered and what each offer was worth to them.
    /// </summary>
    public class VillageDemo : MonoBehaviour, IAIDebugLabel
    {
        static readonly string[] NeedNames = { "Food", "Energy", "Fun", "Company", "Wash", "Purse" };
        static readonly Color[] Ink = { new Color(0.95f, 0.6f, 0.3f), new Color(0.55f, 0.6f, 1f), new Color(0.98f, 0.45f, 0.6f), new Color(0.98f, 0.83f, 0.38f), new Color(0.4f, 0.82f, 0.95f), new Color(0.55f, 0.85f, 0.5f) };
        static readonly string[] WayNames = { "Best per hour", "Forgets the clock", "Worst need first", "By lot" };
        static readonly string[] WayTexts =
        {
            "How much better I would be, for each hour it takes to go and to do it.",
            "How much better I would be, however far or long it is.",
            "Whatever is nearest for the need that hurts most.",
            "Anything that would do me some good.",
        };
        static readonly Kind[] Tools = { Kind.Bakery, Kind.Tavern, Kind.Well, Kind.Stage, Kind.Bench, Kind.Pond, Kind.Field, Kind.Smithy };
        static readonly Color[] Shirts = { new Color(0.85f, 0.32f, 0.3f), new Color(0.28f, 0.5f, 0.82f), new Color(0.95f, 0.75f, 0.3f), new Color(0.4f, 0.65f, 0.42f), new Color(0.65f, 0.42f, 0.75f), new Color(0.9f, 0.55f, 0.32f), new Color(0.3f, 0.66f, 0.68f), new Color(0.78f, 0.45f, 0.55f), new Color(0.55f, 0.52f, 0.85f), new Color(0.62f, 0.7f, 0.32f), new Color(0.88f, 0.86f, 0.8f), new Color(0.45f, 0.4f, 0.42f) };
        static readonly Color[] Hairs = { new Color(0.2f, 0.14f, 0.12f), new Color(0.55f, 0.32f, 0.16f), new Color(0.85f, 0.66f, 0.34f), new Color(0.75f, 0.35f, 0.16f), new Color(0.75f, 0.75f, 0.78f) };
        static readonly Color[] Skins = { new Color(0.96f, 0.79f, 0.66f), new Color(0.82f, 0.6f, 0.44f), new Color(0.58f, 0.39f, 0.28f) };
        const int Every = 10, Kept = 432; // one point each ten minutes, three days

        Village village;
        Villager chosen;
        Way way;
        int seed = 1, tool = -1;
        float clock, rate = 12f;
        bool paused;
        readonly List<float> past = new List<float>();
        string compared;
        readonly float[] stride = new float[Village.Names.Length], facing = new float[Village.Names.Length];
        readonly Vector2[] seen = new Vector2[Village.Names.Length];

        Camera cam;
        float unit = 60f, left, right;
        Rect panelRect;
        Vector2 scroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, rowStyle, nameStyle, hourStyle;
        float stylesScale = -1f;

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
                cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
            }
            Restart();
        }

        void Restart()
        {
            village = new Village(seed++, way); chosen = village.People[0]; clock = 0f; past.Clear();
            for (int i = 0; i < seen.Length; i++) { seen[i] = village.People[i].At; facing[i] = 1f; }
        }

        void Update()
        {
            HandleInput();
            if (paused) return;
            clock += Mathf.Min(Time.deltaTime, 0.1f) * rate;
            for (int guard = 0; clock >= 1f && guard < 200; guard++)
            {
                clock -= 1f; village.Step();
                if (village.Minute % Every != 0) continue;
                float sum = 0f; foreach (var v in village.People) sum += v.Wellbeing;
                past.Add(sum / village.People.Count); if (past.Count > Kept) past.RemoveAt(0);
            }
            foreach (var v in village.People)
            {
                Vector2 to = v.At, before = seen[v.Id];
                seen[v.Id] = Vector2.Lerp(before, to, 1f - Mathf.Exp(-Time.deltaTime * Mathf.Max(9f, rate * 0.6f)));
                Vector2 moved = seen[v.Id] - before;
                stride[v.Id] += moved.magnitude * 9f;
                if (Mathf.Abs(moved.x) > 0.001f) facing[v.Id] = Mathf.Sign(moved.x);
            }
        }

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.P)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.Tab)) chosen = village.People[(chosen.Id + 1) % village.People.Count];
            for (int i = 0; i < Tools.Length; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) tool = tool == i ? -1 : i;
            Vector2 mouse = Input.mousePosition;
            if (mouse.x < left || mouse.x > right) return;
            Vector2 at = InVillage(mouse);
            if (Input.GetMouseButtonDown(1))
            {
                if (tool >= 0) { tool = -1; return; }
                foreach (var p in village.Places) if (p.Kind != Kind.House && (p.At - at).magnitude < 0.9f) { village.Remove(p); break; }
            }
            if (!Input.GetMouseButtonDown(0)) return;
            if (tool >= 0) { if (village.Clear(at)) { village.Build(Tools[tool], at); tool = -1; } return; }
            float best = 0.55f;
            foreach (var v in village.People) { if (v.Asleep) continue; float d = (seen[v.Id] + new Vector2(0f, 0.3f) - at).magnitude; if (d < best) { best = d; chosen = v; } }
#endif
        }

        float Middle => (left + right - Screen.width) * 0.5f / unit;
        Vector2 InVillage(Vector2 screen) { Vector3 w = cam.ScreenToWorldPoint(screen); return new Vector2(w.x - Middle, w.y); }

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current, panel = Mathf.Min(400f * scale, Screen.width * 0.5f);
            left = HelpSpace.Right > 0f && Screen.width - panel - HelpSpace.Right > 480f * scale ? HelpSpace.Right : 0f;
            right = Screen.width - panel;
            unit = Mathf.Min(Screen.height / 13.4f, (right - left) / 12.9f);
            cam.orthographicSize = Screen.height * 0.5f / unit;
        }

        // ---------------------------------------------------------------- drawing

        static float Hash(float n) { float v = Mathf.Sin(n * 127.1f + 1.3f) * 43758.547f; return v - Mathf.Floor(v); }
        static readonly (float hour, Color light)[] Hours = { (0f, new Color(0.3f, 0.36f, 0.62f)), (5f, new Color(0.34f, 0.4f, 0.66f)), (7f, new Color(1f, 0.86f, 0.74f)), (9f, Color.white), (17f, Color.white), (19.5f, new Color(1f, 0.76f, 0.58f)), (21.5f, new Color(0.42f, 0.44f, 0.7f)), (24f, new Color(0.3f, 0.36f, 0.62f)) };
        static Color LightAt(float hour) { for (int i = 1; i < Hours.Length; i++) if (hour <= Hours[i].hour) return Color.Lerp(Hours[i - 1].light, Hours[i].light, Mathf.InverseLerp(Hours[i - 1].hour, Hours[i].hour, hour)); return Hours[0].light; }

        float night;

        void OnRenderObject()
        {
            if (village == null || Camera.current != cam || !Pen.Begin()) return;
            float hour = village.Hour; Color light = LightAt(hour); night = Mathf.Clamp01((0.85f - light.r) / 0.4f);
            Pen.Light = light;
            Vector2 o = new Vector2(Middle, 0f);
            Ground(o);
            var order = new List<(float y, Place p, Villager v)>();
            foreach (var p in village.Places) order.Add((p.Kind == Kind.Field || p.Kind == Kind.Pond ? 100f : p.At.y - 0.45f, p, null));
            foreach (var v in village.People) if (!v.Asleep) order.Add((seen[v.Id].y, null, v));
            order.Sort((a, b) => b.y.CompareTo(a.y));
            foreach (var (_, p, v) in order) { Pen.Light = light; if (p != null) Draw(p, o); else Draw(v, o); }
            Pen.Light = Color.white;
            Lights(o);
            Offers(o);
            Ghost(o);
            Pen.End();
        }

        void Ground(Vector2 o)
        {
            float h = cam.orthographicSize, w = h * cam.aspect;
            Pen.Box(-w, -h, w * 2f, h * 2f, new Color(0.46f, 0.65f, 0.36f));
            for (int i = 0; i < 150; i++) { var p = new Vector2((Hash(i) - 0.5f) * 30f, (Hash(i + 0.5f) - 0.5f) * 15f); Pen.Oval(p, 0.5f + Hash(i + 0.2f), 0.2f + 0.3f * Hash(i + 0.7f), i % 2 == 0 ? new Color(0.5f, 0.69f, 0.39f, 0.6f) : new Color(0.42f, 0.61f, 0.34f, 0.6f), 16); }
            // Paths, from the well to every door
            Color path = new Color(0.82f, 0.73f, 0.55f);
            foreach (var p in village.Places)
            {
                Vector2 b = o + p.At + new Vector2(0f, p.Kind == Kind.Field || p.Kind == Kind.Pond ? 0.6f : -0.7f), a = o + new Vector2(0f, 0.3f), last = a, side = new Vector2(a.y - b.y, b.x - a.x).normalized;
                for (int i = 1; i <= 12; i++) { float t = i / 12f; Vector2 q = Vector2.Lerp(a, b, t) + side * (Mathf.Sin(t * Mathf.PI) * 0.35f * (p.At.x > 0f ? 1f : -1f)); Pen.Limb(last, q, 0.17f, path); last = q; }
            }
            Pen.Oval(o + new Vector2(0f, 0.45f), 1.2f, 0.75f, path, 32);
            for (int i = 0; i < 90; i++)
            {
                var p = new Vector2((Hash(i + 40f) - 0.5f) * 24f, (Hash(i + 41.5f) - 0.5f) * 13f);
                if (i % 3 != 0) { for (int k = -1; k <= 1; k++) Pen.Taper(p + new Vector2(k * 0.03f, 0f), p + new Vector2(k * 0.08f, 0.14f), 0.015f, 0.003f, new Color(0.34f, 0.54f, 0.28f)); }
                else Pen.Disc(p, 0.045f, Color.Lerp(new Color(1f, 0.95f, 0.8f), new Color(0.98f, 0.6f, 0.65f), Hash(i)), 8);
            }
            // Trees around it
            for (int i = 0; i < 46; i++)
            {
                float a = i * 0.137f * 6.283f; var p = new Vector2(Mathf.Cos(a) * (7.4f + 3.5f * Hash(i + 3f)), 6.2f - 12.6f * Hash(i + 8f));
                if (Mathf.Abs(p.x) < 6.6f) continue;
                Tree(o + p, 0.7f + 0.4f * Hash(i + 5f), i);
            }
        }

        static void Tree(Vector2 p, float s, int i)
        {
            Pen.Oval(p, 0.4f * s, 0.12f * s, new Color(0f, 0f, 0f, 0.18f), 16);
            Pen.Taper(p, p + new Vector2(0f, 0.6f * s), 0.08f * s, 0.05f * s, new Color(0.42f, 0.3f, 0.2f));
            Color leaf = Color.Lerp(new Color(0.27f, 0.5f, 0.28f), new Color(0.4f, 0.6f, 0.28f), Hash(i));
            Pen.Disc(p + new Vector2(0f, 0.85f * s), 0.48f * s, leaf * 0.85f + new Color(0f, 0f, 0f, 0.15f), 22); Pen.Disc(p + new Vector2(-0.12f * s, 0.98f * s), 0.36f * s, leaf, 20);
        }

        static void Hut(Vector2 p, float w, float h, Color wall, Color roof)
        {
            Pen.Oval(p + new Vector2(0.1f, -0.5f), w * 0.62f, 0.16f, new Color(0f, 0f, 0f, 0.2f), 20);
            Pen.Box(p.x - w * 0.5f, p.y - 0.5f, w, h, wall); Pen.Box(p.x + w * 0.2f, p.y - 0.5f, w * 0.3f, h, new Color(0f, 0f, 0f, 0.07f));
            float top = p.y - 0.5f + h;
            Pen.Four(new Vector2(p.x - w * 0.6f, top - 0.06f), new Vector2(p.x - w * 0.42f, top + 0.52f), new Vector2(p.x + w * 0.42f, top + 0.52f), new Vector2(p.x + w * 0.6f, top - 0.06f), roof);
            for (int i = 1; i < 4; i++) Pen.Line(new Vector2(p.x - w * (0.6f - 0.045f * i), top - 0.06f + 0.145f * i), new Vector2(p.x + w * (0.6f - 0.045f * i), top - 0.06f + 0.145f * i), 0.012f, new Color(0f, 0f, 0f, 0.16f));
        }

        void Window(float x, float y, float s, bool on)
        {
            var before = Pen.Light; Color glass = new Color(0.55f, 0.72f, 0.8f);
            Pen.Box(x - s * 0.6f, y - s * 0.6f, s * 1.2f, s * 1.2f, new Color(0.4f, 0.28f, 0.2f));
            if (on && night > 0.1f) { Pen.Light = Color.white; glass = Color.Lerp(glass, new Color(1f, 0.82f, 0.45f), night); }
            Pen.Box(x - s * 0.5f, y - s * 0.5f, s, s, glass);
            Pen.Light = before;
        }

        void Draw(Place place, Vector2 o)
        {
            Vector2 p = o + place.At; Kind k = place.Kind; int i = village.Places.IndexOf(place);
            Color wood = new Color(0.55f, 0.38f, 0.24f), dark = new Color(0.34f, 0.23f, 0.17f), stone = new Color(0.66f, 0.65f, 0.66f);
            if (k == Kind.House)
            {
                Color[] roofs = { new Color(0.72f, 0.36f, 0.28f), new Color(0.38f, 0.48f, 0.62f), new Color(0.6f, 0.5f, 0.32f) };
                Pen.Box(p.x + 0.32f, p.y + 0.55f, 0.18f, 0.5f, stone);
                Hut(p, 1.5f, 0.95f, new Color(0.94f, 0.89f, 0.79f), roofs[i % 3]);
                Pen.Box(p.x - 0.14f, p.y - 0.5f, 0.28f, 0.52f, dark);
                bool asleep = false; foreach (var v in village.People) if (v.Home == place && v.Asleep) asleep = true;
                Window(p.x - 0.47f, p.y + 0.02f, 0.24f, !asleep); Window(p.x + 0.47f, p.y + 0.02f, 0.24f, !asleep);
            }
            else if (k == Kind.Bakery)
            {
                Hut(p, 1.9f, 0.95f, new Color(0.96f, 0.84f, 0.68f), new Color(0.82f, 0.52f, 0.3f));
                Pen.Box(p.x - 0.55f, p.y - 0.3f, 1.1f, 0.42f, dark);
                for (int b = 0; b < 4; b++) { Pen.Oval(p + new Vector2(-0.38f + b * 0.25f, -0.17f), 0.11f, 0.065f, new Color(0.86f, 0.58f, 0.28f), 12); Pen.Oval(p + new Vector2(-0.38f + b * 0.25f, -0.15f), 0.07f, 0.03f, new Color(0.97f, 0.8f, 0.5f), 10); }
                for (int b = 0; b < 6; b++) Pen.Four(new Vector2(p.x - 0.66f + b * 0.22f, p.y + 0.3f), new Vector2(p.x - 0.72f + b * 0.24f, p.y + 0.08f), new Vector2(p.x - 0.48f + b * 0.24f, p.y + 0.08f), new Vector2(p.x - 0.44f + b * 0.22f, p.y + 0.3f), b % 2 == 0 ? new Color(0.88f, 0.36f, 0.3f) : new Color(0.98f, 0.95f, 0.88f));
                for (int s = 0; s < 4; s++) { float t = Mathf.Repeat(Time.time * 0.25f + s * 0.25f, 1f); Pen.Disc(p + new Vector2(0.55f + 0.2f * Mathf.Sin(t * 4f + s), 1f + t * 0.9f), 0.08f + 0.12f * t, new Color(1f, 1f, 1f, 0.4f * (1f - t)), 14); }
            }
            else if (k == Kind.Tavern)
            {
                Hut(p, 2.1f, 1.1f, new Color(0.78f, 0.62f, 0.45f), new Color(0.35f, 0.5f, 0.4f));
                for (int b = -1; b <= 1; b++) Pen.Box(p.x + b * 0.98f - 0.05f, p.y - 0.5f, 0.1f, 1.1f, dark);
                Pen.Box(p.x - 0.17f, p.y - 0.5f, 0.34f, 0.62f, dark); Window(p.x - 0.58f, p.y + 0.12f, 0.3f, true); Window(p.x + 0.58f, p.y + 0.12f, 0.3f, true);
                for (int b = -1; b <= 1; b += 2) { Vector2 q = p + new Vector2(b * 0.75f, -0.9f); Pen.Oval(q + new Vector2(0f, -0.14f), 0.3f, 0.09f, new Color(0f, 0f, 0f, 0.2f), 16); Pen.Box(q.x - 0.03f, q.y - 0.15f, 0.06f, 0.2f, dark); Pen.Oval(q + new Vector2(0f, 0.05f), 0.24f, 0.12f, wood, 18); Pen.Box(q.x - 0.07f, q.y + 0.05f, 0.08f, 0.1f, new Color(0.95f, 0.8f, 0.4f)); }
            }
            else if (k == Kind.Well)
            {
                Pen.Oval(p + new Vector2(0.05f, -0.24f), 0.42f, 0.16f, new Color(0f, 0f, 0f, 0.2f), 20); Pen.Box(p.x - 0.34f, p.y - 0.22f, 0.68f, 0.26f, stone); Pen.Oval(p + new Vector2(0f, -0.22f), 0.34f, 0.12f, stone, 20);
                Pen.Oval(p + new Vector2(0f, 0.04f), 0.34f, 0.13f, stone * 1.15f, 20); Pen.Oval(p + new Vector2(0f, 0.04f), 0.25f, 0.085f, new Color(0.25f, 0.5f, 0.68f), 18);
                foreach (float s in new[] { -0.3f, 0.3f }) Pen.Line(p + new Vector2(s, 0f), p + new Vector2(s, 0.62f), 0.03f, wood);
                Pen.Triangle(p + new Vector2(-0.48f, 0.58f), p + new Vector2(0f, 0.92f), p + new Vector2(0.48f, 0.58f), new Color(0.72f, 0.36f, 0.28f));
            }
            else if (k == Kind.Stage)
            {
                Pen.Oval(p + new Vector2(0f, -0.42f), 1.1f, 0.16f, new Color(0f, 0f, 0f, 0.2f), 24); Pen.Box(p.x - 0.95f, p.y - 0.42f, 1.9f, 0.22f, dark); Pen.Four(p + new Vector2(-0.95f, -0.2f), p + new Vector2(-0.75f, 0.12f), p + new Vector2(0.75f, 0.12f), p + new Vector2(0.95f, -0.2f), wood);
                Pen.Box(p.x - 0.78f, p.y + 0.1f, 1.56f, 0.75f, new Color(0.62f, 0.24f, 0.32f)); for (int b = 0; b < 6; b++) Pen.Box(p.x - 0.74f + b * 0.26f, p.y + 0.1f, 0.1f, 0.75f, new Color(0.72f, 0.3f, 0.38f));
                Pen.Four(p + new Vector2(-0.95f, 0.8f), p + new Vector2(-0.8f, 1.05f), p + new Vector2(0.8f, 1.05f), p + new Vector2(0.95f, 0.8f), new Color(0.95f, 0.8f, 0.42f));
                if (village.Hour >= 17f && village.Hour < 23f)
                {
                    // Whoever plays comes with the stage
                    Body(p + new Vector2(0f, -0.08f), 1f, 0f, new Color(0.25f, 0.22f, 0.35f), new Color(0.75f, 0.35f, 0.16f), Skins[0], 0.05f * Mathf.Sin(Time.time * 6f));
                    Pen.Oval(p + new Vector2(0.06f, 0.2f), 0.13f, 0.1f, new Color(0.78f, 0.48f, 0.22f), 14); Pen.Line(p + new Vector2(0.1f, 0.22f), p + new Vector2(0.34f, 0.36f), 0.02f, dark);
                    for (int s = 0; s < 3; s++) { float t = Mathf.Repeat(Time.time * 0.4f + s / 3f, 1f); Vector2 q = p + new Vector2(0.3f + 0.35f * Mathf.Sin(t * 5f + s * 2f), 0.5f + t * 0.9f); Color c = new Color(1f, 0.9f, 0.5f, 1f - t); Pen.Oval(q, 0.05f, 0.04f, c, 10); Pen.Line(q + new Vector2(0.045f, 0f), q + new Vector2(0.045f, 0.18f), 0.01f, c); }
                }
            }
            else if (k == Kind.Bench)
            {
                Tree(p + new Vector2(0f, 0.3f), 1.25f, 7);
                foreach (float y in new[] { 0f }) { Pen.Oval(p + new Vector2(0f, -0.2f), 0.75f, 0.1f, new Color(0f, 0f, 0f, 0.2f), 18); Pen.Box(p.x - 0.7f, p.y - 0.18f, 0.08f, 0.2f, dark); Pen.Box(p.x + 0.62f, p.y - 0.18f, 0.08f, 0.2f, dark); Pen.Box(p.x - 0.75f, p.y - 0.02f + y, 1.5f, 0.11f, wood); Pen.Box(p.x - 0.75f, p.y + 0.2f, 1.5f, 0.09f, wood * 1.1f); }
            }
            else if (k == Kind.Field)
            {
                Pen.Box(p.x - 1.45f, p.y - 0.95f, 2.9f, 1.75f, new Color(0.52f, 0.38f, 0.25f));
                for (int r = 0; r < 5; r++)
                {
                    float y = p.y - 0.85f + r * 0.36f; Pen.Box(p.x - 1.38f, y, 2.76f, 0.1f, new Color(0.42f, 0.3f, 0.2f));
                    for (int c = 0; c < 13; c++) { Vector2 q = new Vector2(p.x - 1.3f + c * 0.216f, y + 0.05f); float s = 0.8f + 0.4f * Hash(r * 13 + c), b = 0.02f * Mathf.Sin(Time.time * 1.5f + c + r); Pen.Taper(q, q + new Vector2(b, 0.2f * s), 0.025f, 0.015f, new Color(0.62f, 0.68f, 0.3f)); Pen.Oval(q + new Vector2(b, 0.22f * s), 0.035f, 0.075f, new Color(0.93f, 0.77f, 0.36f), 8); }
                }
            }
            else if (k == Kind.Smithy)
            {
                Hut(p, 1.7f, 0.95f, stone, new Color(0.36f, 0.34f, 0.4f));
                Pen.Box(p.x - 0.55f, p.y - 0.5f, 0.75f, 0.62f, new Color(0.16f, 0.13f, 0.14f));
                var before = Pen.Light; Pen.Light = Color.white; float f = 0.8f + 0.2f * Mathf.Sin(Time.time * 9f); if (place.Here > 0) { Pen.Glow(p + new Vector2(-0.18f, -0.3f), 0.55f, new Color(1f, 0.55f, 0.2f, 0.75f * f), 20); Pen.Oval(p + new Vector2(-0.18f, -0.38f), 0.22f, 0.08f, new Color(1f, 0.75f, 0.35f), 14); } Pen.Light = before;
                Pen.Box(p.x + 0.42f, p.y - 0.62f, 0.12f, 0.15f, dark); Pen.Four(p + new Vector2(0.3f, -0.36f), p + new Vector2(0.26f, -0.46f), p + new Vector2(0.68f, -0.46f), p + new Vector2(0.72f, -0.36f), new Color(0.32f, 0.33f, 0.38f));
            }
            else if (k == Kind.Pond)
            {
                Pen.Oval(p, 1.12f, 0.66f, new Color(0.72f, 0.66f, 0.46f), 36); Pen.Oval(p, 1f, 0.56f, new Color(0.34f, 0.6f, 0.74f), 36); Pen.Oval(p + new Vector2(-0.1f, 0.08f), 0.8f, 0.4f, new Color(0.42f, 0.69f, 0.8f), 32);
                for (int r = 0; r < 3; r++) { float t = Mathf.Repeat(Time.time * 0.3f + r * 0.33f, 1f); Pen.Ring(p + new Vector2(-0.4f + r * 0.4f, 0.1f - 0.12f * (r % 2)), 0.05f + 0.22f * t, 0.012f, new Color(1f, 1f, 1f, 0.5f * (1f - t)), 18); }
                for (int r = 0; r < 7; r++) { float a = 0.4f + r * 0.23f; Vector2 q = p + new Vector2(Mathf.Cos(a) * 1.05f, Mathf.Sin(a) * 0.6f); Pen.Taper(q, q + new Vector2(0.03f * Mathf.Sin(Time.time + r), 0.32f), 0.02f, 0.008f, new Color(0.36f, 0.55f, 0.28f)); }
            }
        }

        static void Body(Vector2 at, float side, float walk, Color shirt, Color hair, Color skin, float bob)
        {
            float swing = Mathf.Sin(walk);
            Pen.Oval(at, 0.15f, 0.05f, new Color(0f, 0f, 0f, 0.25f), 12);
            Color dark = new Color(0.26f, 0.22f, 0.26f);
            foreach (int s in new[] { -1, 1 }) Pen.Line(at + new Vector2(s * 0.05f, 0.16f), at + new Vector2(s * 0.05f + swing * s * 0.07f, 0.02f + Mathf.Max(0f, swing * s) * 0.03f), 0.032f, dark);
            at.y += Mathf.Abs(Mathf.Cos(walk)) * 0.02f * (walk == 0f ? 0f : 1f) + bob;
            Pen.Four(at + new Vector2(-0.12f, 0.12f), at + new Vector2(-0.075f, 0.36f), at + new Vector2(0.075f, 0.36f), at + new Vector2(0.12f, 0.12f), shirt);
            foreach (int s in new[] { -1, 1 }) Pen.Limb(at + new Vector2(s * 0.08f, 0.32f), at + new Vector2(s * 0.13f - swing * s * 0.05f, 0.19f), 0.025f, shirt * 0.88f + new Color(0f, 0f, 0f, 0.12f));
            Pen.Disc(at + new Vector2(0f, 0.46f), 0.115f, skin, 18); Pen.Oval(at + new Vector2(-0.02f * side, 0.51f), 0.125f, 0.085f, hair, 16);
            foreach (float e in new[] { 0.015f, 0.075f }) Pen.Disc(at + new Vector2(e * side, 0.45f), 0.013f, new Color(0.12f, 0.1f, 0.12f), 6);
        }

        void Draw(Villager v, Vector2 o)
        {
            Vector2 p = o + seen[v.Id]; int i = v.Id; bool moving = v.Walking; float bob = 0f, side = facing[i];
            if (v == chosen) { Pen.Ring(p, 0.26f, 0.045f, new Color(1f, 0.95f, 0.6f), 26); }
            if (!moving && v.Place != null) { side = v.Place.At.x + Middle >= p.x ? 1f : -1f; if (v.Place.Kind == Kind.Stage) bob = 0.03f * Mathf.Abs(Mathf.Sin(Time.time * 5f + i)); else if (v.Doing.Gives[5] > 0f) bob = -0.05f * Mathf.Abs(Mathf.Sin(Time.time * 4f + i)); }
            Body(p, side, moving ? stride[i] : 0f, Shirts[i % Shirts.Length], Hairs[i * 3 % Hairs.Length], Skins[i * 2 % 3], bob);
            if (!moving && v.Place != null)
            {
                Kind k = v.Place.Kind; Color wood = new Color(0.5f, 0.35f, 0.22f);
                if (k == Kind.Pond) { Vector2 tip = p + new Vector2(side * 0.42f, 0.5f), water = o + v.Place.At + (seen[i] - v.Place.At) * 0.45f; Pen.Line(p + new Vector2(side * 0.12f, 0.2f), tip, 0.014f, wood); Pen.Line(tip, water, 0.005f, Color.white); Pen.Disc(water, 0.035f, new Color(0.9f, 0.3f, 0.3f), 8); }
                if (k == Kind.Field || k == Kind.Smithy) { float a = (60f - 70f * Mathf.Abs(Mathf.Sin(Time.time * 4f + i))) * Mathf.Deg2Rad; Vector2 hand = p + new Vector2(side * 0.13f, 0.2f), end = hand + new Vector2(Mathf.Cos(a) * side, Mathf.Sin(a)) * 0.32f; Pen.Line(hand, end, 0.016f, wood); Pen.Disc(end, 0.045f, new Color(0.7f, 0.72f, 0.76f), 8); }
            }
            // Something is missing badly
            int worst = 0; for (int n = 1; n < 5; n++) if (v.Needs[n] < v.Needs[worst]) worst = n;
            if (v.Needs[worst] < 0.2f) { var before = Pen.Light; Pen.Light = Color.white; Vector2 q = p + new Vector2(0f, 0.78f + 0.03f * Mathf.Sin(Time.time * 6f)); Pen.Disc(q, 0.09f, Ink[worst], 14); Pen.Box(q.x - 0.013f, q.y - 0.015f, 0.026f, 0.07f, Color.white); Pen.Disc(q + new Vector2(0f, -0.045f), 0.014f, Color.white, 6); Pen.Light = before; }
        }

        void Lights(Vector2 o)
        {
            foreach (var p in village.Places)
            {
                Vector2 q = o + p.At;
                if (night > 0.05f)
                {
                    if (p.Kind == Kind.Tavern) Pen.Glow(q + new Vector2(0f, -0.4f), 1.9f, new Color(1f, 0.7f, 0.35f, 0.34f * night), 30);
                    if (p.Kind == Kind.Stage && village.Hour < 23f && village.Hour > 12f) Pen.Glow(q, 2f, new Color(1f, 0.8f, 0.45f, 0.36f * night), 30);
                }
                if (p.Kind != Kind.House) continue;
                foreach (var v in p.Taken)
                    if (v != null && v.Asleep) for (int s = 0; s < 3; s++) { float t = Mathf.Repeat(Time.time * 0.3f + s / 3f + p.At.x, 1f); Vector2 z = q + new Vector2(0.5f + 0.15f * Mathf.Sin(t * 5f), 0.9f + t * 0.7f); float r = 0.05f + 0.05f * t; Color c = new Color(1f, 1f, 1f, 0.8f * (1f - t)); Pen.Line(z + new Vector2(-r, r), z + new Vector2(r, r), 0.012f, c); Pen.Line(z + new Vector2(r, r), z + new Vector2(-r, -r), 0.012f, c); Pen.Line(z + new Vector2(-r, -r), z + new Vector2(r, -r), 0.012f, c); }
            }
        }

        /// <summary> What was offered to the chosen one: the wider, the more it was worth </summary>
        void Offers(Vector2 o)
        {
            if (chosen == null || chosen.Asleep || chosen.Offers.Count == 0) return;
            Vector2 a = o + seen[chosen.Id] + new Vector2(0f, 0.3f); float top = chosen.Offers[0].Score;
            for (int i = Mathf.Min(6, chosen.Offers.Count) - 1; i >= 0; i--)
            {
                var f = chosen.Offers[i]; if (f.Place.Gone) continue;
                bool taken = f.Place == chosen.Place && f.Advert == chosen.Doing; Vector2 b = o + f.Place.At;
                Color c = Ink[(int)f.Advert.Main]; c.a = taken ? 0.85f : 0.3f;
                Pen.Taper(a, b, 0.012f, 0.02f + 0.07f * f.Score / top, c); Pen.Disc(b, 0.07f + 0.07f * f.Score / top, c, 16);
            }
        }

        void Ghost(Vector2 o)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            Vector2 m = Input.mousePosition;
            if (tool < 0 || m.x < left || m.x > right) return;
            Vector2 at = InVillage(m);
            Pen.Ring(o + at, 0.95f, 0.06f, village.Clear(at) ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.4f, 0.35f), 32);
#endif
        }

        public Vector3 LabelPosition => chosen == null ? Vector3.zero : new Vector3(Middle + seen[chosen.Id].x, seen[chosen.Id].y + 1.1f, 0f);
        public string DebugLabel => chosen == null ? null : chosen.Doing == null ? $"{chosen.Name}: nothing on offer" : $"{chosen.Name}: {chosen.Doing.Name.ToLower()}" + (chosen.Offers.Count > 0 ? $", best of {chosen.Offers.Count} offers" : "");

        // ---------------------------------------------------------------- panel

        void OnGUI()
        {
            if (village == null || cam == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);
            DrawTexts(scale);

            float margin = 12f * scale, top = margin + 40f * scale, width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            GUILayout.BeginArea(panelRect);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);
            GUILayout.Label("Smart objects", titleStyle);
            GUILayout.Label("Each object says what it gives. People know nothing about objects: they weigh the offers.", smallStyle);

            GUILayout.Label("PUT SOMETHING NEW", headerStyle);
            var names = new string[Tools.Length]; for (int i = 0; i < names.Length; i++) names[i] = $"{Tools[i].Name} ({i + 1})";
            int t = GUILayout.SelectionGrid(tool, names, 4, buttonStyle);
            if (t != tool) tool = t;
            GUILayout.Label(tool >= 0 ? "Now click on a free place." : "Right click on something takes it away.", smallStyle);

            GUILayout.Label($"{chosen.Name.ToUpper()}, {What(chosen).ToUpper()}", headerStyle);
            for (int i = 0; i < 6; i++) Bar(NeedNames[i], chosen.Needs[i], i == 5 ? $"{chosen.Coins:F0}" : $"{chosen.Needs[i] * 100f:F0} %", Ink[i], scale);
            GUILayout.Label("WHAT THERE WAS TO CHOOSE FROM", headerStyle);
            for (int i = 0; i < 6; i++) OfferRow(i, scale);
            GUILayout.Label("The colours say which need each offer is good for. A house is only for who lives in it.", smallStyle);

            GUILayout.Label("HOW THEY CHOOSE", headerStyle);
            int w = GUILayout.SelectionGrid((int)way, WayNames, 2, buttonStyle);
            if (w != (int)way) { way = (Way)w; village.Way = way; }
            GUILayout.Label(WayTexts[w], smallStyle);
            GUILayout.Label("HOW WELL THEY ARE, THREE DAYS", headerStyle);
            Chart(scale);
            if (GUILayout.Button("Compare the four ways, ten days", buttonStyle)) Compare();
            if (compared != null) GUILayout.Label(compared, labelStyle);

            GUILayout.Label($"Minutes per second  {rate:F0}", labelStyle);
            rate = Mathf.Pow(10f, GUILayout.HorizontalSlider(Mathf.Log10(rate), 0.3f, 2.6f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Again (R)", buttonStyle)) Restart();
            if (GUILayout.Button(paused ? "Go on (P)" : "Pause (P)", buttonStyle)) paused = !paused;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        static string What(Villager v) => v.Doing == null ? "looking around" : v.Walking ? $"off to: {v.Doing.Name}" : v.Doing.Name;

        void Compare()
        {
            compared = "";
            for (int w = 0; w < 4; w++)
            {
                double sum = 0, bad = 0;
                for (int s = 0; s < 3; s++) { var v = new Village(100 + s, (Way)w); v.Run(10); sum += v.Average / 3; bad += v.TroubleShare / 3; }
                compared += (w > 0 ? "\n" : "") + $"{WayNames[w]}: {sum * 100:F0} % well, {bad * 100:F1} % in need";
            }
        }

        void OfferRow(int i, float scale)
        {
            Rect r = GUILayoutUtility.GetRect(10f, 21f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint || i >= chosen.Offers.Count || chosen.Offers[i].Score < 0.005f) return;
            var o = chosen.Offers[i]; float label = 165f * scale, number = 44f * scale, sum = 0f;
            bool taken = o.Place == chosen.Place && o.Advert == chosen.Doing;
            if (taken) Fill(r, new Color(1f, 1f, 1f, 0.1f));
            GUI.Label(new Rect(r.x + 3f * scale, r.y, label, r.height), o.Advert.Name, rowStyle);
            foreach (float p in o.Part) if (p > 0f) sum += p;
            float x = r.x + label, full = (r.width - label - number) * o.Score / Mathf.Max(1e-4f, chosen.Offers[0].Score);
            for (int n = 0; n < 6; n++) { if (o.Part[n] <= 0f || sum <= 0f) continue; float w = full * o.Part[n] / sum; Fill(new Rect(x, r.y + r.height * 0.22f, w, r.height * 0.56f), Ink[n]); x += w; }
            GUI.Label(new Rect(r.xMax - number + 6f * scale, r.y, number, r.height), $"{o.Score:F2}", rowStyle);
        }

        void Bar(string name, float value, string text, Color color, float scale)
        {
            Rect r = GUILayoutUtility.GetRect(10f, 19f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            float label = 80f * scale, number = 44f * scale;
            GUI.Label(new Rect(r.x + 3f * scale, r.y, label, r.height), name, rowStyle);
            var bar = new Rect(r.x + label, r.y + r.height * 0.25f, r.width - label - number, r.height * 0.5f);
            Fill(bar, new Color(1f, 1f, 1f, 0.08f)); Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(value), bar.height), color);
            GUI.Label(new Rect(bar.xMax + 6f * scale, r.y, number, r.height), text, rowStyle);
        }

        void Chart(float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 58f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            Fill(rect, new Color(0f, 0f, 0f, 0.35f));
            const int columns = 144; float w = rect.width / columns; int start = village.Minute / Every - past.Count + 1;
            for (int c = 0; c < columns; c++)
            {
                int i = c * Kept / columns; float hour = (start + i) * Every % 1440 / 60f;
                if (Village.Dark(hour)) Fill(new Rect(rect.x + c * w, rect.y, w + 0.5f, rect.height), new Color(0.3f, 0.36f, 0.7f, 0.25f));
                if (i >= past.Count) continue;
                float v = Mathf.Clamp01((past[i] - 0.4f) / 0.6f); // from 40 to 100 %
                Fill(new Rect(rect.x + c * w, rect.yMax - rect.height * v, w + 0.5f, rect.height * v), new Color(0.45f, 0.8f, 0.6f, 0.85f));
            }
        }

        void DrawTexts(float scale)
        {
            if (Event.current.type != EventType.Repaint) return;
            var r = new Rect(left + 16f * scale, 12f * scale, 300f * scale, 34f * scale);
            string time = $"Day {village.Day}, {(int)village.Hour:00}:{village.Minute % 60:00}";
            GUI.color = new Color(0f, 0f, 0f, 0.6f); GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), time, hourStyle); GUI.color = Color.white; GUI.Label(r, time, hourStyle);
            if (chosen.Asleep) return;
            Vector3 p = cam.WorldToScreenPoint(new Vector3(Middle + seen[chosen.Id].x, seen[chosen.Id].y - 0.14f, 0f));
            var n = new Rect(p.x - 100f, Screen.height - p.y - 2f, 200f, 22f * scale);
            GUI.color = new Color(0f, 0f, 0f, 0.7f); GUI.Label(new Rect(n.x + 1.5f, n.y + 1.5f, n.width, n.height), chosen.Name, nameStyle); GUI.color = Color.white; GUI.Label(n, chosen.Name, nameStyle);
        }

        static void Fill(Rect rect, Color color) { GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = Color.white; }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;
            panelStyle = CookbookSkin.PanelStyle(scale, Mathf.RoundToInt(16 * scale));
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, CookbookSkin.Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            rowStyle = Label(13, scale, FontStyle.Normal, Color.white); rowStyle.alignment = TextAnchor.MiddleLeft; rowStyle.wordWrap = false;
            nameStyle = Label(15, scale, FontStyle.Bold, new Color(1f, 0.96f, 0.75f)); nameStyle.alignment = TextAnchor.UpperCenter; nameStyle.wordWrap = false;
            hourStyle = Label(24, scale, FontStyle.Bold, Color.white); hourStyle.wordWrap = false;
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(11.5f, scale), fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset(2, 2, 5, 5) };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale), fontStyle = style, wordWrap = true, normal = { textColor = color }
        };
    }
}
