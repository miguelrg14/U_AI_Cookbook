// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.DialogueRules
{
    /// <summary>
    ///     Four travellers walk round a road and talk about what happens to them. The panel opens the last decision: the facts
    ///     that were known, and the lines that could have been said with each of their conditions.
    /// </summary>
    public class DialogueDemo : MonoBehaviour, IAIDebugLabel
    {
        static readonly string[] ChoiceNames = { "Most specific", "Any that fits", "Only the event" };
        static readonly string[] ChoiceTexts =
        {
            "Of all the lines whose conditions hold, the one that asks for most. Special lines win by themselves.",
            "Any line whose conditions hold, by chance. Nothing is wrong, but nobody seems to notice much.",
            "The usual shortcut: any line written for the event, without looking at the conditions. Count the wrong ones.",
        };
        static readonly Dictionary<string, Color> Ink = new Dictionary<string, Color>
        {
            { "mara", new Color(0.45f, 0.8f, 0.5f) }, { "odo", new Color(0.96f, 0.68f, 0.32f) }, { "pip", new Color(0.98f, 0.86f, 0.36f) }, { "sable", new Color(0.72f, 0.62f, 0.95f) },
        };
        static readonly Dictionary<string, Color> PlaceInk = new Dictionary<string, Color>
        {
            { "meadow", new Color(0.4f, 0.6f, 0.3f) }, { "forest", new Color(0.2f, 0.42f, 0.27f) }, { "bridge", new Color(0.5f, 0.42f, 0.32f) }, { "village", new Color(0.52f, 0.5f, 0.32f) },
            { "ruins", new Color(0.46f, 0.47f, 0.42f) }, { "marsh", new Color(0.31f, 0.38f, 0.27f) }, { "pass", new Color(0.86f, 0.9f, 0.96f) }, { "lake", new Color(0.42f, 0.56f, 0.4f) },
        };

        struct Candidate { public Rule Rule; public bool[] Holds; public bool Fits, Tired, Chosen; }

        Journey journey;
        RuleBook book;
        Camera cam;
        int seed = 1;
        float speed = 1f, unit = 60f, left, right;
        bool paused;
        Spoken shown;
        readonly List<Candidate> candidates = new List<Candidate>();
        readonly List<string> facts = new List<string>();
        int wrong, hidden;

        Rect panelRect;
        Vector2 scroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, lineStyle, bubbleStyle, nameStyle, logStyle, mapStyle;
        float stylesScale = -1f;

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
            }
            book = RuleBook.Read(Resources.Load<TextAsset>("Lines").text);
            Restart();
        }

        void Restart()
        {
            journey = new Journey(book, seed++) { Road = 4f };
            shown = null; wrong = 0;
            candidates.Clear(); facts.Clear();
        }

        void Update()
        {
            HandleInput();
            if (paused) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f) * speed;
            for (; dt > 0f; dt -= 0.05f)
            {
                journey.Step(Mathf.Min(dt, 0.05f));
                if (journey.Now != null && journey.Now != shown) Open(journey.Now);
            }
        }

        /// <summary> Keeps what was known and what could have been said at this moment, since both change at once </summary>
        void Open(Spoken now)
        {
            shown = now;
            if (now.Wrong) wrong++;
            candidates.Clear(); facts.Clear(); hidden = 0;
            var used = new HashSet<int>();
            foreach (var rule in book.Shelf(now.Concept, now.Who.Name))
            {
                var c = new Candidate { Rule = rule, Holds = new bool[rule.Criteria.Length], Fits = true, Chosen = rule == now.Rule };
                for (int i = 0; i < c.Holds.Length; i++) { c.Holds[i] = rule.Criteria[i].Holds(journey.Query); c.Fits &= c.Holds[i]; used.Add(rule.Criteria[i].Key); }
                c.Tired = !c.Chosen && rule.RestUntil > journey.Time;
                candidates.Add(c);
            }
            // The one said first, then those that fitted, then those that missed by least
            candidates.Sort((a, b) => Order(b).CompareTo(Order(a)));
            hidden = Mathf.Max(0, candidates.Count - 6);
            if (hidden > 0) candidates.RemoveRange(6, hidden);
            foreach (var f in journey.Query.Values)
                if (used.Contains(f.Key)) facts.Add(Words.Name(f.Key) + " = " + Words.Name(f.Value));
        }

        static int Order(Candidate c) => (c.Chosen ? 1000 : 0) + (c.Fits ? 100 : 0) + 2 * System.Array.FindAll(c.Holds, h => h).Length - c.Rule.Score;

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.P)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.Alpha1)) journey.SetRain(!journey.Raining);
            if (Input.GetKeyDown(KeyCode.Alpha2)) journey.Howl();
            if (Input.GetKeyDown(KeyCode.Alpha3)) journey.BreakBridge(!journey.BridgeBroken);
            if (Input.GetKeyDown(KeyCode.Alpha4)) journey.Discover("food");
            if (Input.GetKeyDown(KeyCode.Alpha5)) journey.Discover("coins");
            if (Input.GetKeyDown(KeyCode.Alpha6)) journey.Discover("bones");
            if (cam == null || !Input.GetMouseButtonDown(0)) return;
            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (panelRect.Contains(mouse) || mouse.x < HelpSpace.Right) return;
            Vector2 at = cam.ScreenToWorldPoint(Input.mousePosition);
            foreach (var t in journey.Party)
                if (Mathf.Abs(at.x - PlaceOf(t).x) < 0.55f && at.y > PlaceOf(t).y - 0.2f && at.y < PlaceOf(t).y + 2.1f) { journey.Hit(t, 18f); return; }
