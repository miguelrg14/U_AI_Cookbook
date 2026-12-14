// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.Squad
{
    /// <summary>
    ///     Visual demo of squad coordination. Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>a village with houses that hide and low walls that protect, three defenders behind sandbags</item>
    ///         <item>four attackers, either as a coordinated squad (formation, support and flankers, bounding overwatch,
    ///         suppressing fire) or each on its own</item>
    ///         <item>what the squad reads from the ground: how dangerous each cell is, where there is cover, where the flank is</item>
    ///         <item>a batch of battles in the background, to compare the two and each part of the coordination</item>
    ///     </list>
    /// </summary>
    public class SquadDemo : MonoBehaviour
    {
        enum Mode { Coordinated, Solo }

        static readonly Color GroundColour = new Color32(38, 44, 40, 255), HouseColour = new Color32(86, 88, 100, 255);
        static readonly Color WallColour = new Color32(150, 122, 86, 255), SandbagColour = new Color32(170, 140, 95, 255);
        static readonly Color SupportColour = new Color32(90, 190, 230, 255), FlankerColour = new Color32(185, 140, 245, 255);
        static readonly Color SoloColour = new Color32(200, 210, 225, 255), DefenderColour = new Color32(235, 105, 80, 255);
        static readonly Color DangerColour = new Color32(220, 70, 60, 255), CoverColour = new Color32(110, 205, 165, 255);
        static readonly Color FlankColour = new Color32(185, 140, 245, 255);
        static readonly string[] ModeNames = { "Coordinated squad", "Every soldier on its own" };
        static readonly string[] FormationNames = { "Wedge", "Line", "Column" };

        Mode mode = Mode.Coordinated;
        Formation formation = Formation.Wedge;
        bool suppressingFire = true, bounding = true;
        float defenderAim = 1f, timeScale = 1.5f;
        int seed = 1;
        bool running = true, showDanger = true, showSpots, showPaths = true;

        Battle battle;
        float[] danger;
        List<Spot> spots;
        float overlayTimer;
        readonly List<SoldierLabel> labels = new List<SoldierLabel>();

        // The batch of battles, run a few per frame
        static readonly string[] BatchNames = { "Coordinated squad", "  no suppressing fire", "  no bounding overwatch", "Every soldier on its own" };
        const int BatchSize = 40;
        int batchDone = -1;
        readonly int[] batchWins = new int[4];
        readonly float[] batchLost = new float[4], batchTime = new float[4];

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, monoStyle;
        float stylesScale = -1f;
        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly Rect Area = new Rect(0f, 0f, Map.Width, Map.Height);

        static Vector2 V(NVector2 v) => new Vector2(v.X, v.Y);

        class SoldierLabel : IAIDebugLabel
        {
            public Soldier Soldier;
            public List<Soldier> Comrades;

            // A soldier with a comrade close above it (or level, to its left) puts its label below, so the two don't overlap
            public Vector3 LabelPosition
            {
                get
                {
                    bool below = false;
                    foreach (Soldier other in Comrades)
                    {
                        if (other == Soldier || !other.Alive || NVector2.Distance(other.Position, Soldier.Position) >= 3f) continue;
                        float dy = other.Position.Y - Soldier.Position.Y;
                        // Higher up, or level and to the left: that one keeps the place above
                        if (dy > 0.3f || MathF.Abs(dy) <= 0.3f && other.Position.X < Soldier.Position.X) below = true;
                    }
                    return new Vector3(Soldier.Position.X, Soldier.Position.Y + (below ? -1.5f : 1f), 0f);
                }
            }
            public string DebugLabel => !Soldier.Alive ? null : Soldier.Side == Side.Defender
                ? (Soldier.Pinned ? "pinned down" : "holding")
                : Soldier.Status;
        }

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            Restart();
        }

        void OnDisable()
        {
            foreach (SoldierLabel label in labels) AIDebugView.Unregister(label);
        }

        ISquadMind MakeMind(int which) => which switch
        {
            1 => new CoordinatedSquad { Formation = formation, SuppressingFire = false },
            2 => new CoordinatedSquad { Formation = formation, Bounding = false },
            3 => new SoloSquad(),
            _ => mode == Mode.Solo ? (ISquadMind)new SoloSquad() : new CoordinatedSquad { Formation = formation, SuppressingFire = suppressingFire, Bounding = bounding },
        };

        void Restart()
        {
            battle = new Battle(MakeMind(-1), seed) { DefenderAim = defenderAim };
            foreach (SoldierLabel label in labels) AIDebugView.Unregister(label);
            labels.Clear();
            foreach (Soldier s in battle.Attackers) labels.Add(new SoldierLabel { Soldier = s, Comrades = battle.Attackers });
            foreach (Soldier s in battle.Defenders) labels.Add(new SoldierLabel { Soldier = s, Comrades = battle.Defenders });
            foreach (SoldierLabel label in labels) AIDebugView.Register(label);
            overlayTimer = 0f;
            RefreshOverlays();
        }

        void RefreshOverlays()
        {
            danger = Tactics.Danger(battle);
            spots = Tactics.Spots(battle);
        }

        void Update()
        {
            if (running && battle != null && !battle.Over)
            {
                // A fixed step, as in the batch, so what you see is what the numbers measure
                float budget = Mathf.Min(Time.deltaTime * timeScale, 0.25f);
                for (float t = 0f; t < budget - 1e-4f; t += 0.05f) battle.Step(0.05f);
            }
            overlayTimer -= Time.deltaTime;
            if (overlayTimer <= 0f && battle != null)
            {
                overlayTimer = 0.4f;
                RefreshOverlays();
            }

            if (batchDone >= 0 && batchDone < BatchSize * 4)
            {
                // Two battles per frame so the demo keeps running smoothly
                for (int k = 0; k < 2 && batchDone < BatchSize * 4; k++, batchDone++)
                {
                    int which = batchDone / BatchSize, s = batchDone % BatchSize;
                    Battle b = Battle.Simulate(which == 0 ? FullSquad() : MakeMind(which), 1000 + s, defenderAim);
                    if (b.Won)
                    {
                        batchWins[which]++;
                        batchTime[which] += b.Time;
                    }
                    batchLost[which] += 4 - b.Count(b.Attackers);
                }
            }
        }

        /// <summary> The batch's first row is the full coordinated squad, whatever the switches say </summary>
        ISquadMind FullSquad() => new CoordinatedSquad { Formation = formation };

        void StartBatch()
        {
            batchDone = 0;
            Array.Clear(batchWins, 0, 4);
            Array.Clear(batchLost, 0, 4);
            Array.Clear(batchTime, 0, 4);
        }

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;
            const float margin = 1.5f;

            float byHeight = (Area.height + margin) * 0.5f;
            float byWidth = (Area.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3(Area.center.x - (areaCentre - 0.5f) * visibleWidth, Area.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 440f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (battle == null || Camera.current != cam || !EnsureMaterial()) return;
            lineMaterial.SetPass(0);
            GL.PushMatrix();
            Map map = battle.Map;

            GL.Begin(GL.QUADS);
            Quad(Area.min, Area.max, GroundColour);
            if (showDanger && danger != null)
            {
                float most = 3f * Tactics.DangerWeight;
                for (int y = 0; y < map.Rows; y++)
                for (int x = 0; x < map.Columns; x++)
                {
                    float d = danger[y * map.Columns + x];
                    if (d <= 0f) continue;
                    Vector2 c = V(map.CellCentre(x, y));
                    Quad(c - Vector2.one * Map.Cell * 0.5f, c + Vector2.one * Map.Cell * 0.5f,
                        Color.Lerp(GroundColour, DangerColour, 0.06f + 0.3f * Mathf.Clamp01(d / most)));
                }
            }
            for (int i = 0; i < map.Boxes.Count; i++)
            {
                Box box = map.Boxes[i];
                Quad(V(box.Min), V(box.Max), box.Tall ? HouseColour : i == map.Boxes.Count - 1 ? SandbagColour : WallColour);
            }
            GL.End();

            GL.Begin(GL.LINES);
            foreach (Box box in map.Boxes)
                if (box.Tall) Rectangle(V(box.Min), V(box.Max), Color.Lerp(HouseColour, Color.white, 0.25f));
            Rectangle(Area.min, Area.max, new Color(1f, 1f, 1f, 0.25f));

            if (showPaths)
            {
                foreach (Soldier s in battle.Alive(battle.Attackers))
                {
                    if (!s.Moving) continue;
                    Col(new Color(ColourOf(s).r, ColourOf(s).g, ColourOf(s).b, 0.6f));
                    Line(V(s.Position), V(s.Path[s.Next]));
                    for (int i = s.Next + 1; i < s.Path.Count; i++) Line(V(s.Path[i - 1]), V(s.Path[i]));
                }
                if (battle.Mind is CoordinatedSquad squad)
                    foreach (Vector2 slot in ToUnity(squad.Slots)) Circle(slot, 0.35f, new Color(1f, 1f, 1f, 0.5f), 12);
            }

            foreach (Shot shot in battle.Shots)
            {
                Color c = shot.By == Side.Attacker ? new Color(1f, 0.95f, 0.6f, shot.Hit ? 1f : 0.45f) : new Color(1f, 0.5f, 0.35f, shot.Hit ? 1f : 0.45f);
                Col(c);
                Line(V(shot.From), V(shot.To));
            }

            foreach (Soldier s in Everyone())
            {
                if (!s.Alive) continue;
                // Suppression: a ring that fills up; solid once pinned
                if (s.Suppression > 0.05f)
                    Arc(V(s.Position), 0.62f, Mathf.Clamp01(s.Suppression), s.Pinned ? new Color(1f, 0.85f, 0.3f, 1f) : new Color(1f, 0.85f, 0.3f, 0.5f));
            }
            GL.End();

            GL.Begin(GL.TRIANGLES);
            if (showSpots && spots != null)
            {
                foreach (Spot spot in spots)
                {
                    if (spot.Nearest < 6f || spot.Sees == 0) continue;
                    if (spot.Covered) Disc(V(spot.Position), 0.16f, CoverColour, 8);
                    else if (spot.Flanks > 0 && spot.Nearest <= 16f) Disc(V(spot.Position), 0.1f, new Color(FlankColour.r, FlankColour.g, FlankColour.b, 0.7f), 6);
                }
            }
            foreach (Soldier s in Everyone())
            {
                Vector2 p = V(s.Position);
                if (!s.Alive)
                {
                    Cross(p, 0.35f, new Color(0.5f, 0.5f, 0.55f, 1f));
                    continue;
                }
                Color c = ColourOf(s);
                Disc(p, s.Pinned ? 0.38f : 0.45f, c, 16);
                // Health as a bar under the soldier
                float h = Mathf.Clamp01(s.Health / Soldier.MaxHealth);
                Rect(p + new Vector2(-0.45f, -0.75f), p + new Vector2(0.45f, -0.63f), new Color(0f, 0f, 0f, 0.6f));
                Rect(p + new Vector2(-0.45f, -0.75f), p + new Vector2(-0.45f + 0.9f * h, -0.63f), Color.Lerp(new Color(0.9f, 0.3f, 0.25f), new Color(0.4f, 0.85f, 0.5f), h));
            }
            GL.End();
            GL.PopMatrix();
        }

        IEnumerable<Soldier> Everyone()
        {
            foreach (Soldier s in battle.Attackers) yield return s;
            foreach (Soldier s in battle.Defenders) yield return s;
        }

        static IEnumerable<Vector2> ToUnity(List<NVector2> points)
        {
            foreach (NVector2 p in points) yield return V(p);
        }

        static Color ColourOf(Soldier s) => s.Side == Side.Defender ? DefenderColour
            : s.Role == Role.Support ? SupportColour : s.Role == Role.Flanker ? FlankerColour : SoloColour;

        static void Col(Color colour) => GL.Color(QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour);

        static void Quad(Vector2 min, Vector2 max, Color colour)
        {
            Col(colour);
            GL.Vertex(min);
            GL.Vertex(new Vector2(max.x, min.y));
            GL.Vertex(max);
            GL.Vertex(new Vector2(min.x, max.y));
        }

        /// <summary> A filled rectangle made of two triangles (for use inside GL.TRIANGLES) </summary>
        static void Rect(Vector2 min, Vector2 max, Color colour)
        {
            Col(colour);
            Vector2 b = new Vector2(max.x, min.y), d = new Vector2(min.x, max.y);
            GL.Vertex(min); GL.Vertex(b); GL.Vertex(max);
            GL.Vertex(min); GL.Vertex(max); GL.Vertex(d);
        }

        static void Rectangle(Vector2 min, Vector2 max, Color colour)
        {
            Col(colour);
            Vector2 b = new Vector2(max.x, min.y), d = new Vector2(min.x, max.y);
            Line(min, b); Line(b, max); Line(max, d); Line(d, min);
        }

        static void Circle(Vector2 centre, float radius, Color colour, int segments) => Arc(centre, radius, 1f, colour, segments);

        static void Arc(Vector2 centre, float radius, float fraction, Color colour, int segments = 24)
        {
            Col(colour);
            int n = Mathf.Max(1, Mathf.RoundToInt(segments * fraction));
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * 0.5f - i * Mathf.PI * 2f / segments, a1 = Mathf.PI * 0.5f - (i + 1) * Mathf.PI * 2f / segments;
                Line(centre + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius, centre + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius);
            }
        }

        static void Disc(Vector2 centre, float radius, Color colour, int segments)
        {
            Col(colour);
            Vector2 previous = centre + new Vector2(radius, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 next = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                GL.Vertex(centre); GL.Vertex(previous); GL.Vertex(next);
                previous = next;
            }
        }

        /// <summary> A fallen soldier: an X made of two thin quads (for use inside GL.TRIANGLES) </summary>
        static void Cross(Vector2 centre, float size, Color colour)
        {
            Col(colour);
            foreach (Vector2 d in new[] { new Vector2(1f, 1f), new Vector2(1f, -1f) })
            {
                Vector2 a = centre - d * size, b = centre + d * size;
                Vector2 n = new Vector2(-d.y, d.x).normalized * 0.06f;
                GL.Vertex(a - n); GL.Vertex(b - n); GL.Vertex(b + n);
                GL.Vertex(a - n); GL.Vertex(b + n); GL.Vertex(a + n);
            }
        }

        static void Line(Vector2 a, Vector2 b)
        {
            GL.Vertex(a);
            GL.Vertex(b);
        }

        bool EnsureMaterial()
        {
            if (lineMaterial == null) lineMaterial = GLMaterial.Get();
            return lineMaterial != null;
        }

        // ---------------------------------------------------------------- panel (IMGUI)

        void OnGUI()
        {
            if (battle == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Squad · Coordinated Tactics", titleStyle);
            GUILayout.Label("Four attackers against three defenders behind sandbags. Together, some keep the defenders' heads " +
                            "down while the others go round to where the sandbags don't help.", smallStyle);
            GUILayout.Space(6 * scale);

            GUILayout.Label("THE SQUAD", headerStyle);
            var newMode = (Mode)GUILayout.Toolbar((int)mode, ModeNames, buttonStyle);
            if (newMode != mode)
            {
                mode = newMode;
                Restart();
            }
            if (mode == Mode.Coordinated)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Moving up in", labelStyle, GUILayout.ExpandWidth(false));
                var newFormation = (Formation)GUILayout.Toolbar((int)formation, FormationNames, buttonStyle);
                GUILayout.EndHorizontal();
                bool newSuppressing = GUILayout.Toggle(suppressingFire, " Suppressing fire (many shots, barely aimed)");
                bool newBounding = GUILayout.Toggle(bounding, " Bounding overwatch (one moves, the other covers)");
                if (newFormation != formation || newSuppressing != suppressingFire || newBounding != bounding)
                {
                    formation = newFormation;
                    suppressingFire = newSuppressing;
                    bounding = newBounding;
                    Restart();
                }
            }
            GUILayout.Label(battle.Mind.Phase, labelStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("THE BATTLE", headerStyle);
            GUILayout.Label($"{battle.Time:F0} s  ·  <b>{battle.Outcome}</b>  ·  attackers {battle.Count(battle.Attackers)}/4, defenders {battle.Count(battle.Defenders)}/3", labelStyle);
            GUILayout.Label($"Attackers: {battle.AttackerShots} shots, {battle.AttackerHits} hits  ·  defenders: {battle.DefenderShots} shots, {battle.DefenderHits} hits", labelStyle);
            float pinned = battle.DefenderAliveTime > 0f ? battle.DefenderPinnedTime / battle.DefenderAliveTime : 0f;
            GUILayout.Label($"Defenders kept pinned down {100f * pinned:F0}% of the time", labelStyle);
            int from = Mathf.Max(0, battle.Log.Count - 5);
            for (int i = from; i < battle.Log.Count; i++) GUILayout.Label($"{battle.Log[i].time:F1} s   {battle.Log[i].text}", monoStyle);
            float aim = Slider($"Defenders' aim: ×{defenderAim:F1}", defenderAim, 0.5f, 3f);
            if (!Mathf.Approximately(aim, defenderAim))
            {
                defenderAim = Mathf.Round(aim * 10f) / 10f;
                battle.DefenderAim = defenderAim;
            }
            timeScale = Slider($"Speed: ×{timeScale:F1}", timeScale, 0.5f, 4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Same battle again", buttonStyle)) Restart();
            if (GUILayout.Button("Another battle", buttonStyle))
            {
                seed++;
                Restart();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("WHAT THE SQUAD READS FROM THE GROUND", headerStyle);
            showDanger = GUILayout.Toggle(showDanger, " Danger: how many defenders can shoot at each cell");
            showSpots = GUILayout.Toggle(showSpots, " Spots: green = cover to fire from, violet = on their flank");
            showPaths = GUILayout.Toggle(showPaths, " Paths and formation slots");

            GUILayout.Space(6 * scale);
            GUILayout.Label($"{BatchSize} BATTLES OF EACH", headerStyle);
            if (GUILayout.Button(batchDone >= 0 && batchDone < BatchSize * 4 ? $"Fighting... {batchDone}/{BatchSize * 4}" : "Fight them (in the background)", buttonStyle)
                && (batchDone < 0 || batchDone >= BatchSize * 4)) StartBatch();
            if (batchDone > 0)
            {
                Row("", "won", "lost", "time to win", headerStyle, scale);
                for (int i = 0; i < 4; i++)
                {
                    int played = Mathf.Clamp(batchDone - i * BatchSize, 0, BatchSize);
                    if (played == 0) continue;
                    Row(BatchNames[i].Trim(), $"{100f * batchWins[i] / played:F0}%", $"{batchLost[i] / played:F2}",
                        batchWins[i] > 0 ? $"{batchTime[i] / batchWins[i]:F0} s" : "-", i == 0 || i == 3 ? labelStyle : monoStyle, scale);
                }
                GUILayout.Label("Lost: attackers killed per battle, out of 4. With the defenders' aim set above.", smallStyle);
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        static void Row(string name, string won, string lost, string time, GUIStyle style, float scale)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, style, GUILayout.Width(190f * scale));
            GUILayout.Label(won, style, GUILayout.Width(50f * scale));
            GUILayout.Label(lost, style, GUILayout.Width(50f * scale));
            GUILayout.Label(time, style);
            GUILayout.EndHorizontal();
        }

        float Slider(string label, float value, float min, float max)
        {
            GUILayout.Label(label, labelStyle);
            return GUILayout.HorizontalSlider(value, min, max);
        }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;
            int pad = Mathf.RoundToInt(16 * scale);
            panelStyle = CookbookSkin.PanelStyle(scale, pad);
            titleStyle = Label(22, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(14, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            labelStyle.richText = true;
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            monoStyle = Label(12, scale, FontStyle.Normal, new Color32(200, 206, 218, 255));
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(13, scale), fontStyle = FontStyle.Bold, wordWrap = false };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale),
            fontStyle = style,
            wordWrap = true,
            normal = { textColor = color }
        };
    }
}
