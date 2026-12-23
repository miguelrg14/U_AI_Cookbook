// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.BellWarden
{
    /// <summary>
    ///     The tree drawn live, what it knows, why it refused, the switches and the last twenty seconds; and the table of
    ///     the lab. Decorators are not boxes of their own: a cooldown is a ring and a guard a mark on the node they wrap.
    /// </summary>
    sealed class TreeView
    {
        sealed class Box
        {
            public Node Node, Outer;
            public readonly List<Node> Wraps = new List<Node>();
            public readonly List<Box> Children = new List<Box>();
            public int Depth, Leaves;
            public float Row;
            public string Label;
            public Rect Rect;
            public bool Running;
        }

        const int Flash = 40;
        static readonly Color Back = new Color(0.035f, 0.04f, 0.07f, 0.95f), Idle = new Color(0.13f, 0.145f, 0.2f, 1f), Lit = new Color(0.16f, 0.5f, 0.42f, 1f),
            Edge = new Color(0.32f, 0.35f, 0.45f, 1f), LitEdge = new Color(0.45f, 1f, 0.8f, 1f), Good = new Color(0.35f, 0.85f, 0.4f, 1f), Bad = new Color(0.95f, 0.35f, 0.3f, 1f),
            Cut = new Color(1f, 0.62f, 0.2f, 1f), Gold = new Color(1f, 0.82f, 0.42f, 1f), Soft = new Color(0.68f, 0.72f, 0.84f, 1f);
        static readonly Color[] Inks =
        {
            Color.clear, new Color(0.45f, 0.75f, 1f), new Color(1f, 0.75f, 0.3f), new Color(0.75f, 0.6f, 1f), new Color(1f, 0.35f, 0.25f),
            new Color(1f, 0.5f, 0.6f), new Color(0.9f, 0.5f, 0.2f), new Color(0.4f, 0.9f, 0.8f), new Color(0.95f, 0.3f, 0.75f), new Color(0.95f, 0.9f, 0.45f)
        };
        static readonly string[] ShortMoves = { "", "Jab", "Sweep", "Back", "Toll", "Leap", "Ring", "Chain", "Whirl", "Bells" };

        readonly WardenDemo demo;
        readonly Dictionary<Tree, List<Box>> layouts = new Dictionary<Tree, List<Box>>();
        GUIStyle text, centre, bold, head, small, button, tiny;
        float scale = -1f, s;
        int row;
        Material material;

        public TreeView(WardenDemo demo) => this.demo = demo;

        static string F(float v, string format) => v.ToString(format, CultureInfo.InvariantCulture);

        void Styles(float wanted)
        {
            if (text != null && Mathf.Approximately(wanted, scale)) return;
            scale = wanted;
            GUIStyle Label(float size, FontStyle style, TextAnchor anchor) => new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(9, Mathf.RoundToInt(size * wanted)), fontStyle = style, alignment = anchor, wordWrap = false, clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0), normal = { textColor = Color.white }, hover = { textColor = Color.white }
            };
            text = Label(13.5f, FontStyle.Normal, TextAnchor.MiddleLeft);
            centre = Label(13.5f, FontStyle.Normal, TextAnchor.MiddleCenter);
            bold = Label(14f, FontStyle.Bold, TextAnchor.MiddleLeft);
            head = Label(17f, FontStyle.Bold, TextAnchor.MiddleLeft);
            small = Label(12.5f, FontStyle.Normal, TextAnchor.MiddleLeft);
            tiny = Label(11.5f, FontStyle.Normal, TextAnchor.MiddleCenter);
            button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.Max(9, Mathf.RoundToInt(13f * wanted)), fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset(1, 1, 1, 1) };
        }

        void Write(Rect r, string what, GUIStyle style, Color ink)
        {
            GUI.color = ink;
            GUI.Label(r, what, style);
            GUI.color = Color.white;
        }

        // ---------------------------------------------------------------- layout

        List<Box> Layout(Tree tree)
        {
            if (layouts.TryGetValue(tree, out var boxes)) return boxes;
            boxes = layouts[tree] = new List<Box>();
            float next = 0f;
            Box Build(Node node, int depth)
            {
                var box = new Box { Outer = node, Depth = depth };
                while (node is Decorator d) { box.Wraps.Add(node); node = d.Child; }
                box.Node = node;
                box.Label = node is Sequence ? "> " + node.Name : node is Selector sel ? (sel.Shuffled ? "~ " : "? ") + node.Name : node is Parallel ? "= " + node.Name : node.Name;
                foreach (var w in box.Wraps) if (w is Repeat) box.Label += " x2";
                boxes.Add(box);
                foreach (var c in node.Children) box.Children.Add(Build(c, depth + 1));
                if (box.Children.Count == 0) box.Row = next++;
                else box.Row = (box.Children[0].Row + box.Children[box.Children.Count - 1].Row) * 0.5f;
                return box;
            }
            Build(tree.Root, 0);
            return boxes;
        }

        // ---------------------------------------------------------------- what a node was doing at a frame

        static bool RunningAt(Trace t, int frame, Box b) => (t.MarkAt(frame, b.Node.Id) & Mark.Running) != 0;

        /// <summary> The latest thing that happened to the node, and how long before the frame </summary>
        static Mark Recent(Trace t, int frame, Box b, out int age)
        {
            for (age = 0; age < Flash && frame - age >= t.First; age++)
            {
                var m = t.MarkAt(frame - age, b.Node.Id) & ~Mark.Running;
                foreach (var w in b.Wraps) m |= t.MarkAt(frame - age, w.Id) & Mark.Refused;
                if (m != Mark.None) return m;
            }
            return Mark.None;
        }

        static string Reason(Trace t, int frame, Box b)
        {
            foreach (var w in b.Wraps)
            {
                if ((t.MarkAt(frame, w.Id) & Mark.Refused) == 0) continue;
                if (w.Order == Order.Forbid) return "forbidden";
                return w is Cooldown ? "cooling down" : "not " + w.Name;
            }
            return b.Node.Order == Order.Forbid ? "forbidden" : "refused";
        }

        // ---------------------------------------------------------------- the panel

        public void Draw(Rect area)
        {
            var fight = demo.fight;
            var tree = fight.Brain.Tree;
            var trace = fight.Brain.Trace;
            s = Mathf.Min(area.height / 900f, area.width / 700f);
            Styles(s);
            GUI.depth = 5;
            WardenDemo.Fill(area, Back);
            WardenDemo.Fill(new Rect(area.x, area.y, 1.5f, area.height), Edge);
            int frame = demo.scrub >= 0 ? Mathf.Clamp(demo.scrub, trace.First, Mathf.Max(0, trace.Count - 1)) : trace.Count - 1;
            float x = area.x + 12f * s, w = area.width - 24f * s, y = 40f * s;

            var b = fight.Boss;
            Write(new Rect(x, y, w, 22f * s), "BEHAVIOUR TREE", head, Gold);
            string when = demo.scrub >= 0 ? F((frame - trace.Count + 1) / 60f, "0.0") + " s" : demo.paused ? "paused, tick " + fight.Tick : "live, tick " + fight.Tick;
            Write(new Rect(x + 180f * s, y, w - 180f * s, 22f * s), when + "   tempo " + F(fight.Brain.Pace, "0.00") + (fight.On.Director ? " (director)" : ""), text, demo.scrub >= 0 ? Cut : Soft);
            y += 22f * s;
            Write(new Rect(x, y, w, 18f * s), fight.Brain.Trick != null && demo.scrub < 0 ? "Habit used: it " + fight.Brain.Trick : "Click a node: force it. Right click: forbid it.", small,
                fight.Brain.Trick != null && demo.scrub < 0 ? Gold : Soft);
            y += 22f * s;

            float bottom = 344f * s, treeHeight = area.height - y - bottom;
            if (frame >= 0) DrawTree(tree, trace, frame, new Rect(x, y, w, treeHeight));
            y += treeHeight + 4f * s;

            // Why not
            WardenDemo.Fill(new Rect(x, y, w, 1f), Edge);
            Write(new Rect(x, y + 3f * s, w, 17f * s), "REFUSED", bold, Gold);
            var boxes = Layout(tree);
            int shown = 0;
            if (frame >= 0)
                foreach (var box in boxes)
                {
                    if (RunningAt(trace, frame, box) || (Recent(trace, frame, box, out int age) & Mark.Refused) == 0) continue;
                    var at = new Rect(x + 88f * s + shown % 2 * (w - 88f * s) / 2f, y + 3f * s + shown / 2 * 17f * s, (w - 88f * s) / 2f - 4f * s, 17f * s);
                    Write(at, box.Node.Name + ": " + Reason(trace, frame - age, box), small, new Color(1f, 0.66f, 0.6f, 1f - 0.5f * age / Flash));
                    if (++shown == 6) break;
                }
            if (shown == 0) Write(new Rect(x + 88f * s, y + 3f * s, w, 17f * s), "nothing just now", small, Soft);
            y += 58f * s;

            // Blackboard
            WardenDemo.Fill(new Rect(x, y, w, 1f), Edge);
            Write(new Rect(x, y + 3f * s, w, 17f * s), "BLACKBOARD", bold, Gold);
            y += 21f * s;
            for (int k = 0; k < Key.Names.Length && frame >= 0; k++)
            {
                float v = trace.BoardAt(frame, k);
                string value = k == Key.Phase ? F(v, "0") : k == Key.Distance ? F(v, "0.0") + " m" : k == Key.Side || k == Key.Tempo ? F(v, "0.00") :
                    k == Key.Early || k == Key.Greed ? F(v * 100f, "0") + " %" : v > 0f ? "yes" : "no";
                bool flag = value == "yes";
                var cell = new Rect(x + k % 3 * w / 3f, y + k / 3 * 16.5f * s, w / 3f - 10f * s, 16.5f * s);
                Write(cell, Key.Names[k], small, Soft);
                Write(new Rect(cell.x + cell.width - 52f * s, cell.y, 52f * s, cell.height), value, small, flag ? LitEdge : Color.white);
            }
            y += 5 * 16.5f * s + 5f * s;

            // Switches
            WardenDemo.Fill(new Rect(x, y, w, 1f), Edge);
            y += 5f * s;
            var on = fight.On;
            var next = on;
            float cw = w / 6f;
            next.Telegraphs = Switch(new Rect(x, y, cw, 24f * s), "Wind-ups", on.Telegraphs);
            next.Budget = Switch(new Rect(x + cw, y, cw, 24f * s), "Budget", on.Budget);
            next.Learns = Switch(new Rect(x + cw * 2, y, cw, 24f * s), "Learns", on.Learns);
            next.Delay = Switch(new Rect(x + cw * 3, y, cw, 24f * s), "Delay", on.Delay);
            next.Director = Switch(new Rect(x + cw * 4, y, cw, 24f * s), "Director", on.Director);
            next.Random = Switch(new Rect(x + cw * 5, y, cw, 24f * s), "Random", on.Random);
            if (!next.Equals(on)) demo.SetSwitches(next);
            y += 28f * s;
            string[] names = { "You", "Novice", "Regular", "Expert", demo.paused ? "Go on" : "Pause", "Step", "Lab (B)", "Forget" };
            for (int i = 0; i < names.Length; i++)
            {
                var r = new Rect(x + i * w / names.Length + 1f, y, w / names.Length - 2f, 24f * s);
                if (i < 4 && i == (int)demo.who) WardenDemo.Fill(new Rect(r.x, r.yMax, r.width, 2.5f * s), LitEdge);
                if (!GUI.Button(r, names[i], button)) continue;
                if (i < 4) demo.Choose((WardenDemo.Who)i);
                else if (i == 4) { demo.paused = !demo.paused; if (!demo.paused) demo.scrub = -1; }
                else if (i == 5) demo.StepOne();
                else if (i == 6) demo.OpenLab();
                else demo.Restart(false);
            }
            y += 32f * s;
            DrawStrip(trace, frame, new Rect(x, y, w, area.height - y - 8f * s));
        }

        bool Switch(Rect r, string name, bool on)
        {
            var box = new Rect(r.x + 1f, r.y, r.width - 2f, r.height);
            WardenDemo.Fill(box, on ? new Color(0.14f, 0.36f, 0.31f, 1f) : new Color(0.2f, 0.13f, 0.15f, 1f));
            WardenDemo.Fill(new Rect(box.x, box.y, 3f * s, box.height), on ? LitEdge : Bad);
            Write(box, name + (on ? ": on" : ": off"), tiny, on ? Color.white : new Color(1f, 0.75f, 0.72f));
            return GUI.Button(box, GUIContent.none, GUIStyle.none) ? !on : on;
        }

        bool Ink()
        {
            if (material == null) material = GLMaterial.Get();
            if (material == null) return false;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
            Pen.Begin();
            return true;
        }

        static void Done() { Pen.End(); GL.PopMatrix(); }

        void DrawTree(Tree tree, Trace trace, int frame, Rect area)
        {
            var boxes = Layout(tree);
            int leaves = 0, depth = 0;
            foreach (var b in boxes) { if (b.Children.Count == 0) leaves++; depth = Mathf.Max(depth, b.Depth); }
            float pitch = Mathf.Min(area.height / leaves, 30f * s), height = Mathf.Max(12f, pitch - 4f * s), top = area.y + (area.height - pitch * leaves) * 0.5f;
            // Inner columns are narrower than the leaves', whose names are the long ones
            float gap = 13f * s, inner = (area.width - 190f * s - gap * depth) / depth;
            foreach (var b in boxes)
                b.Rect = new Rect(area.x + b.Depth * (inner + gap), top + b.Row * pitch + (pitch - height) * 0.5f, b.Children.Count == 0 ? area.width - b.Depth * (inner + gap) : inner, height);
            foreach (var b in boxes) b.Running = RunningAt(trace, frame, b);

            var mouse = Event.current.mousePosition;
            Box hover = null;
            foreach (var b in boxes) if (b.Rect.Contains(mouse)) hover = b;
            if (Event.current.type == EventType.MouseDown && hover != null)
            {
                if (Event.current.button == 0) { var order = hover.Node.Order == Order.Force ? Order.None : Order.Force; hover.Node.Order = order; hover.Outer.Order = order == Order.Force && hover.Outer == hover.Node ? order : Order.None; }
                else { var order = hover.Outer.Order == Order.Forbid ? Order.None : Order.Forbid; hover.Node.Order = Order.None; hover.Outer.Order = order; }
                demo.fight.Brain.Rethink();
                Event.current.Use();
            }
            if (Event.current.type != EventType.Repaint) return;

            if (Ink())
            {
                // Links first: the running ones on top
                for (int pass = 0; pass < 2; pass++)
                    foreach (var b in boxes)
                        foreach (var c in b.Children)
                        {
                            bool lit = b.Running && c.Running;
                            if (lit != (pass == 1)) continue;
                            Color ink = lit ? LitEdge : Edge * 0.9f;
                            float mid = b.Rect.xMax + gap * 0.5f, half = lit ? 1.6f * s + 0.4f : 0.8f;
                            Vector2 a = new Vector2(b.Rect.xMax, b.Rect.center.y), z = new Vector2(c.Rect.x, c.Rect.center.y);
                            Pen.Line(a, new Vector2(mid + half, a.y), half, ink);
                            Pen.Line(new Vector2(mid, a.y), new Vector2(mid, z.y), half, ink);
                            Pen.Line(new Vector2(mid - half, z.y), z, half, ink);
                        }
                foreach (var b in boxes)
                {
                    var r = b.Rect;
                    var recent = Recent(trace, frame, b, out int age);
                    float fade = 1f - age / (float)Flash;
                    Color fill = b.Running ? Lit : Idle, rim = b.Running ? LitEdge : Edge;
                    if (recent != Mark.None)
                    {
                        Color flash = (recent & Mark.Success) != 0 ? Good : (recent & Mark.Aborted) != 0 ? Cut : (recent & Mark.Failure) != 0 ? Bad : new Color(0.75f, 0.3f, 0.34f);
                        float strength = (recent & Mark.Refused) != 0 && (recent & (Mark.Success | Mark.Failure | Mark.Aborted)) == 0 ? 0.45f : 1f;
                        rim = Color.Lerp(rim, flash, fade * strength);
                        if (!b.Running) fill = Color.Lerp(fill, flash * 0.55f + new Color(0f, 0f, 0f, 0.45f), fade * strength);
                    }
                    if (b.Node.Order == Order.Force) rim = Gold;
                    if (b.Outer.Order == Order.Forbid) { rim = Bad; fill = new Color(0.22f, 0.08f, 0.09f); }
                    float t = b.Running || b.Node.Order != Order.None || b.Outer.Order != Order.None ? 2f : 1f;
                    Pen.Box(r.x - t, r.y - t, r.width + t * 2f, r.height + t * 2f, rim);
                    Pen.Box(r.x, r.y, r.width, r.height, fill);
                    float right = r.xMax - height * 0.5f;
                    foreach (var w in b.Wraps)
                    {
                        var at = new Vector2(right, r.center.y);
                        if (w is Cooldown)
                        {
                            float left = trace.CoolingAt(frame, w.Id), radius = height * 0.34f;
                            Pen.Ring(at, radius, 2.2f * s + 0.3f, new Color(1f, 1f, 1f, 0.16f), 20);
                            for (int i = 0; i < 20; i++)
                            {
                                if (i / 20f >= left) break;
                                float a0 = i * Mathf.PI / 10f - Mathf.PI / 2f, a1 = a0 + Mathf.PI / 10f;
                                Vector2 p = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), q = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                                float inside = radius - 2.2f * s - 0.3f;
                                Pen.Four(at + p * inside, at + p * radius, at + q * radius, at + q * inside, Gold);
                            }
                            right -= height * 0.8f;
                        }
                        else if (w is Guard)
                        {
                            // A small diamond on the left edge: the node has a condition
                            Color ink = (trace.MarkAt(frame, w.Id) & Mark.Refused) != 0 ? Bad : b.Running ? LitEdge : Soft;
                            float d = 4f * s + 0.5f;
                            var c = new Vector2(r.x + 6f * s, r.center.y);
                            Pen.Four(c + new Vector2(-d, 0f), c + new Vector2(0f, -d), c + new Vector2(d, 0f), c + new Vector2(0f, d), ink);
                        }
                    }
                }
                Done();
            }
            foreach (var b in boxes)
            {
                bool guarded = false, cooled = false;
                foreach (var w in b.Wraps) { guarded |= w is Guard; cooled |= w is Cooldown; }
                float from = guarded ? 14f * s : 5f * s;
                Write(new Rect(b.Rect.x + from, b.Rect.y, b.Rect.width - from - (cooled ? height : 2f), b.Rect.height), b.Label, b.Running ? bold : text, b.Running ? Color.white : Soft);
            }
            if (hover != null) Tooltip(hover, trace, frame, area);
        }

        void Tooltip(Box b, Trace trace, int frame, Rect area)
        {
            var lines = new List<string> { b.Node.Name + (b.Node is Selector sel ? sel.Shuffled ? ": one of these, drawn by weight" : ": the first that can, in order" : b.Node is Sequence ? ": all of these in turn" : b.Node is Parallel ? ": all at once" : "") };
            foreach (var w in b.Wraps)
                if (w is Guard g) lines.Add("only if: " + g.Name + (g.Mode == Aborts.Lower ? " (cuts lower branches)" : g.Mode == Aborts.Both ? " (cuts itself and lower)" : ""));
                else if (w is Cooldown c) lines.Add("cooldown " + F(c.Ticks / 60f, "0") + " s, " + F(trace.CoolingAt(frame, w.Id) * c.Ticks / 60f, "0.0") + " s to go");
                else lines.Add("twice in a row");
            if ((Recent(trace, frame, b, out int age) & Mark.Refused) != 0) lines.Add("refused: " + Reason(trace, frame - age, b));
            lines.Add(b.Node.Order == Order.Force ? "forced (click to free)" : b.Outer.Order == Order.Forbid ? "forbidden (right click to free)" : "click: force   right click: forbid");
            float width = 0f, h = 17f * s;
            foreach (var l in lines) width = Mathf.Max(width, small.CalcSize(new GUIContent(l)).x);
            var mouse = Event.current.mousePosition;
            var r = new Rect(Mathf.Min(mouse.x + 14f, area.xMax - width - 16f), Mathf.Min(mouse.y + 14f, area.yMax - lines.Count * h - 10f), width + 16f, lines.Count * h + 10f);
            WardenDemo.Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), Gold);
            WardenDemo.Fill(r, new Color(0.05f, 0.05f, 0.09f, 1f));
            for (int i = 0; i < lines.Count; i++) Write(new Rect(r.x + 8f, r.y + 5f + i * h, r.width, h), lines[i], small, Color.white);
        }

        /// <summary> Twenty seconds: the attacks as blocks and below them what became of each blow. Drag to go back </summary>
        void DrawStrip(Trace trace, int frame, Rect area)
        {
            var fight = demo.fight;
            Write(new Rect(area.x, area.y, area.width, 16f * s), "LAST 20 SECONDS   drag to go back  ·  , and . step", small, Soft);
            var strip = new Rect(area.x, area.y + 18f * s, area.width, area.height - 34f * s);
            WardenDemo.Fill(strip, new Color(0.08f, 0.09f, 0.13f, 1f));
            float per = strip.width / Trace.Frames;
            int from = trace.First, count = trace.Count - from;
            float start = strip.xMax - count * per;
            float lane = strip.height * 0.6f;

            var e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && new Rect(strip.x, strip.y - 4f, strip.width, strip.height + 20f * s).Contains(e.mousePosition) && count > 0)
            {
                int at = from + Mathf.RoundToInt((e.mousePosition.x - start) / per);
                demo.scrub = at >= trace.Count - 2 ? -1 : Mathf.Clamp(at, from, trace.Count - 1);
                demo.paused = demo.scrub >= 0 || demo.paused;
                e.Use();
            }
            if (e.type != EventType.Repaint) return;

            for (int f = from; f < trace.Count;)
            {
                Move m = trace.StartedAt(f);
                if (m == Move.None) { f++; continue; }
                int end = f + 1;
                while (end < trace.Count && trace.BoardAt(end, Key.Busy) > 0f && trace.StartedAt(end) == Move.None) end++;
                if (end == f + 1) while (end < trace.Count && end < f + 3) end++;
                var block = new Rect(start + (f - from) * per, strip.y + 3f, Mathf.Max(2f, (end - f) * per - 1f), lane - 4f);
                WardenDemo.Fill(block, Inks[(int)m] * 0.8f);
                if (block.width > tiny.CalcSize(new GUIContent(ShortMoves[(int)m])).x + 2f) Write(block, ShortMoves[(int)m], tiny, Color.black);
                f = end;
            }
            // What happened: the fight counts ticks, the strip counts frames of the tree, one each
            int offset = fight.Tick - trace.Count;
            foreach (var n in demo.notes)
            {
                int f = n.Tick - offset;
                if (f < from || f >= trace.Count) continue;
                Color ink = n.Kind == Happening.Hit ? Bad : n.Kind == Happening.Parry ? Gold : n.Kind == Happening.Dodged ? LitEdge : n.Kind == Happening.Block ? Soft : n.Kind == Happening.Land ? Color.clear : Color.white;
                WardenDemo.Fill(new Rect(start + (f - from) * per - 1.5f, strip.y + lane + 2f, 3f, strip.height - lane - 4f), ink);
            }
            if (demo.scrub >= 0) WardenDemo.Fill(new Rect(start + (frame - from) * per - 1f, strip.y - 3f, 2f, strip.height + 6f), Color.white);
            float lx = area.x;
            void Legend(string name, Color ink)
            {
                WardenDemo.Fill(new Rect(lx, strip.yMax + 5f * s, 8f * s, 8f * s), ink);
                Write(new Rect(lx + 12f * s, strip.yMax + 2f * s, 90f * s, 14f * s), name, small, Soft);
                lx += 92f * s;
            }
            Legend("hit", Bad); Legend("parried", Gold); Legend("dodged", LitEdge); Legend("blocked", Soft); Legend("phase", Color.white);
        }

        // ---------------------------------------------------------------- the lab

        static readonly string[] Columns = { "Novice wins", "Regular wins", "Expert wins", "Habit: blows that land", "Guard: hits a minute", "Variety (bits)" };

        public void DrawLab()
        {
            var lab = demo.lab;
            float W = Screen.width, H = Screen.height;
            s = Mathf.Min(H / 900f, W / 1600f);
            Styles(s);
            GUI.depth = 5;
            WardenDemo.Fill(new Rect(0f, 0f, W, H), new Color(0.035f, 0.04f, 0.07f, 0.985f));
            float help = HelpSpace.Right > 0f ? HelpSpace.Right : 0f;
            float x = help + 30f * s, w = W - x - 30f * s, y = 50f * s;
            Write(new Rect(x, y, w, 26f * s), "THE LAB: stand-in heroes against seven bosses", head, Gold);
            Write(new Rect(x, y + 28f * s, w, 18f * s), lab.Finished ? lab.Done + " fights run. B: back to the duel. Click a row to see its damage by attack." : "Running: " + lab.Done + " of " + lab.Total + " fights", text, Soft);
            WardenDemo.Fill(new Rect(x, y + 50f * s, w, 5f * s), Idle);
            WardenDemo.Fill(new Rect(x, y + 50f * s, w * lab.Done / lab.Total, 5f * s), LitEdge);
            y += 68f * s;
            float first = 190f * s, cell = (w - first) / Columns.Length, line = 38f * s;
            for (int c = 0; c < Columns.Length; c++) Write(new Rect(x + first + c * cell, y, cell - 6f * s, 20f * s), Columns[c], small, Gold);
            y += 24f * s;
            for (int b = 0; b < Lab.Bosses.Length; b++)
            {
                var r = new Rect(x, y + b * line, w, line - 3f * s);
                WardenDemo.Fill(r, b == row ? new Color(0.14f, 0.2f, 0.28f, 1f) : b % 2 == 0 ? new Color(0.08f, 0.09f, 0.13f, 1f) : new Color(0.06f, 0.07f, 0.1f, 1f));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) row = b;
                Write(new Rect(x + 10f * s, r.y, first, r.height), Lab.Bosses[b], bold, b == 0 ? LitEdge : Color.white);
                var mix = new Tally[3];
                for (int c = 0; c < 3; c++) mix[c] = lab.Table[b, c];
                var habit = lab.Table[b, Lab.Habit];
                var guard = lab.Table[b, Lab.Guard];
                for (int c = 0; c < Columns.Length; c++)
                {
                    float value, full;
                    string shown;
                    Color ink;
                    if (c < 3) { if (mix[c].Fights == 0) continue; value = mix[c].WinRate; full = 1f; shown = F(value * 100f, "0") + " %"; ink = new Color(0.3f, 0.65f, 0.9f); }
                    else if (c == 3) { if (habit.Fights == 0) continue; value = habit.Accuracy; full = 1f; shown = F(value * 100f, "0") + " %"; ink = new Color(0.9f, 0.6f, 0.25f); }
                    else if (c == 4) { if (guard.Fights == 0) continue; value = guard.HitsPerMinute; full = 30f; shown = F(value, "0.0"); ink = Bad; }
                    else { if (mix[1].Fights == 0) continue; value = mix[1].Entropy; full = 3.17f; shown = F(value, "0.00"); ink = new Color(0.6f, 0.5f, 0.9f); }
                    var bar = new Rect(x + first + c * cell, r.y + 6f * s, cell - 70f * s, r.height - 12f * s);
                    WardenDemo.Fill(bar, new Color(1f, 1f, 1f, 0.06f));
                    WardenDemo.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(value / full), bar.height), ink);
                    Write(new Rect(bar.xMax + 8f * s, r.y, 60f * s, r.height), shown, text, Color.white);
                }
            }
            y += Lab.Bosses.Length * line + 14f * s;

            Write(new Rect(x, y, w, 20f * s), "Damage by attack, " + Lab.Bosses[row] + " (all three levels)", bold, Gold);
            y += 24f * s;
            var damage = new float[MoveDef.Count];
            var used = new int[MoveDef.Count];
            float most = 1f;
            for (int c = 0; c < 3; c++) for (int m = 1; m < MoveDef.Count; m++) { damage[m] += lab.Table[row, c].Damage[m]; used[m] += lab.Table[row, c].Used[m]; }
            for (int m = 1; m < MoveDef.Count; m++) most = Mathf.Max(most, damage[m]);
            float half = w * 0.55f;
            for (int m = 1; m < MoveDef.Count; m++)
            {
                float ly = y + (m - 1) * 21f * s;
                Write(new Rect(x, ly, 130f * s, 19f * s), MoveDef.All[m].Name, text, Color.white);
                WardenDemo.Fill(new Rect(x + 135f * s, ly + 4f * s, (half - 240f * s) * damage[m] / most, 11f * s), Inks[m]);
                Write(new Rect(x + half - 95f * s, ly, 90f * s, 19f * s), F(damage[m], "0"), text, Soft);
                Write(new Rect(x + half - 20f * s, ly, 110f * s, 19f * s), used[m] + " used", small, Soft);
            }
            var a = lab.Table[row, 1];
            var notes = new[]
            {
                "Novice, Regular and Expert differ in reaction time and mistakes.",
                "Habit: always rolls left and early. Blows that land: share of",
                "  the attacks used on it that hurt. Learning should raise it.",
                "Guard: parries with a 250 ms reaction and never strikes. Any hit",
                "  on it could not be avoided.",
                "Variety: entropy of the attacks used against the Regular hero.",
                "With director: it aims at 50 % wins for every level.",
                "",
                "This row, Regular: " + F(a.Seconds, "0") + " s a fight, " + F(a.DamagePerMinute, "0") + " damage a minute,",
                "  " + F(a.UnfairShare * 100f, "0.0") + " % of its hits with no time to answer, tempo " + F(a.MeanTempo, "0.00")
            };
            for (int i = 0; i < notes.Length; i++) Write(new Rect(x + half + 110f * s, y + i * 19f * s, w - half - 110f * s, 18f * s), notes[i], small, Soft);
        }
    }
}
