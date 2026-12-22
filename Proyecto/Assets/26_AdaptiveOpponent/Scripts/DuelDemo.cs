// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.AdaptiveOpponent
{
    /// <summary>
    ///     A duel on a bridge against an opponent that learns your habits. Below the fight, what each one did and how much
    ///     the opponent expected it; in the panel, what it expects now and which habits it believes in.
    /// </summary>
    public class DuelDemo : MonoBehaviour, IAIDebugLabel
    {
        static readonly string[] StyleNames = { "You", "Random", "Striker", "One song", "Stubborn", "Copycat", "Thinker", "Changing" };
        static readonly string[] StyleTexts =
        {
            "A, S, D or the buttons: strike, parry, feint. Try not to be read.",
            "No habit at all. Nobody can do better than one in three against it.",
            "Half of the time it strikes.",
            "Strike, strike, parry, feint, parry, and again.",
            "Repeats what won and, after losing, does what would have won.",
            "Does what you have just done.",
            "Counts your last twelve acts and beats your favourite.",
            "Takes up another style every 60 exchanges. See how long the opponent takes to notice.",
        };
        static readonly string[] ActNames = { "Strike", "Parry", "Feint" };
        static readonly Color[] ActInk = { new Color(0.95f, 0.42f, 0.34f), new Color(0.36f, 0.62f, 0.96f), new Color(0.98f, 0.8f, 0.34f) };
        static readonly Color Left = new Color(0.96f, 0.93f, 0.86f), Right = new Color(0.2f, 0.19f, 0.27f), Gold = new Color(1f, 0.82f, 0.4f);
        const int Reach = 5; // steps from the middle to the end of the bridge
        const float Step = 0.62f;

        struct Exchange { public Act Theirs, Mine; public float Expected; public int Won; } // from the side of the one on the left

        Mind mind;
        Bot bot;
        readonly List<Exchange> log = new List<Exchange>();
        Style style = Style.Stubborn;
        int seed = 1, place, wins, losses, bouts, lostBouts;
        float shownPlace, clock, rate = 1.6f, fall = -1f;
        bool paused, adapts, showGuess = true, fighting;
        Act last, lastMine;
        int lastWon;
        bool pending;
        Act pendingAct;

        Camera cam;
        float unit = 60f, left, right;
        Rect panelRect;
        Vector2 scroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, actStyle, bigStyle, rowStyle;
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
            Restart();
        }

        void Restart()
        {
            mind = new Mind(seed) { Adapts = adapts, Skill = adapts ? 0.4f : 1f };
            bot = new Bot(style, seed++ + 500);
            log.Clear();
            place = wins = losses = bouts = lostBouts = 0; shownPlace = 0f; clock = 0f; fall = -1f; fighting = pending = false;
        }

        float Length => 1f / rate;

        void Update()
        {
            HandleInput();
            if (paused) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            shownPlace = Mathf.MoveTowards(shownPlace, place, dt * Mathf.Max(3f, rate * 2.5f));
            if (fall >= 0f)
            {
                fall += dt * Mathf.Max(1f, rate * 0.6f);
                if (fall > 1.8f) { fall = -1f; place = 0; shownPlace = 0f; fighting = false; clock = 0f; }
                return;
            }
            clock += dt;
            if (style == Style.You)
            {
                if (fighting && clock > 0.75f) { fighting = false; clock = 0f; }
                if (pending && (!fighting || clock > 0.45f)) { pending = false; Fight(pendingAct); }
                return;
            }
            // Fast fights are several exchanges in one frame
            for (int guard = 0; clock > Length && guard < 40 && fall < 0f; guard++) { float over = clock - Length; Fight(bot.Choose(mind.Past)); clock = over; }
        }

        void Fight(Act theirs)
        {
            float expected = mind.Guess[(int)theirs];
            Act mine = mind.Choose();
            int won = Fence.Result(theirs, mine);
            log.Add(new Exchange { Theirs = theirs, Mine = mine, Expected = expected, Won = won });
            mind.Learn(theirs, mine);
            last = theirs; lastMine = mine; lastWon = won; fighting = true; clock = 0f;
            if (won > 0) wins++; else if (won < 0) losses++;
            place += won;
            if (Mathf.Abs(place) > Reach) { fall = 0f; if (place > 0) bouts++; else lostBouts++; }
        }

        void Pick(Act act)
        {
            if (style != Style.You) { style = Style.You; Restart(); }
            pending = true; pendingAct = act; paused = false;
        }

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.Alpha1)) Pick(Act.Strike);
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.Alpha2)) Pick(Act.Parry);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.Alpha3)) Pick(Act.Feint);
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.P)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.V)) showGuess = !showGuess;
#endif
        }

        // ---------------------------------------------------------------- drawing

        const float Floor = -0.6f;
        float Middle => (left + right - Screen.width) * 0.5f / unit;

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current, panel = Mathf.Min(400f * scale, Screen.width * 0.5f);
            left = HelpSpace.Right > 0f && Screen.width - panel - HelpSpace.Right > 480f * scale ? HelpSpace.Right : 0f;
            right = Screen.width - panel;
            unit = Mathf.Min(Screen.height / 10f, (right - left) / 10.4f);
            cam.orthographicSize = Screen.height * 0.5f / unit;
        }

        void OnRenderObject()
        {
            if (mind == null || Camera.current != cam || !Pen.Begin()) return;
            DrawScene();
            DrawFencers();
            DrawLog();
            Pen.End();
        }

        static float Hash(float n) { float v = Mathf.Sin(n * 127.1f + 1.3f) * 43758.547f; return v - Mathf.Floor(v); }

        void DrawScene()
        {
            float h = cam.orthographicSize, w = h * cam.aspect, m = Middle;
            Color top = new Color(0.16f, 0.13f, 0.3f), mid = new Color(0.62f, 0.3f, 0.42f), low = new Color(0.99f, 0.68f, 0.42f);
            Pen.Blend(new Vector2(-w, 1.2f), new Vector2(w, 1.2f), new Vector2(w, h), new Vector2(-w, h), mid, top);
            Pen.Blend(new Vector2(-w, -1.6f), new Vector2(w, -1.6f), new Vector2(w, 1.2f), new Vector2(-w, 1.2f), low, mid);
            Pen.Glow(new Vector2(m, 0.2f), 4.6f, new Color(1f, 0.85f, 0.5f, 0.6f), 40);
            Pen.Disc(new Vector2(m, 0.2f), 1.15f, new Color(1f, 0.93f, 0.72f), 48);
            for (int i = 0; i < 9; i++) // long clouds
            {
                float x = Mathf.Repeat(Hash(i) * 30f + Time.time * (0.05f + 0.05f * Hash(i + 9f)), w * 2f + 6f) - w - 3f, y = 0.5f + 3.6f * Hash(i + 20f), s = 0.8f + 1.3f * Hash(i + 30f);
                Color c = Color.Lerp(new Color(1f, 0.72f, 0.55f, 0.55f), new Color(0.5f, 0.3f, 0.48f, 0.5f), y / 4f);
                for (int k = 0; k < 4; k++) Pen.Oval(new Vector2(x + (k - 1.5f) * s * 0.7f, y + 0.05f * k), s * 0.8f, 0.1f + 0.05f * Hash(i * 7f + k), c, 20);
            }
            for (int layer = 0; layer < 2; layer++) // hills
            {
                Color c = layer == 0 ? new Color(0.5f, 0.27f, 0.4f) : new Color(0.32f, 0.18f, 0.32f);
                for (float x = -w; x < w; x += 0.3f)
                {
                    float H(float t) => -1.1f - layer * 0.5f + (0.9f - layer * 0.2f) * (0.5f + 0.5f * Mathf.Sin(t * 0.55f + layer * 2f + 1f)) + 0.2f * Mathf.Sin(t * 1.7f + layer);
                    Pen.Four(new Vector2(x, -h), new Vector2(x, H(x)), new Vector2(x + 0.3f, H(x + 0.3f)), new Vector2(x + 0.3f, -h), c);
                }
            }
            // A castle far away
            Color wall = new Color(0.27f, 0.15f, 0.28f);
            foreach (var t in new[] { new Vector3(-3.9f, 1.4f, 0.32f), new Vector3(-3.4f, 0.8f, 0.6f), new Vector3(-2.9f, 1.9f, 0.26f), new Vector3(-2.5f, 0.9f, 0.4f) })
            {
                Pen.Box(m + t.x - t.z, -1.4f, t.z * 2f, 1.2f + t.y, wall);
                if (t.z < 0.35f) Pen.Triangle(new Vector2(m + t.x - t.z * 1.3f, -0.2f + t.y), new Vector2(m + t.x, 0.45f + t.y), new Vector2(m + t.x + t.z * 1.3f, -0.2f + t.y), wall);
                Pen.Box(m + t.x - 0.03f, -0.6f + t.y * 0.7f, 0.07f, 0.13f, new Color(1f, 0.8f, 0.45f));
            }
            // The bridge: eleven stones over nothing
            float half = (Reach + 0.5f) * Step + 0.4f;
            Color stone = new Color(0.36f, 0.31f, 0.4f), dark = new Color(0.22f, 0.18f, 0.27f);
            for (int i = -1; i <= 1; i++) // arches
            {
                float ax = m + i * half * 0.66f;
                Pen.Box(ax - 0.24f + (i == 0 ? 0f : -i * 0.0f), -h, 0.48f, h + Floor, dark);
            }
            Pen.Box(m - half, Floor - 0.55f, half * 2f, 0.4f, dark);
            for (int i = -Reach; i <= Reach; i++)
            {
                bool here = i == place;
                Color c = here ? Color.Lerp(stone, Gold, 0.45f) : i % 2 == 0 ? stone : stone * 1.12f + new Color(0f, 0f, 0f, -0.1f);
                Pen.Box(m + (i - 0.48f) * Step, Floor - 0.2f, Step * 0.96f, 0.2f, c);
            }
            for (int e = -1; e <= 1; e += 2) { Pen.Box(m + e * half - 0.2f, Floor - 0.55f, 0.4f, 0.8f, stone); Pen.Glow(new Vector2(m + e * half, Floor + 0.5f), 0.9f, new Color(1f, 0.7f, 0.3f, 0.45f), 20); Pen.Oval(new Vector2(m + e * half, Floor + 0.42f + 0.02f * Mathf.Sin(Time.time * 11f + e)), 0.08f, 0.16f, new Color(1f, 0.86f, 0.5f), 14); }
        }

        void DrawFencers()
        {
            float m = Middle + shownPlace * Step, t = style == Style.You ? (fighting ? clock / 0.75f : 1f) : Mathf.Clamp01(clock / Length);
            if (rate > 6f) t = 0.4f; // too fast to act it out
            // Out in a flash, held, and back
            float act = !fighting ? 0f : t < 0.18f ? Mathf.SmoothStep(0f, 1f, t / 0.18f) : t < 0.55f ? 1f : Mathf.SmoothStep(1f, 0f, (t - 0.55f) / 0.35f);
            float drop = fall >= 0f ? fall : 0f;
            Fencer(new Vector2(m - 0.95f, Floor), 1f, Left, new Color(0.84f, 0.3f, 0.3f), last, act, lastWon < 0 && fighting ? act : 0f, place < 0 ? drop : 0f);
            Fencer(new Vector2(m + 0.95f, Floor), -1f, Right, new Color(0.55f, 0.42f, 0.9f), lastMine, act, lastWon > 0 && fighting ? act : 0f, place > 0 ? drop : 0f);
            if (!fighting || t > 0.6f || fall >= 0f) return;
            var at = new Vector2(m, Floor + 1.35f);
            float flash = Mathf.Clamp01(1f - t * 2.2f);
            if (lastWon == 0) for (int i = 0; i < 9; i++) { float a = i * 0.7f + log.Count; Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); Pen.Taper(at + d * (0.1f + t * 0.8f), at + d * (0.25f + t * 1.1f), 0.02f, 0.004f, Pen.Fade(Gold, flash)); }
            Pen.Glow(at + new Vector2(-lastWon * -0.7f, 0f), 0.8f, Pen.Fade(lastWon == 0 ? Gold : Color.white, flash * 0.6f), 20);
        }

        /// <summary> Someone in profile who looks to where <paramref name="side"/> says. The blade is what tells each act apart </summary>
        void Fencer(Vector2 at, float side, Color suit, Color sash, Act act, float go, float hit, float falling)
        {
            Vector2 P(float x, float y) => at + new Vector2(x * side, y);
            if (falling > 0f)
            {
                float back = Mathf.Min(1f, falling * 2f);
                at += new Vector2(-side * back * 1.1f, falling > 0.4f ? -7f * (falling - 0.4f) * (falling - 0.4f) : 0.2f * Mathf.Sin(back * Mathf.PI));
            }
            float lunge = act == Act.Strike ? go : act == Act.Feint ? go * 0.55f : -go * 0.12f, breath = 0.02f * Mathf.Sin(Time.time * 3f + side);
            at.x -= hit * side * 0.22f;
            Color shade = suit * 0.78f; shade.a = 1f;
            Vector2 hip = P(-0.12f + lunge * 0.38f, 0.8f - Mathf.Max(0f, lunge) * 0.22f + breath), front = P(0.24f + lunge * 0.62f, 0.06f), rear = P(-0.5f, 0.06f);
            Vector2 kneeA = Vector2.Lerp(hip, front, 0.5f) + new Vector2(0.15f * side, 0.1f), kneeB = Vector2.Lerp(hip, rear, 0.5f) + new Vector2(0.05f * side, 0.04f);
            Pen.Oval(P(0f, 0.01f), 0.75f, 0.05f, new Color(0f, 0f, 0f, falling > 0f ? 0f : 0.35f));
            Pen.Limb(hip, kneeB, 0.1f, shade); Pen.Limb(kneeB, rear, 0.08f, shade); Pen.Oval(rear + new Vector2(0.05f * side, -0.01f), 0.15f, 0.06f, new Color(0.13f, 0.1f, 0.13f), 14);
            Pen.Limb(hip, kneeA, 0.11f, suit); Pen.Limb(kneeA, front, 0.085f, suit); Pen.Oval(front + new Vector2(0.06f * side, -0.01f), 0.16f, 0.06f, new Color(0.13f, 0.1f, 0.13f), 14);
            Vector2 chest = hip + new Vector2(side * (0.06f + lunge * 0.2f - hit * 0.3f), 0.55f);
            // Behind: the other arm, up for balance
            Vector2 elbow = chest + new Vector2(-0.3f * side, 0f), free = elbow + new Vector2(-0.12f * side, 0.3f - Mathf.Max(0f, lunge) * 0.35f);
            Pen.Limb(chest, elbow, 0.07f, shade); Pen.Limb(elbow, free, 0.055f, shade); Pen.Disc(free, 0.07f, new Color(0.9f, 0.72f, 0.6f), 12);
            Pen.Limb(hip, chest, 0.17f, suit);
            Pen.Line(hip + new Vector2(-0.18f, 0.08f), hip + new Vector2(0.18f, 0.08f), 0.06f, sash);
            Pen.Taper(hip + new Vector2(-0.14f * side, 0.06f), hip + new Vector2(side * (-0.42f - lunge * 0.3f), -0.12f + 0.05f * Mathf.Sin(Time.time * 4f)), 0.05f, 0.09f, sash);
            // Head, with a plume
            Vector2 head = chest + new Vector2(side * (0.05f - hit * 0.12f), 0.36f);
            Pen.Disc(head, 0.17f, new Color(0.92f, 0.74f, 0.62f), 22);
            Pen.Oval(head + new Vector2(-0.03f * side, 0.1f), 0.18f, 0.1f, suit == Right ? new Color(0.13f, 0.11f, 0.16f) : new Color(0.42f, 0.26f, 0.16f), 18);
            Pen.Line(head + new Vector2(-0.3f * side, 0.12f), head + new Vector2(0.27f * side, 0.12f), 0.03f, sash * 0.8f + new Color(0f, 0f, 0f, 0.2f)); Pen.Oval(head + new Vector2(-0.02f * side, 0.18f), 0.16f, 0.09f, sash, 16);
            for (int i = 0; i < 5; i++) Pen.Disc(head + new Vector2(side * (-0.1f - i * 0.075f), 0.24f + 0.05f * Mathf.Sin(i * 0.8f + 0.4f + Time.time * 0.8f)), 0.065f - i * 0.007f, Color.Lerp(sash, Color.white, 0.6f), 12);
            Pen.Oval(head + new Vector2(0.09f * side, 0f), 0.018f, 0.03f, new Color(0.1f, 0.08f, 0.1f), 10);
            // Sword arm. Guard: forward and a bit up. Strike: straight. Parry: upright, close. Feint: low, then round
            Vector2 guard = new Vector2(0.42f, 0.02f), to = act == Act.Strike ? new Vector2(0.56f, 0.06f) : act == Act.Parry ? new Vector2(0.4f, 0.16f) : new Vector2(0.42f, -0.2f);
            Vector2 hand = chest + Vector2.Scale(Vector2.Lerp(guard, to, go), new Vector2(side, 1f));
            float angle = Mathf.Lerp(24f, act == Act.Strike ? -2f : act == Act.Parry ? 92f : -32f + 26f * Mathf.Sin(go * Mathf.PI * 0.5f), go) * Mathf.Deg2Rad;
            Vector2 blade = new Vector2(Mathf.Cos(angle) * side, Mathf.Sin(angle));
            Pen.Limb(chest, Vector2.Lerp(chest, hand, 0.5f) + new Vector2(0f, -0.07f), 0.075f, suit); Pen.Limb(Vector2.Lerp(chest, hand, 0.5f) + new Vector2(0f, -0.07f), hand, 0.06f, suit);
            Pen.Taper(hand, hand + blade * 1.02f, 0.024f, 0.006f, new Color(0.92f, 0.95f, 1f));
            if (go > 0.05f) Pen.Taper(hand + blade * 0.2f, hand + blade * 1.02f, 0.05f, 0.03f, Pen.Fade(ActInk[(int)act], 0.35f * go));
            Pen.Ring(hand + blade * 0.06f, 0.085f, 0.028f, Gold, 16); Pen.Disc(hand, 0.06f, new Color(0.9f, 0.72f, 0.6f), 12);
            if (hit > 0.3f && falling == 0f) for (int i = 0; i < 5; i++) { float a = i * 1.26f + Time.time * 5f; Pen.Disc(head + new Vector2(Mathf.Cos(a) * 0.32f, 0.3f + Mathf.Sin(a) * 0.08f), 0.03f, Gold, 8); }
        }

        const int Shown = 44;

        /// <summary> The last exchanges, one column each: what each one did, who won, and how much it was expected </summary>
        void DrawLog()
        {
            float half = Mathf.Min((right - left) * 0.5f / unit - 0.35f, 6.4f), w = half * 2f / Shown, x0 = Middle - half, y = LogY, r = Mathf.Min(0.17f, w * 0.46f);
            Pen.Box(x0 - 0.12f, y - 0.95f, half * 2f + 0.24f, 1.95f, new Color(0.05f, 0.05f, 0.09f, 0.82f));
            Pen.Line(new Vector2(x0, y - 0.82f + 0.75f / 3f), new Vector2(x0 + half * 2f, y - 0.82f + 0.75f / 3f), 0.007f, new Color(1f, 1f, 1f, 0.35f)); // a third: knowing nothing
            int from = Mathf.Max(0, log.Count - Shown);
            for (int i = from; i < log.Count; i++)
            {
                var e = log[i];
                float x = x0 + (i - from + 0.5f) * w;
                Pen.Disc(new Vector2(x, y + 0.72f), r, Pen.Fade(ActInk[(int)e.Theirs], e.Won >= 0 ? 1f : 0.35f), 14);
                Pen.Disc(new Vector2(x, y + 0.3f), r, Pen.Fade(ActInk[(int)e.Mine], e.Won <= 0 ? 1f : 0.35f), 14);
                if (e.Won != 0) Pen.Ring(new Vector2(x, y + (e.Won > 0 ? 0.72f : 0.3f)), r + 0.035f, 0.025f, Color.white, 14);
                Pen.Box(x - w * 0.36f, y - 0.82f, w * 0.72f, 0.75f * e.Expected, e.Expected > 0.5f ? Gold : e.Expected > 0.333f ? new Color(0.8f, 0.66f, 0.45f) : new Color(0.45f, 0.45f, 0.55f));
            }
        }

        float LogY => -cam.orthographicSize + 58f * OverlayScale.Current / unit + 1.05f;

        public Vector3 LabelPosition => mind == null ? Vector3.zero : new Vector3(Middle, 3.6f, 0f);
        public string DebugLabel => mind == null ? null : $"expects {ActNames[(int)Fence.Prey(mind.Best())].ToLower()}, worth {mind.Worth(mind.Best()):+0.00;-0.00}, skill {mind.Skill:F2}";

        // ---------------------------------------------------------------- panel

        void OnGUI()
        {
            if (mind == null || cam == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);
            DrawTexts(scale);

            float margin = 12f * scale, top = margin + 40f * scale, width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            GUILayout.BeginArea(panelRect);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);
            GUILayout.Label("Adaptive opponent", titleStyle);
            GUILayout.Label("A strike catches a feint, a feint fools a parry, a parry stops a strike. The one on the right learns the habits of the one on the left.", smallStyle);

            GUILayout.Space(4 * scale);
            GUILayout.Label("ON THE LEFT", headerStyle);
            int picked = GUILayout.SelectionGrid((int)style, StyleNames, 4, buttonStyle);
            if (picked != (int)style) { style = (Style)picked; Restart(); }
            GUILayout.Label(StyleTexts[picked] + (style == Style.Changing ? $" Now: {StyleNames[(int)bot.Playing(mind.Past)].ToLower()}." : ""), smallStyle);
            if (style == Style.You)
            {
                GUILayout.BeginHorizontal();
                for (int i = 0; i < 3; i++) if (GUILayout.Button($"{ActNames[i]} ({"ASD"[i]})", buttonStyle)) Pick((Act)i);
                GUILayout.EndHorizontal();
            }

            int decided = wins + losses;
            GUILayout.Label($"{log.Count} exchanges  ·  opponent wins {(decided == 0 ? 50f : losses * 100f / decided):F0} % of those decided", labelStyle);
            DrawShare(scale);

            GUILayout.BeginHorizontal();
            GUILayout.Label("WHAT IT EXPECTS NOW", headerStyle);
            GUILayout.EndHorizontal();
            showGuess = GUILayout.Toggle(showGuess, " Show it (V); hide it for a fair fight");
            if (showGuess) for (int i = 0; i < 3; i++) Bar(ActNames[i], mind.Guess[i], $"{mind.Guess[i] * 100f:F0} %", ActInk[i], scale);

            GUILayout.Space(4 * scale);
            GUILayout.Label("WHICH HABITS IT BELIEVES IN", headerStyle);
            for (int i = 0; i < mind.Habits.Length; i++) Bar(mind.Habits[i].Name, mind.Trust[i], $"{mind.Trust[i] * 100f:F0} %", CookbookSkin.Accent, scale);

            GUILayout.Space(4 * scale);
            GUILayout.Label("HOW GOOD IT WANTS TO BE", headerStyle);
            bool now = GUILayout.Toggle(adapts, " Hold back so that the fight is even");
            if (now != adapts) { adapts = mind.Adapts = now; mind.Skill = now ? 0.4f : 1f; }
            if (adapts)
            {
                GUILayout.Label($"The left should win {mind.Wanted * 100f:F0} % of those decided", labelStyle);
                mind.Wanted = Mathf.Round(GUILayout.HorizontalSlider(mind.Wanted, 0.2f, 0.8f) * 20f) / 20f;
            }
            GUILayout.Label(mind.Skill >= 0f ? $"Uses what it knows {mind.Skill * 100f:F0} % of the time" : $"Loses on purpose {-mind.Skill * 100f:F0} % of the time", smallStyle);

            if (style != Style.You)
            {
                GUILayout.Label($"Exchanges per second  {rate:F1}", labelStyle);
                rate = Mathf.Pow(10f, GUILayout.HorizontalSlider(Mathf.Log10(rate), -0.3f, 1.7f));
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Again (R)", buttonStyle)) Restart();
            if (GUILayout.Button(paused ? "Go on (P)" : "Pause (P)", buttonStyle)) paused = !paused;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Bar(string name, float value, string text, Color color, float scale)
        {
            Rect r = GUILayoutUtility.GetRect(10f, 21f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            float label = 165f * scale, number = 44f * scale;
            GUI.Label(new Rect(r.x, r.y, label, r.height), name, rowStyle);
            var bar = new Rect(r.x + label, r.y + r.height * 0.25f, r.width - label - number, r.height * 0.5f);
            Fill(bar, new Color(1f, 1f, 1f, 0.08f));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(value), bar.height), color);
            GUI.Label(new Rect(bar.xMax + 6f * scale, r.y, number, r.height), text, rowStyle);
        }

        /// <summary> Share of the last 30 decided exchanges that the opponent won, over time </summary>
        void DrawShare(float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 58f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            Fill(rect, new Color(0f, 0f, 0f, 0.35f));
            const int columns = 120, window = 30;
            int from = Mathf.Max(0, log.Count - 600), span = Mathf.Max(columns, log.Count - from);
            float w = rect.width / columns;
            for (int c = 0; c < columns; c++)
            {
                int end = from + (c + 1) * span / columns;
                if (end > log.Count) break;
                int won = 0, all = 0;
                for (int i = end - 1; i >= 0 && all < window; i--) if (log[i].Won != 0) { all++; if (log[i].Won < 0) won++; }
                if (all < 5) continue;
                float share = won / (float)all;
                Fill(new Rect(rect.x + c * w, rect.yMax - rect.height * share, w + 0.5f, rect.height * share), Color.Lerp(new Color(0.4f, 0.45f, 0.6f), Gold, (share - 0.4f) * 2f));
            }
            float want = adapts ? 1f - mind.Wanted : 0.5f;
            Fill(new Rect(rect.x, rect.yMax - rect.height * want, rect.width, 1f), new Color(1f, 1f, 1f, 0.6f));
        }

        void DrawTexts(float scale)
        {
            if (Event.current.type != EventType.Repaint) return;
            float m = Middle + shownPlace * Step;
            if (fighting && fall < 0f && (style == Style.You || rate < 6f))
            {
                Write(new Vector2(m - 1.05f, Floor + 2.35f), ActNames[(int)last], ActInk[(int)last], actStyle);
                Write(new Vector2(m + 1.05f, Floor + 2.35f), ActNames[(int)lastMine], ActInk[(int)lastMine], actStyle);
            }
            else if (!fighting && style == Style.You) Write(new Vector2(Middle, Floor + 2.6f), "Strike (A), parry (S) or feint (D)?", Color.white, actStyle);
            Write(new Vector2(Middle, cam.orthographicSize - 1.15f), $"{bouts}  :  {lostBouts}", Color.white, bigStyle);
            if (fall >= 0.2f) Write(new Vector2(Middle, 2.7f), place > 0 ? "The left one wins the bridge" : "The opponent wins the bridge", Gold, actStyle);
            float half = Mathf.Min((right - left) * 0.5f / unit - 0.35f, 6.4f), y = LogY;
            Write(new Vector2(Middle - half + 1.9f, y + 1.17f), "Left above, opponent below, and how much it was expected", new Color(1f, 1f, 1f, 0.75f), rowStyle, true);
        }

        void Write(Vector2 at, string text, Color color, GUIStyle style, bool fromLeft = false)
        {
            Vector3 p = cam.WorldToScreenPoint(at);
            var r = fromLeft ? new Rect(cam.WorldToScreenPoint(new Vector2(at.x - 1.9f, 0f)).x, Screen.height - p.y - 14f, 700f, 28f) : new Rect(p.x - 400f, Screen.height - p.y - 40f, 800f, 80f);
            if (!fromLeft) { GUI.color = new Color(0f, 0f, 0f, 0.6f * color.a); GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style); }
            GUI.color = color; GUI.Label(r, text, style); GUI.color = Color.white;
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
            panelStyle = CookbookSkin.PanelStyle(scale, Mathf.RoundToInt(16 * scale));
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, CookbookSkin.Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            rowStyle = Label(13, scale, FontStyle.Normal, Color.white); rowStyle.alignment = TextAnchor.MiddleLeft; rowStyle.wordWrap = false;
            actStyle = Label(22, scale, FontStyle.Bold, Color.white); actStyle.alignment = TextAnchor.MiddleCenter; actStyle.wordWrap = false;
            bigStyle = Label(38, scale, FontStyle.Bold, Color.white); bigStyle.alignment = TextAnchor.MiddleCenter; bigStyle.wordWrap = false;
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(11.5f, scale), fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset(2, 2, 5, 5) };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale), fontStyle = style, wordWrap = true, normal = { textColor = color }
        };
    }
}