#endif
        }

        // ---------------------------------------------------------------- the road

        const float Span = Journey.PlaceLength;
        static float Mod(float a, float b) => a - Mathf.Floor(a / b) * b;
        static string PlaceAt(float x) => Journey.Places[(int)(Mod(x, Span * Journey.Places.Length) / Span)];
        static float Hash(float n) => Mod(Mathf.Sin(n * 127.1f + 3.7f) * 43758.547f, 1f);

        /// <summary> Height of the ground; the river has a bed under the bridge </summary>
        float Ground(float x)
        {
            float s = Mod(x, Span * Journey.Places.Length), y = 0.16f * Mathf.Sin(x * 0.35f) + 0.1f * Mathf.Sin(x * 0.83f + 1f);
            float pass = s - Span * 6f;
            if (pass > 0f && pass < Span) y += 2.3f * Mathf.Pow(Mathf.Sin(pass / Span * Mathf.PI), 2f);
            float river = s - Span * 2f;
            y *= 1f - Bump(river, 18f, 34f, 3f);
            y -= 2.1f * Bump(river, 21f, 31f, 2.4f);
            return y;
        }

        static float Bump(float x, float from, float to, float soft) => Mathf.SmoothStep(0f, 1f, (x - from) / soft) * Mathf.SmoothStep(0f, 1f, (to - x) / soft);

        /// <summary> Where feet go: over the planks while there are any </summary>
        float Walk(float x)
        {
            float river = Mod(x, Span * Journey.Places.Length) - Span * 2f;
            if (!journey.BridgeBroken && river > 18.5f && river < 33.5f) return Mathf.Max(Ground(x), 0.05f - 0.25f * Mathf.Sin((river - 18.5f) / 15f * Mathf.PI));
            return Ground(x);
        }

        static readonly float[] Offsets = { 2.1f, -0.9f, 0.7f, -2.5f }; // mara leads and sable closes

        float RoadOf(Traveller t) => journey.Road + Offsets[System.Array.IndexOf(journey.Party, t)];
        Vector2 PlaceOf(Traveller t) { float x = RoadOf(t); return new Vector2(x - journey.Road + Shift, Walk(x) + Base); }

        float Shift => (left + right - Screen.width) * 0.5f / unit;
        const float Base = -1.6f;

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current, panel = Mathf.Min(430f * scale, Screen.width * 0.5f);
            left = HelpSpace.Right > 0f && Screen.width - panel - HelpSpace.Right > 480f * scale ? HelpSpace.Right : 0f;
            right = Screen.width - panel;
            unit = Mathf.Min(Screen.height / 10.5f, (right - left) / 9f);
            cam.orthographicSize = Screen.height * 0.5f / unit;
        }

        static readonly Color[] SkyTop = { new Color(0.03f, 0.04f, 0.12f), new Color(0.3f, 0.34f, 0.56f), new Color(0.3f, 0.56f, 0.86f), new Color(0.34f, 0.28f, 0.5f) };
        static readonly Color[] SkyLow = { new Color(0.1f, 0.13f, 0.27f), new Color(0.96f, 0.66f, 0.5f), new Color(0.76f, 0.88f, 0.95f), new Color(0.98f, 0.56f, 0.34f) };
        static readonly Color[] Lights = { new Color(0.34f, 0.4f, 0.62f), new Color(0.88f, 0.76f, 0.74f), Color.white, new Color(0.95f, 0.72f, 0.62f) };

        static Color ByHour(Color[] c, float hour)
        {
            // Night, dawn at 6, day from 8 to 18, dusk at 20
            if (hour < 5f || hour >= 21.5f) return c[0];
            if (hour < 6.5f) return Color.Lerp(c[0], c[1], (hour - 5f) / 1.5f);
            if (hour < 8.5f) return Color.Lerp(c[1], c[2], (hour - 6.5f) / 2f);
            if (hour < 17.5f) return c[2];
            if (hour < 19.5f) return Color.Lerp(c[2], c[3], (hour - 17.5f) / 2f);
            return Color.Lerp(c[3], c[0], (hour - 19.5f) / 2f);
        }

        Color light;
        float halfW, halfH, X0; // X0: position on the road of the middle of the screen

        void OnRenderObject()
        {
            if (journey == null || Camera.current != cam || !Pen.Begin()) return;
            halfH = cam.orthographicSize; halfW = halfH * cam.aspect; X0 = journey.Road - Shift;
            light = ByHour(Lights, journey.Hour);
            if (journey.Raining) light = Color.Lerp(light, light * new Color(0.62f, 0.68f, 0.76f), 0.8f);
            light.a = 1f;
            DrawSky();
            Pen.Light = light;
            DrawFar();
            DrawBehind();
            DrawGround();
            DrawParty();
            DrawFront();
            Pen.Light = Color.white;
            DrawWeather();
            Pen.End();
        }

        void DrawSky()
        {
            Color top = ByHour(SkyTop, journey.Hour), low = ByHour(SkyLow, journey.Hour);
            if (journey.Raining) { Color g = new Color(0.42f, 0.46f, 0.52f) * light.grayscale; top = Color.Lerp(top, g * 0.8f, 0.75f); low = Color.Lerp(low, g * 1.2f, 0.75f); top.a = low.a = 1f; }
            Pen.Blend(new Vector2(-halfW, Base - 0.5f), new Vector2(halfW, Base - 0.5f), new Vector2(halfW, halfH), new Vector2(-halfW, halfH), low, top);
            float dark = Mathf.InverseLerp(0.7f, 0.3f, light.grayscale) * (journey.Raining ? 0f : 1f);
            if (dark > 0f)
                for (int i = 0; i < 110; i++)
                    Pen.Disc(new Vector2((Hash(i) * 2f - 1f) * halfW, Mathf.Lerp(0f, halfH, Hash(i + 300))), 0.012f + 0.02f * Hash(i + 700), Pen.Fade(Color.white, dark * (0.45f + 0.4f * Mathf.Sin(Time.time * (1f + Hash(i)) + i))), 8);
            float day = (journey.Hour - 6f) / 15f, night = Mod(journey.Hour - 21f, 24f) / 9f;
            float middle = Shift, reach = (right - left) * 0.5f / unit;
            if (journey.Raining) return;
            if (day > 0f && day < 1f)
            {
                var at = new Vector2(middle + (day * 2f - 1f) * reach, Base + 5.3f * Mathf.Sin(day * Mathf.PI));
                Pen.Glow(at, 2.4f, new Color(1f, 0.86f, 0.55f, 0.55f)); Pen.Disc(at, 0.42f, new Color(1f, 0.95f, 0.78f), 32);
            }
            else if (night > 0f && night < 1f)
            {
                var at = new Vector2(middle + (night * 2f - 1f) * reach, Base + 5.3f * Mathf.Sin(night * Mathf.PI));
                Pen.Glow(at, 1.6f, new Color(0.7f, 0.8f, 1f, 0.3f)); Pen.Disc(at, 0.34f, new Color(0.93f, 0.95f, 1f), 32); Pen.Disc(at + new Vector2(0.1f, 0.06f), 0.06f, new Color(0.8f, 0.84f, 0.92f), 12); Pen.Disc(at + new Vector2(-0.1f, -0.08f), 0.09f, new Color(0.82f, 0.86f, 0.94f), 12);
            }
        }

        void DrawFar()
        {
            Color haze = ByHour(SkyLow, journey.Hour); haze.a = 1f;
            for (int layer = 0; layer < 3; layer++)
            {
                float slow = 0.06f + layer * 0.11f, step = 0.3f, high = 3.1f - layer * 0.95f, lx = X0 * slow;
                Color c = Color.Lerp(new Color(0.45f, 0.53f, 0.68f), new Color(0.27f, 0.42f, 0.36f), layer * 0.5f);
                for (float x = Mathf.Floor((lx - halfW) / step) * step; x < lx + halfW; x += step)
                {
                    float a = Ridge(x, layer) * high, b = Ridge(x + step, layer) * high;
                    Pen.Four(new Vector2(x - lx, Base - 0.8f), new Vector2(x - lx, Base + a), new Vector2(x + step - lx, Base + b), new Vector2(x + step - lx, Base - 0.8f), c);
                    if (layer == 0) // snow on the highest
                    {
                        float s = 2.05f;
                        if (a > s || b > s) Pen.Four(new Vector2(x - lx, Base + Mathf.Min(a, s)), new Vector2(x - lx, Base + a), new Vector2(x + step - lx, Base + b), new Vector2(x + step - lx, Base + Mathf.Min(b, s)), new Color(0.84f, 0.88f, 0.95f));
                    }
                }
            }
        }

        static float Ridge(float x, int layer) => layer == 0
            ? 0.42f + 0.32f * Mathf.Abs(Mathf.Sin(x * 0.42f + 1f)) + 0.2f * Mathf.Abs(Mathf.Sin(x * 1.13f)) + 0.05f * Mathf.Sin(x * 3.7f)
            : 0.5f + 0.27f * Mathf.Sin(x * 0.5f + layer * 2f) + 0.14f * Mathf.Sin(x * 1.3f + layer) + (layer == 2 ? 0.05f * Mathf.Abs(Mathf.Sin(x * 6f)) : 0f);

        void DrawGround()
        {
            const float step = 0.25f;
            for (float x = Mathf.Floor((X0 - halfW) / step) * step; x < X0 + halfW; x += step)
            {
                float s = Mod(x, Span) / Span;
                // Colours melt into the next place
                Color c = PlaceInk[PlaceAt(x)];
                c = Color.Lerp(c, PlaceInk[PlaceAt(x + Span)], Mathf.InverseLerp(0.92f, 1.08f, s));
                c = Color.Lerp(c, PlaceInk[PlaceAt(x - Span)], Mathf.InverseLerp(0.08f, -0.08f, s));
                float a = Ground(x) + Base, b = Ground(x + step) + Base, sx = x - X0;
                Pen.Four(new Vector2(sx, -halfH), new Vector2(sx, a), new Vector2(sx + step, b), new Vector2(sx + step, -halfH), c * new Color(0.62f, 0.6f, 0.6f));
                Pen.Four(new Vector2(sx, a - 0.75f), new Vector2(sx, a), new Vector2(sx + step, b), new Vector2(sx + step, b - 0.75f), c);
                Color path = Color.Lerp(c, new Color(0.72f, 0.6f, 0.44f), 0.55f);
                Pen.Four(new Vector2(sx, a - 0.3f), new Vector2(sx, a - 0.1f), new Vector2(sx + step, b - 0.1f), new Vector2(sx + step, b - 0.3f), path);
                float river = Mod(x, Span * Journey.Places.Length) - Span * 2f;
                if (river > 20f && river < 34f && a < Base - 0.75f)
                    Pen.Blend(new Vector2(sx, Base - 0.8f + 0.04f * Mathf.Sin(x * 4f + Time.time * 3f)), new Vector2(sx + step, Base - 0.8f + 0.04f * Mathf.Sin((x + step) * 4f + Time.time * 3f)), new Vector2(sx + step, b), new Vector2(sx, a), new Color(0.35f, 0.62f, 0.75f, 0.92f), new Color(0.12f, 0.3f, 0.42f, 0.95f));
            }
        }

        // Each thing stands in its own slot of the road, always the same

        void Slots(float gap, System.Action<string, float, float> draw)
        {
            for (float i = Mathf.Floor((X0 - halfW - 2f) / gap); i < (X0 + halfW + 2f) / gap; i++)
            {
                float n = Mod(i, Mathf.Round(Span * Journey.Places.Length / gap)), x = (i + 0.7f * Hash(n)) * gap;
                draw(PlaceAt(x), x, n);
            }
        }

        void DrawBehind()
        {
            // The lake is behind the road
            float loop = Span * Journey.Places.Length, lake = Mathf.Floor(X0 / loop) * loop + Span * 7f;
            for (int k = -1; k < 2; k++)
            {
                float a = Mathf.Max(lake + k * loop + 5f - X0, -halfW), b = Mathf.Min(lake + k * loop + Span - 3f - X0, halfW);
                if (b <= a) continue;
                Pen.Blend(new Vector2(a, Base + 1.05f), new Vector2(b, Base + 1.05f), new Vector2(b, Base - 0.6f), new Vector2(a, Base - 0.6f), new Color(0.62f, 0.78f, 0.88f), new Color(0.24f, 0.46f, 0.6f));
                for (int i = 0; i < 40; i++) { float x = Mod(Hash(i) * 60f - X0 * 0.8f, b - a) + a; Pen.Box(x, Base + 0.2f + 0.8f * Hash(i + 50), 0.3f + 0.5f * Hash(i + 80), 0.02f, new Color(1f, 1f, 1f, 0.2f + 0.2f * Mathf.Sin(Time.time * 2f + i))); }
            }
            Slots(1.9f, (place, x, n) =>
            {
                float s = x - X0, y = Ground(x) + Base - 0.02f, h = Hash(n + 90f);
                var at = new Vector2(s, y);
                switch (place)
                {
                    case "meadow": if (h < 0.3f) Bush(at, 0.5f + h, new Color(0.3f, 0.5f, 0.27f)); else if (h > 0.9f) Tree(at, 2.6f, new Color(0.36f, 0.58f, 0.3f), n); break;
                    case "forest": Tree(at, 3f + 2.2f * h, Color.Lerp(new Color(0.15f, 0.36f, 0.24f), new Color(0.27f, 0.46f, 0.25f), Hash(n + 5f)), n); break;
                    case "village": if (n % 2f == 0f) House(at, h, n); else if (h > 0.6f) Tree(at, 2.2f, new Color(0.4f, 0.55f, 0.28f), n); break;
                    case "ruins": if (h < 0.7f) Column(at, 0.8f + 2.6f * h, h > 0.45f); else Bush(at, 0.5f, new Color(0.35f, 0.45f, 0.3f)); break;
                    case "marsh": Reeds(at, h, n); break;
                    case "pass": if (h < 0.55f) Pine(at, 1.6f + 1.6f * h); else if (h > 0.8f) Rock(at, 0.5f + 0.4f * h, true); break;
                    case "lake": if (h < 0.25f) Reeds(at, h, n); else if (h > 0.85f) Tree(at, 2.6f, new Color(0.42f, 0.6f, 0.34f), n); break;
                    default: if (h < 0.4f && Ground(x) > -0.6f) Rock(at, 0.4f + h * 0.6f, false); else if (h > 0.8f && Ground(x) > -0.4f) Tree(at, 2.8f, new Color(0.33f, 0.5f, 0.3f), n); break;
                }
            });
            Bridge();
        }

        void DrawFront()
        {
            Slots(0.62f, (place, x, n) =>
            {
                if (Ground(x) < -0.6f && place == "bridge") return;
                float s = x - X0, y = Ground(x) + Base - 0.34f - 0.3f * Hash(n + 2f), h = Hash(n + 40f);
                Color c = place == "pass" ? new Color(0.7f, 0.76f, 0.86f) : PlaceInk[place] * 1.25f; c.a = 1f;
                if (h < 0.55f) for (int k = -1; k <= 1; k++) Pen.Taper(new Vector2(s + k * 0.05f, y), new Vector2(s + k * 0.12f + 0.03f * Mathf.Sin(Time.time * 1.6f + n), y + 0.2f + 0.12f * h), 0.025f, 0.004f, c);
                else if (h < 0.75f && (place == "meadow" || place == "lake" || place == "village")) { Pen.Line(new Vector2(s, y), new Vector2(s, y + 0.2f), 0.012f, c); Pen.Disc(new Vector2(s, y + 0.23f), 0.055f, Color.HSVToRGB(Hash(n + 7f), 0.55f, 0.95f), 10); }
                else if (h > 0.93f) Pen.Oval(new Vector2(s, y), 0.14f, 0.07f, place == "pass" ? c : new Color(0.55f, 0.54f, 0.52f), 12);
            });
        }

        static void Tree(Vector2 at, float h, Color c, float n)
        {
            float sway = 0.04f * Mathf.Sin(Time.time * 0.8f + n);
            Pen.Taper(at, at + new Vector2(sway, h * 0.62f), h * 0.045f, h * 0.02f, new Color(0.36f, 0.27f, 0.2f));
            Color dark = c * 0.78f; dark.a = 1f;
            for (int i = 0; i < 5; i++) { var p = at + new Vector2(sway + (Hash(n + i) - 0.5f) * h * 0.42f, h * (0.52f + 0.36f * Hash(n + i + 20f))); Pen.Disc(p + new Vector2(0.03f, -0.07f), h * 0.19f, dark, 18); Pen.Disc(p, h * 0.17f, c, 18); }
        }

        static void Pine(Vector2 at, float h)
        {
            Pen.Box(at.x - 0.06f, at.y, 0.12f, h * 0.3f, new Color(0.34f, 0.26f, 0.2f));
            for (int i = 0; i < 3; i++)
            {
                float y = at.y + h * (0.18f + 0.24f * i), w = h * (0.27f - 0.06f * i), t = h * 0.36f;
                Pen.Triangle(new Vector2(at.x - w, y), new Vector2(at.x, y + t), new Vector2(at.x + w, y), new Color(0.2f, 0.36f, 0.34f));
                Pen.Triangle(new Vector2(at.x - w * 0.5f, y + t * 0.5f), new Vector2(at.x, y + t), new Vector2(at.x + w * 0.5f, y + t * 0.5f), new Color(0.88f, 0.92f, 0.98f));
            }
        }

        static void Bush(Vector2 at, float r, Color c) { for (int i = -1; i <= 1; i++) Pen.Disc(at + new Vector2(i * r * 0.55f, r * (i == 0 ? 0.45f : 0.25f)), r * 0.5f, c * (i == 0 ? 1.08f : 0.95f) + new Color(0, 0, 0, 0.1f), 16); }

        static void Rock(Vector2 at, float r, bool snow)
        {
            Color c = new Color(0.5f, 0.5f, 0.52f);
            Pen.Four(at + new Vector2(-r, -0.05f), at + new Vector2(-r * 0.6f, r * 0.7f), at + new Vector2(r * 0.4f, r * 0.85f), at + new Vector2(r, -0.05f), c);
            if (snow) Pen.Four(at + new Vector2(-r * 0.7f, r * 0.5f), at + new Vector2(-r * 0.6f, r * 0.75f), at + new Vector2(r * 0.4f, r * 0.9f), at + new Vector2(r * 0.6f, r * 0.55f), new Color(0.93f, 0.95f, 1f));
        }

        void House(Vector2 at, float h, float n)
        {
            float w = 1.35f + 0.5f * h, tall = 1.3f + 0.7f * Hash(n + 8f), x = at.x - w * 0.5f, y = at.y - 0.12f;
            Color wall = Color.Lerp(new Color(0.88f, 0.8f, 0.66f), new Color(0.74f, 0.6f, 0.5f), Hash(n + 3f)), roof = Color.Lerp(new Color(0.66f, 0.3f, 0.24f), new Color(0.36f, 0.4f, 0.5f), Hash(n + 6f));
            Pen.Box(x, y, w, tall, wall);
            foreach (float k in new[] { 0f, 0.48f, 0.95f }) Pen.Box(x + k * w, y, 0.07f, tall, new Color(0.4f, 0.3f, 0.23f));
            Pen.Box(x, y + tall * 0.55f, w, 0.06f, new Color(0.4f, 0.3f, 0.23f));
            Pen.Four(new Vector2(x - 0.2f, y + tall), new Vector2(x + w * 0.25f, y + tall + 0.85f), new Vector2(x + w * 0.75f, y + tall + 0.85f), new Vector2(x + w + 0.2f, y + tall), roof);
            Pen.Box(x + w * 0.15f, y, 0.34f, 0.72f, new Color(0.34f, 0.24f, 0.2f));
            bool lit = journey.Hour > 18.5f || journey.Hour < 6.5f;
            if (lit) Pen.Light = Color.white;
            Pen.Box(x + w * 0.62f, y + tall * 0.66f, 0.3f, 0.32f, lit ? new Color(1f, 0.82f, 0.42f) : new Color(0.4f, 0.5f, 0.58f));
            if (lit) Pen.Glow(new Vector2(x + w * 0.62f + 0.15f, y + tall * 0.66f + 0.16f), 0.8f, new Color(1f, 0.75f, 0.35f, 0.35f), 16);
            Pen.Light = light;
        }

        static void Column(Vector2 at, float h, bool whole)
        {
            Color c = new Color(0.74f, 0.73f, 0.68f), d = new Color(0.58f, 0.58f, 0.55f);
            Pen.Box(at.x - 0.36f, at.y - 0.06f, 0.72f, 0.18f, d);
            Pen.Box(at.x - 0.24f, at.y + 0.1f, 0.48f, h, c); Pen.Box(at.x + 0.06f, at.y + 0.1f, 0.18f, h, d);
            for (int i = 1; i < h / 0.45f; i++) Pen.Box(at.x - 0.24f, at.y + 0.1f + i * 0.45f, 0.48f, 0.025f, d * 0.85f + new Color(0, 0, 0, 0.2f));
            if (whole) { Pen.Box(at.x - 0.36f, at.y + h + 0.08f, 0.72f, 0.16f, c); Pen.Box(at.x - 0.36f, at.y + h + 0.22f, 1.5f, 0.2f, d); }
            else Pen.Triangle(new Vector2(at.x - 0.24f, at.y + 0.1f + h), new Vector2(at.x - 0.1f, at.y + 0.32f + h), new Vector2(at.x + 0.24f, at.y + 0.1f + h), c);
        }

        void Reeds(Vector2 at, float h, float n)
        {
            if (h > 0.35f) Pen.Oval(at + new Vector2(0.4f, -0.2f), 0.9f, 0.13f, new Color(0.25f, 0.4f, 0.42f), 20);
            for (int i = 0; i < 5; i++) { var a = at + new Vector2((i - 2) * 0.13f, -0.05f); var b = a + new Vector2(0.06f * (i - 2) + 0.05f * Mathf.Sin(Time.time + n + i), 0.7f + 0.5f * Hash(n + i)); Pen.Line(a, b, 0.018f, new Color(0.5f, 0.56f, 0.32f)); if (i % 2 == 0) Pen.Limb(b, b + Vector2.up * 0.16f, 0.04f, new Color(0.42f, 0.28f, 0.18f)); }
            if (!journey.Night || h < 0.6f || PlaceAt(at.x + X0) != "marsh") return;
            Pen.Light = Color.white; // the lights nobody carries
            var w = at + new Vector2(Mathf.Sin(Time.time * 0.5f + n) * 0.6f, 1.2f + 0.3f * Mathf.Sin(Time.time * 0.8f + n));
            Pen.Glow(w, 0.6f, new Color(0.5f, 1f, 0.8f, 0.5f), 16); Pen.Disc(w, 0.06f, new Color(0.85f, 1f, 0.95f), 10);
            Pen.Light = light;
        }

        void Bridge()
        {
            float loop = Span * Journey.Places.Length, start = Mathf.Floor(X0 / loop) * loop + Span * 2f + 18.5f;
            Color wood = new Color(0.55f, 0.4f, 0.26f), rope = new Color(0.72f, 0.62f, 0.45f);
            for (int k = -1; k < 2; k++)
            {
                float a = start + k * loop;
                if (a > X0 + halfW || a + 15f < X0 - halfW) continue;
                float Y(float t) => Base + 0.05f - 0.25f * Mathf.Sin(t * Mathf.PI);
                foreach (float end in new[] { 0f, 15f }) Pen.Box(a + end - X0 - 0.1f, Base - 0.6f, 0.2f, 1.6f, wood * 0.8f + new Color(0, 0, 0, 0.2f));
                for (int i = 0; i < 40; i++)
                {
                    float t = i / 40f, u = (i + 1f) / 40f;
                    if (journey.BridgeBroken && i > 6 && i < 34) continue; // what is left hangs from each side
                    float drop = !journey.BridgeBroken ? 0f : i <= 6 ? t * t * 45f * 0.9f : (1f - t) * (1f - t) * 40f;
                    var p = new Vector2(a + t * 15f - X0, Y(t) - drop); var q = new Vector2(a + u * 15f - X0, Y(u) - drop);
                    Pen.Four(p + new Vector2(0.03f, -0.14f), p + new Vector2(0.03f, 0f), q + new Vector2(-0.03f, 0f), q + new Vector2(-0.03f, -0.14f), i % 2 == 0 ? wood : wood * 0.88f + new Color(0, 0, 0, 0.12f));
                    if (journey.BridgeBroken) continue;
                    Pen.Line(p + Vector2.up * 0.75f, q + Vector2.up * 0.75f, 0.022f, rope);
                    if (i % 4 == 0) Pen.Line(p, p + Vector2.up * 0.75f, 0.015f, rope);
                }
            }
        }

        void DrawWeather()
        {
            if (journey.WolvesNear)
                for (int i = 0; i < 4; i++)
                {
                    float blink = Mathf.Sin(Time.time * 0.7f + i * 2f) > -0.8f ? 1f : 0f;
                    var at = new Vector2(Shift - 5.4f + i * 3.3f + Mathf.Sin(Time.time * 0.3f + i), Base + 1f + 0.25f * Hash(i));
                    for (int e = -1; e <= 1; e += 2) { Pen.Glow(at + new Vector2(e * 0.09f, 0f), 0.2f, new Color(1f, 0.75f, 0.2f, 0.6f * blink), 12); Pen.Disc(at + new Vector2(e * 0.09f, 0f), 0.035f, new Color(1f, 0.9f, 0.4f, blink), 8); }
                }
            bool snow = journey.Place == "pass";
            if (!journey.Raining) return;
            for (int i = 0; i < 170; i++)
            {
                float depth = 0.5f + 0.5f * Hash(i), fall = snow ? 1.1f : 13f;
                float x = Mod(Hash(i + 31f) * halfW * 2f - X0 * depth - Time.time * (snow ? 0.4f : 2f) * depth + (snow ? 0.3f * Mathf.Sin(Time.time + i) : 0f), halfW * 2f) - halfW, y = halfH - Mod(Hash(i + 77f) * halfH * 2f + Time.time * fall * depth, halfH * 2f);
                if (snow) Pen.Disc(new Vector2(x, y), 0.045f * depth, new Color(1f, 1f, 1f, 0.8f * depth), 8);
                else Pen.Line(new Vector2(x, y), new Vector2(x + 0.07f, y + 0.5f * depth), 0.009f, new Color(0.75f, 0.85f, 1f, 0.4f * depth));
            }
        }

        // ---------------------------------------------------------------- the four

        void DrawParty()
        {
            bool dark = light.grayscale < 0.62f;
            if (journey.Resting)
            {
                var fire = new Vector2(Shift - 0.1f, Walk(journey.Road) + Base);
                Pen.Light = Color.white;
                Pen.Glow(fire + Vector2.up * 0.4f, 3.2f, new Color(1f, 0.6f, 0.25f, 0.4f));
                for (int i = 0; i < 4; i++) { float f = 0.5f + 0.25f * Mathf.Sin(Time.time * 9f + i * 2f), x = (i - 1.5f) * 0.12f; Pen.Triangle(fire + new Vector2(x - 0.12f, 0.05f), fire + new Vector2(x + 0.04f * Mathf.Sin(Time.time * 7f + i), f), fire + new Vector2(x + 0.12f, 0.05f), i % 2 == 0 ? new Color(1f, 0.55f, 0.2f) : new Color(1f, 0.82f, 0.35f)); }
                Pen.Light = light;
                Pen.Limb(fire + new Vector2(-0.35f, 0f), fire + new Vector2(0.35f, 0.1f), 0.05f, new Color(0.4f, 0.28f, 0.2f)); Pen.Limb(fire + new Vector2(0.35f, 0f), fire + new Vector2(-0.35f, 0.1f), 0.05f, new Color(0.34f, 0.24f, 0.18f));
            }
            if (dark && !journey.Resting) // a lantern on the staff of the first
            {
                Pen.Light = Color.white;
                Pen.Glow(PlaceOf(journey.Party[0]) + new Vector2(0.62f, 1.25f), 3.4f, new Color(1f, 0.72f, 0.35f, 0.38f));
                Pen.Light = Color.Lerp(light, new Color(1f, 0.85f, 0.7f), 0.45f);
            }
            if (journey.Resting) Pen.Light = Color.Lerp(light, new Color(1f, 0.85f, 0.7f), 0.5f);
            foreach (int i in new[] { 3, 1, 2, 0 }) Person(journey.Party[i], i, dark);
            Pen.Light = Color.white;
            foreach (var t in journey.Party) // a thin bar while somebody is not well
                if (t.Health < 75f) { var p = PlaceOf(t) + new Vector2(-0.35f, -0.42f); Pen.Box(p.x, p.y, 0.7f, 0.07f, new Color(0f, 0f, 0f, 0.5f)); Pen.Box(p.x, p.y, 0.7f * t.Health / 100f, 0.07f, t.Health < 45f ? new Color(0.95f, 0.35f, 0.3f) : new Color(0.95f, 0.75f, 0.35f)); }
        }

        static readonly float[] Tall = { 1.55f, 1.42f, 1.12f, 1.62f }, Wide = { 0.24f, 0.4f, 0.2f, 0.24f };
        static readonly Color[] Cloak = { new Color(0.26f, 0.5f, 0.34f), new Color(0.78f, 0.5f, 0.24f), new Color(0.86f, 0.7f, 0.28f), new Color(0.3f, 0.26f, 0.42f) };
        static readonly Color[] Skin = { new Color(0.72f, 0.5f, 0.36f), new Color(0.94f, 0.74f, 0.6f), new Color(0.96f, 0.8f, 0.66f), new Color(0.5f, 0.34f, 0.26f) };

        void Person(Traveller t, int i, bool dark)
        {
            Vector2 at = PlaceOf(t);
            bool sits = journey.Resting, talks = journey.Now != null && journey.Now.Who == t;
            float h = Tall[i], w = Wide[i], beat = journey.Road * 3.4f / Mathf.Sqrt(h) + i * 1.7f, bob = sits ? 0f : 0.05f * Mathf.Abs(Mathf.Sin(beat));
            float hurt = t.Hurt > 0f && t.Hurt < 0.6f ? Mathf.Sin(t.Hurt * 40f) * 0.06f * (0.6f - t.Hurt) / 0.6f : 0f;
            float limp = t.Health < 45f ? 0.12f : 0f;
            Color cloak = Cloak[i], skin = Skin[i], darker = cloak * 0.75f; darker.a = 1f;
            if (t.Hurt > 0f && t.Hurt < 0.35f) cloak = Color.Lerp(cloak, new Color(1f, 0.3f, 0.25f), 0.6f);
            float hip = sits ? 0.2f : h * 0.36f;
            var hipAt = at + new Vector2(hurt, hip + bob);
            // Legs
            for (int e = 0; e < 2; e++)
            {
                float a = sits ? 0f : Mathf.Sin(beat + e * Mathf.PI) * 0.5f;
                Vector2 foot = sits ? at + new Vector2(0.34f, 0.05f + e * 0.03f) : new Vector2(at.x + Mathf.Sin(a) * hip * 0.95f, 0f);
                if (!sits) foot.y = Walk(foot.x + X0) + Base + Mathf.Max(0f, Mathf.Cos(beat + e * Mathf.PI)) * 0.09f + 0.04f;
                Pen.Limb(hipAt, foot, 0.065f, new Color(0.28f, 0.24f, 0.26f)); Pen.Oval(foot + new Vector2(0.05f, 0f), 0.12f, 0.06f, new Color(0.24f, 0.17f, 0.14f), 12);
            }
            Vector2 neck = hipAt + new Vector2(0.05f + limp, h * 0.4f);
            // What each one carries
            if (i == 1) { Pen.Oval(hipAt + new Vector2(-0.42f, h * 0.26f), 0.24f, 0.36f, new Color(0.5f, 0.38f, 0.26f), 18); Pen.Disc(hipAt + new Vector2(-0.62f, h * 0.12f), 0.15f, new Color(0.45f, 0.47f, 0.52f), 16); Pen.Line(hipAt + new Vector2(-0.62f, h * 0.2f), hipAt + new Vector2(-0.58f, h * 0.46f), 0.025f, new Color(0.35f, 0.36f, 0.4f)); }
            if (i == 3) { Pen.Line(hipAt + new Vector2(-0.34f, -0.05f), neck + new Vector2(-0.02f, 0.2f), 0.035f, new Color(0.62f, 0.66f, 0.74f)); Pen.Line(neck + new Vector2(-0.12f, 0.12f), neck + new Vector2(0.06f, 0.02f), 0.03f, new Color(0.7f, 0.56f, 0.3f)); }
            // Cloak
            float swing = sits ? 0f : 0.05f * Mathf.Sin(beat);
            Pen.Four(hipAt + new Vector2(-w * 1.25f + swing - 0.05f, -h * 0.1f), neck + new Vector2(-w * 0.62f, 0f), neck + new Vector2(w * 0.55f, 0f), hipAt + new Vector2(w * 1.05f, -h * 0.06f), cloak);
            Pen.Four(hipAt + new Vector2(-w * 1.25f + swing - 0.05f, -h * 0.1f), neck + new Vector2(-w * 0.62f, 0f), neck + new Vector2(-w * 0.2f, 0f), hipAt + new Vector2(-w * 0.45f, -h * 0.08f), darker);
            Pen.Oval(neck + new Vector2(-0.01f, -0.01f), w * 0.66f, 0.1f, cloak, 16);
            // Arm
            float arm = sits ? 0.5f : 0.35f * Mathf.Sin(beat + 2f) + (talks ? 0.9f + 0.35f * Mathf.Sin(Time.time * 7f) : 0f);
            if (i == 0 && !sits) arm = 0.95f;
            Vector2 shoulder = neck + new Vector2(0.02f, -0.1f), hand = shoulder + new Vector2(Mathf.Sin(arm), -Mathf.Cos(arm)) * h * 0.3f;
            Pen.Limb(shoulder, hand, 0.06f, darker); Pen.Disc(hand, 0.06f, skin, 12);
            if (i == 0 && !sits)
            {
                float foot = Walk(hand.x + X0 + 0.1f) + Base;
                Pen.Line(new Vector2(hand.x + 0.08f, foot), new Vector2(hand.x - 0.02f, hand.y + 0.75f), 0.028f, new Color(0.5f, 0.36f, 0.24f));
                var lamp = new Vector2(hand.x + 0.12f, hand.y + 0.52f);
                Pen.Line(new Vector2(hand.x, hand.y + 0.7f), lamp + Vector2.up * 0.1f, 0.012f, new Color(0.3f, 0.28f, 0.26f));
                Color before = Pen.Light; if (dark) Pen.Light = Color.white;
                Pen.Box(lamp.x - 0.07f, lamp.y - 0.1f, 0.14f, 0.2f, dark ? new Color(1f, 0.86f, 0.5f) : new Color(0.5f, 0.48f, 0.42f)); Pen.Light = before;
            }
            // Head
            float r = i == 2 ? 0.2f : 0.19f, nod = talks ? 0.02f * Mathf.Sin(Time.time * 14f) : 0f;
            Vector2 head = neck + new Vector2(0.05f, 0.2f + nod);
            if (i == 0) Pen.Disc(head + new Vector2(-0.05f, 0.02f), r * 1.22f, darker, 20); // hood
            if (i == 3) Pen.Oval(head + new Vector2(-0.1f, -0.04f), r * 1.05f, r * 1.25f, new Color(0.12f, 0.1f, 0.14f), 18); // hair
            Pen.Disc(head, r, skin, 22);
            if (i == 1) { Pen.Oval(head + new Vector2(0.04f, -0.12f), 0.15f, 0.12f, new Color(0.62f, 0.32f, 0.18f), 16); Pen.Oval(head + new Vector2(0f, 0.12f), 0.36f, 0.05f, new Color(0.62f, 0.5f, 0.3f), 18); Pen.Oval(head + new Vector2(-0.01f, 0.18f), 0.19f, 0.12f, new Color(0.7f, 0.57f, 0.34f), 16); }
            if (i == 2)
            {
                for (int k = 0; k < 5; k++) Pen.Disc(head + new Vector2(-0.17f + k * 0.075f, 0.13f + 0.05f * Mathf.Sin(k * 1.9f)), 0.085f, new Color(0.75f, 0.36f, 0.18f), 12);
                Pen.Limb(neck + new Vector2(-0.12f, 0.03f), neck + new Vector2(0.14f, 0.02f), 0.06f, new Color(0.84f, 0.26f, 0.24f));
                Pen.Taper(neck + new Vector2(-0.1f, 0.02f), neck + new Vector2(-0.5f, 0.02f + 0.08f * Mathf.Sin(Time.time * 5f)), 0.055f, 0.07f, new Color(0.84f, 0.26f, 0.24f));
            }
            if (i == 3) Pen.Oval(head + new Vector2(-0.05f, 0.12f), r * 1.02f, r * 0.55f, new Color(0.12f, 0.1f, 0.14f), 18);
            if (i == 0) { Pen.Oval(head + new Vector2(-0.06f, 0.13f), r * 0.9f, r * 0.42f, new Color(0.45f, 0.44f, 0.46f), 16); Pen.Ring(head + new Vector2(-0.05f, 0.02f), r * 1.22f, 0.05f, cloak); }
            bool shut = Mod(Time.time + i * 1.3f, 3.4f) < 0.12f || (t.Hurt > 0f && t.Hurt < 0.6f);
            Pen.Oval(head + new Vector2(0.09f, 0.02f), 0.02f, shut ? 0.006f : 0.032f, new Color(0.1f, 0.08f, 0.1f), 10);
            if (talks) Pen.Oval(head + new Vector2(0.12f, -0.08f), 0.035f, 0.012f + 0.03f * Mathf.Abs(Mathf.Sin(Time.time * 11f)), new Color(0.35f, 0.12f, 0.12f), 10);
        }

        public Vector3 LabelPosition => journey == null ? Vector3.zero : new Vector3(Shift, 3.4f, 0f);
        public string DebugLabel => shown == null ? null : $"{shown.Concept}: looked at {shown.Looked} of {book.Rules.Count} lines, {shown.Rule.Score} conditions";

        // ---------------------------------------------------------------- panel

        void OnGUI()
        {
            if (journey == null || cam == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);
            DrawMap(scale);
            DrawBubble(scale);

            float margin = 12f * scale, top = margin + 40f * scale, width = Mathf.Min(430f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            GUILayout.BeginArea(panelRect);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);
            GUILayout.Label("Rule-based dialogue", titleStyle);
            GUILayout.Label($"{book.Rules.Count} lines, each with its conditions. Something happens, everybody is asked, and the most particular answer is heard.", smallStyle);

            GUILayout.Space(4 * scale);
            GUILayout.Label("WHO WINS", headerStyle);
            int picked = GUILayout.SelectionGrid((int)book.Choice, ChoiceNames, 3, buttonStyle);
            if (picked != (int)book.Choice) { book.Choice = (Choice)picked; journey.Log.Clear(); wrong = 0; }
            GUILayout.Label(ChoiceTexts[picked], smallStyle);
            GUILayout.Label($"Lines said: {journey.Log.Count}  ·  <color=#{(wrong > 0 ? "ff8a7a" : "9fe0b8")}>{wrong} out of place</color>", labelStyle);

            GUILayout.Label("MAKE SOMETHING HAPPEN", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(journey.Raining ? "Dry (1)" : "Rain (1)", buttonStyle)) journey.SetRain(!journey.Raining);
            if (GUILayout.Button("Wolves (2)", buttonStyle)) journey.Howl();
            if (GUILayout.Button(journey.BridgeBroken ? "Mend bridge (3)" : "Break bridge (3)", buttonStyle)) journey.BreakBridge(!journey.BridgeBroken);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Food (4)", buttonStyle)) journey.Discover("food");
            if (GUILayout.Button("Coins (5)", buttonStyle)) journey.Discover("coins");
            if (GUILayout.Button("Bones (6)", buttonStyle)) journey.Discover("bones");
            GUILayout.EndHorizontal();
            GUILayout.Label("Click on somebody: ouch.", smallStyle);

            if (shown != null)
            {
                GUILayout.Label($"THE LAST LINE: \"{shown.Concept.Replace('_', ' ')}\"", headerStyle);
                GUILayout.Label($"What {Title(shown.Who.Name)} knew that mattered: {(facts.Count == 0 ? "nothing special" : string.Join(", ", facts))}", smallStyle);
                foreach (var c in candidates) DrawCandidate(c);
                if (hidden > 0) GUILayout.Label($"and {hidden} more", smallStyle);
            }
            GUILayout.Space(4 * scale);
            GUILayout.Label($"Speed  x{speed:F1}", labelStyle);
            speed = GUILayout.HorizontalSlider(speed, 0.5f, 6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Again (R)", buttonStyle)) Restart();
            if (GUILayout.Button(paused ? "Go on (P)" : "Pause (P)", buttonStyle)) paused = !paused;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        static string Title(string name) => char.ToUpper(name[0]) + name.Substring(1);

        void DrawCandidate(Candidate c)
        {
            string conditions = "";
            for (int i = 0; i < c.Holds.Length; i++) conditions += (i > 0 ? "  ·  " : "") + $"<color=#{(c.Holds[i] ? "8fdcae" : "ff8a7a")}>{c.Rule.Criteria[i].Text}</color>";
            if (c.Holds.Length == 0) conditions = "<color=#b4bbcb>always</color>";
            if (c.Tired) conditions += "  <color=#b4bbcb>(heard lately)</color>";
            string text = c.Chosen ? $"<b><color=#ffffff>{c.Rule.Line}</color></b>" : $"<color=#{(c.Fits ? "f0f2f8" : "b4bbcb")}>{c.Rule.Line}</color>";
            GUILayout.Label(text + "\n" + conditions, lineStyle);
            if (!c.Chosen || Event.current.type != EventType.Repaint) return;
            Rect r = GUILayoutUtility.GetLastRect();
            Fill(new Rect(r.x - 8f, r.y, 3f, r.height), shown.Wrong ? new Color(1f, 0.45f, 0.4f) : CookbookSkin.Accent);
        }

        /// <summary> The eight places as a strip, with where they are, and the last things said </summary>
        void DrawMap(float scale)
        {
            if (Event.current.type != EventType.Repaint) return;
            float x = left + 16f * scale, w = right - left - 32f * scale, h = 7f * scale, y = Screen.height - 58f * scale - h, each = w / Journey.Places.Length;
            Fill(new Rect(left, y - 132f * scale, right - left, Screen.height), new Color(0.04f, 0.05f, 0.08f, 0.55f)); // so that it reads over snow
            for (int i = 0; i < Journey.Places.Length; i++)
            {
                bool here = i == journey.PlaceIndex;
                Fill(new Rect(x + i * each + 1f, y, each - 2f, h), PlaceInk[Journey.Places[i]] * (here ? 1.25f : 0.7f) + new Color(0f, 0f, 0f, 1f));
                mapStyle.normal.textColor = here ? Color.white : new Color(1f, 1f, 1f, 0.6f);
                GUI.Label(new Rect(x + i * each, y - 20f * scale, each, 18f * scale), Journey.Places[i], mapStyle);
            }
            float at = Mod(journey.Road, Span * Journey.Places.Length) / Span * each;
            Fill(new Rect(x + at - 2f * scale, y - 4f * scale, 4f * scale, h + 8f * scale), Color.white);

            float ly = y - 28f * scale;
            for (int i = journey.Log.Count - 1, k = 0; i >= 0 && k < 5; i--, k++)
            {
                var s = journey.Log[i];
                string line = $"<b><color=#{ColorUtility.ToHtmlStringRGB(Ink[s.Who.Name])}>{Title(s.Who.Name)}</color></b>  {s.Rule.Line}" + (s.Wrong ? "  <color=#ff8a7a>(out of place)</color>" : "");
                float lh = logStyle.CalcHeight(new GUIContent(line), w);
                ly -= lh;
                GUI.color = new Color(1f, 1f, 1f, 1f - k * 0.17f);
                GUI.Label(new Rect(x, ly, w, lh), line, logStyle);
            }
            GUI.color = Color.white;
        }

        void DrawBubble(float scale)
        {
            var now = journey.Now;
            if (now == null || Event.current.type != EventType.Repaint) return;
            Vector2 head = PlaceOf(now.Who) + new Vector2(0.1f, journey.Resting ? 1.45f : 2.15f);
            Vector3 p = cam.WorldToScreenPoint(head);
            var text = new GUIContent(now.Rule.Line);
            float w = Mathf.Min(bubbleStyle.CalcSize(text).x + 2f, 330f * scale), h = bubbleStyle.CalcHeight(text, w), name = 20f * scale;
            float x = Mathf.Clamp(p.x - w * 0.5f, left + 8f * scale, Mathf.Max(left + 8f * scale, right - w - 8f * scale)), y = Mathf.Max(48f * scale, Screen.height - p.y - h - 12f * scale);
            float grow = Mathf.Clamp01((float)(journey.Time - now.At) * 7f);
            GUI.color = new Color(1f, 1f, 1f, grow);
            GUI.Box(new Rect(x, y, w, h), text, bubbleStyle);
            // A tail of steps down to the head
            for (int i = 0; i < 8; i++) Fill(new Rect(Mathf.Clamp(p.x, x + 14f * scale, x + w - 14f * scale) - (8 - i) * 0.9f * scale, y + h + i * 1.3f * scale - 1f, (8 - i) * 1.8f * scale, 1.4f * scale), new Color(0.97f, 0.97f, 0.94f, grow));
            nameStyle.normal.textColor = Ink[now.Who.Name];
            GUI.color = new Color(1f, 1f, 1f, grow);
            GUI.Label(new Rect(x + 4f * scale, y - name, w, name), Title(now.Who.Name), nameStyle);
            GUI.color = Color.white;
        }

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;
            int S(float v) => Mathf.RoundToInt(v * scale);
            panelStyle = CookbookSkin.PanelStyle(scale, S(16));
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, CookbookSkin.Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            lineStyle = Label(13, scale, FontStyle.Normal, Color.white);
            lineStyle.padding = new RectOffset(S(10), 0, S(2), S(2));
            logStyle = Label(14, scale, FontStyle.Normal, new Color32(232, 235, 242, 255));
            mapStyle = Label(11.5f, scale, FontStyle.Bold, Color.white); mapStyle.alignment = TextAnchor.MiddleCenter; mapStyle.wordWrap = false;
            nameStyle = Label(14, scale, FontStyle.Bold, Color.white);
            int radius = S(11);
            bubbleStyle = new GUIStyle(labelStyle)
            {
                fontSize = OverlayScale.Font(17, scale), alignment = TextAnchor.MiddleCenter, padding = new RectOffset(S(14), S(14), S(9), S(9)), border = new RectOffset(radius, radius, radius, radius),
                normal = { background = UIShapes.RoundedRect(radius, new Color(0.97f, 0.97f, 0.94f)), textColor = new Color(0.12f, 0.12f, 0.16f) }
            };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(12.5f, scale), fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset(2, 2, 5, 5) };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale), fontStyle = style, wordWrap = true, richText = true, normal = { textColor = color }
        };
    }
}
