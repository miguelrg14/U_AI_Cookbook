// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.MonteCarloTreeSearch
{
    /// <summary>
    ///     Hex played by finishing the game at random thousands of times. The board shows where the search is looking and what
    ///     it expects, and the strip below shows its tree: each block is a move, as wide as the games spent on it.
    /// </summary>
    public class HexDemo : MonoBehaviour, IAIDebugLabel
    {
        const int You = 3;
        static readonly string[] PlayerNames = { "Random", "UCT", "RAVE", "You" };
        static readonly string[] MethodTexts =
        {
            "The same number of random games for each move, and no tree. It plays the move that won most.",
            "A tree that grows towards what is winning, with some curiosity for moves tried little.",
            "UCT that also learns from every cell held at the end of a random game, as if it had been played first.",
        };
        static readonly int[] Sizes = { 7, 9, 11, 13 };
        static readonly string[] SizeNames = { "7", "9", "11", "13" };

        static readonly Color Red = new Color(0.93f, 0.33f, 0.3f), Blue = new Color(0.27f, 0.55f, 0.95f), Gold = new Color(1f, 0.82f, 0.35f);
        static readonly Color Wood = new Color(0.16f, 0.18f, 0.24f), WoodLight = new Color(0.2f, 0.225f, 0.3f);
        const float RowHeight = 0.8660254f, HexRadius = 0.57735027f;
        const int StripRows = 6;

        readonly int[] players = { 1, 2 }; // red and blue
        readonly TreeSearch[] minds = new TreeSearch[2];
        readonly List<float> chances = new List<float>(); // of red, after each move
        readonly int[] wins = new int[2];
        HexBoard board;
        List<int> chain = new List<int>();
        int sizeChoice = 2, seed = 1, hover = -1;
        float gamesPerMove = 10000f, pause = 0.5f, sinceMove, sinceEnd, gamesPerSecond, budget = 8f;
        bool showThinking = true, showOwners, showExpected = true, paused;
        int lastPlayed;

        Camera cam;
        Material material;
        Rect panelRect;
        Vector2 scroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, cellStyle, blockStyle;
        float stylesScale = -1f;

        struct Tag { public Vector2 At; public string Text; public Color Color; }
        readonly List<Tag> tags = new List<Tag>(), blockTags = new List<Tag>();
        readonly List<int> expected = new List<int>();

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 28, 255);
            }
            NewGame();
        }

        void NewGame()
        {
            board = new HexBoard(Sizes[sizeChoice]);
            chances.Clear(); chain.Clear();
            seed++;
            for (int side = 0; side < 2; side++) MakeMind(side);
            sinceMove = sinceEnd = 0f;
            // Moving first is a big advantage, so between two programs the first move is drawn
            if (players[0] != You && players[1] != You) Play(new System.Random(seed).Next(board.Cells));
        }

        void MakeMind(int side)
        {
            var method = players[side] == You ? Method.Rave : (Method)players[side];
            minds[side] = new TreeSearch(board, method, seed * 2 + side, Application.isMobilePlatform ? 250000 : 500000);
        }

        int TurnIndex => board.Turn == Side.Red ? 0 : 1;
        bool Over => chain.Count > 0;
        /// <summary> Whoever is thinking now: the side to move, or the adviser of a person </summary>
        TreeSearch Mind => minds[TurnIndex];
        bool Thinking => !Over && (players[TurnIndex] != You || showThinking || showExpected || showOwners);

        // ---------------------------------------------------------------- game

        void Update()
        {
            HandleInput();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            sinceMove += dt;
            if (Over)
            {
                sinceEnd += dt;
                if (sinceEnd > 6f && !paused && players[0] != You && players[1] != You) NewGame();
                return;
            }
            if (paused) return;
            bool person = players[TurnIndex] == You;
            // A person gets better advice the longer they think
            int wanted = person ? 200000 : (int)gamesPerMove;
            var mind = Mind;
            if (Thinking && mind.Played < wanted)
            {
                var watch = Stopwatch.StartNew();
                int before = mind.Played;
                while (mind.Played < wanted && watch.Elapsed.TotalMilliseconds < budget) mind.Search(Mathf.Min(20, wanted - mind.Played));
                float speed = (mind.Played - before) / Mathf.Max(1e-5f, (float)watch.Elapsed.TotalSeconds);
                gamesPerSecond = gamesPerSecond == 0f ? speed : Mathf.Lerp(gamesPerSecond, speed, 0.05f);
            }
            if (!person && mind.Played >= wanted && sinceMove > pause) Play(mind.Move(mind.Best()));
        }

        void Play(int cell)
        {
            if (Mind.Played > 0) chances.Add(RedChance(Mind));
            else chances.Add(chances.Count == 0 ? 0.5f : chances[chances.Count - 1]);
            board.Play(cell);
            foreach (var mind in minds) mind.Follow(cell);
            sinceMove = 0f;
            chain = board.WinningChain();
            if (Over) { wins[board.Winner() == Side.Red ? 0 : 1]++; sinceEnd = 0f; }
        }

        void Undo()
        {
            // With a person playing against a program, back to the person's turn
            int times = (players[0] == You) != (players[1] == You) && board.Moves.Count > 1 && !Over ? 2 : 1;
            for (int i = 0; i < times && board.Moves.Count > 0; i++) { board.Undo(); chances.RemoveAt(chances.Count - 1); }
            if (Over) { chain.Clear(); wins[board.Turn == Side.Red ? 0 : 1]--; }
            foreach (var mind in minds) mind.Clear();
            sinceMove = 0f;
        }

        /// <summary> How likely Red is to win, by the results of the tree </summary>
        float RedChance(TreeSearch mind)
        {
            int best = mind.Best();
            float mine = best < 0 ? 0.5f : mind.Rate(best);
            return board.Turn == Side.Red ? mine : 1f - mine;
        }

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.R)) NewGame();
            if (Input.GetKeyDown(KeyCode.U)) Undo();
            if (Input.GetKeyDown(KeyCode.P)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.T)) showThinking = !showThinking;
            if (Input.GetKeyDown(KeyCode.V)) showOwners = !showOwners;
            if (Input.GetKeyDown(KeyCode.E)) showExpected = !showExpected;
            hover = -1;
            if (cam == null || Over) return;
            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (panelRect.Contains(mouse) || mouse.x < HelpSpace.Right || mouse.y > Screen.height - 50f * OverlayScale.Current) return;
            hover = CellAt(cam.ScreenToWorldPoint(Input.mousePosition));
            if (hover < 0 || !Input.GetMouseButtonDown(0)) return;
            // Playing on the board is enough to take over the side to move
            if (players[TurnIndex] != You) { players[TurnIndex] = You; MakeMind(TurnIndex); }
            paused = false;
            Play(hover);
            hover = -1;
#endif
        }

        Vector2 Centre(int cell) => Centre(cell % board.Size, cell / board.Size);
        Vector2 Centre(int column, int row)
        {
            float middle = (board.Size - 1) * 0.5f;
            return new Vector2(column - middle + (row - middle) * 0.5f, (middle - row) * RowHeight);
        }

        int CellAt(Vector2 point)
        {
            for (int i = 0; i < board.Cells; i++)
                if (board.Stones[i] == Side.None && (Centre(i) - point).sqrMagnitude < 0.25f) return i;
            return -1;
        }

        // ---------------------------------------------------------------- drawing

        float BoardHalfWidth => board.Size * 0.75f + 0.75f;
        float BoardHalfHeight => (board.Size - 1) * 0.5f * RowHeight + 1.1f;
        float StripHeight => BoardHalfHeight * 0.42f;

        void LateUpdate()
        {
            if (cam == null || board == null) return;
            float scale = OverlayScale.Current, panel = Mathf.Min(400f * scale, Screen.width * 0.5f);
            float left = HelpSpace.Right > 0f && Screen.width - panel - HelpSpace.Right > 560f * scale ? HelpSpace.Right : 0f;
            float right = Screen.width - panel, bottom = 58f * scale, top = 12f * scale;
            float width = right - left, height = Screen.height - top - bottom;
            float needW = BoardHalfWidth * 2f + 0.6f, needH = BoardHalfHeight * 2f + StripHeight + 0.6f;
            float unit = Mathf.Max(1f, Mathf.Min(width / needW, height / needH)); // pixels per cell
            cam.orthographicSize = Screen.height * 0.5f / unit;
            // The middle of board and strip goes to the middle of the free part of the screen
            float x = (Screen.width * 0.5f - (left + right) * 0.5f) / unit, y = ((top + height * 0.5f) - Screen.height * 0.5f) / unit;
            cam.transform.SetPositionAndRotation(new Vector3(x, y - StripHeight * 0.5f - 0.15f, -10f), Quaternion.identity);
        }

        void OnRenderObject()
        {
            if (board == null || Camera.current != cam) return;
            if (material == null) material = GLMaterial.Get();
            if (material == null) return;
            tags.Clear(); blockTags.Clear();
            material.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.QUADS);
            DrawBoard();
            DrawStones();
            if (!Over && Thinking) { if (showExpected) DrawExpected(); if (showThinking) DrawThinking(); }
            if (hover >= 0) Disc(Centre(hover), 0.38f, Fade(board.Turn == Side.Red ? Red : Blue, 0.45f));
            DrawTree();
            GL.End();
            GL.PopMatrix();
        }

        void DrawBoard()
        {
            int n = board.Size;
            // The edges to join: hexagons of each colour peeping out from under the board
            for (int i = 0; i < n; i++)
            {
                Hex(Centre(-1, i) + Vector2.right * 0.42f, HexRadius * 1.02f, Red);
                Hex(Centre(n, i) + Vector2.left * 0.42f, HexRadius * 1.02f, Red);
                Hex(Centre(i, -1) + new Vector2(0.21f, -0.36f), HexRadius * 1.02f, Blue);
                Hex(Centre(i, n) + new Vector2(-0.21f, 0.36f), HexRadius * 1.02f, Blue);
            }
            var mind = Mind;
            for (int i = 0; i < board.Cells; i++)
            {
                Vector2 at = Centre(i);
                Hex(at, HexRadius * 1.03f, new Color(0.07f, 0.08f, 0.11f));
                Color c = (i % n + i / n * 2) % 3 == 0 ? WoodLight : Wood;
                if (showOwners && mind.OwnedGames > 0 && !Over)
                {
                    float red = mind.OwnedByRed[i] / (float)mind.OwnedGames * 2f - 1f;
                    c = Color.Lerp(c, red > 0f ? Red : Blue, Mathf.Clamp01(Mathf.Abs(red) * 1.6f) * 0.75f);
                }
                Hex(at, HexRadius * 0.95f, c);
            }
        }

        void DrawStones()
        {
            for (int i = 0; i < board.Cells; i++)
            {
                if (board.Stones[i] == Side.None) continue;
                bool last = i == board.Last;
                float grow = last ? 1f + 0.35f * Mathf.Clamp01(1f - sinceMove * 6f) : 1f;
                Stone(Centre(i), 0.41f * grow, board.Stones[i] == Side.Red ? Red : Blue);
                if (last && !Over) Disc(Centre(i), 0.09f, Color.white);
            }
            if (!Over) return;
            // The chain that wins lights up from one edge to the other
            int lit = Mathf.Min(chain.Count, (int)(sinceEnd * 14f));
            for (int i = 0; i < lit; i++)
            {
                if (i > 0) Line(Centre(chain[i - 1]), Centre(chain[i]), 0.07f, Color.white);
                Disc(Centre(chain[i]), 0.13f, Color.white);
            }
        }

        /// <summary> A dot in each cell: the bigger, the more games; the more golden, the more of them won </summary>
        void DrawThinking()
        {
            var mind = Mind;
            int best = mind.Best();
            if (best < 0 || mind.Visits(best) == 0) return;
            float most = 0f;
            for (int i = mind.First(0), to = i + mind.Children(0); i < to; i++) most = Mathf.Max(most, mind.Visits(i));
            for (int i = mind.First(0), to = i + mind.Children(0); i < to; i++)
            {
                float share = mind.Visits(i) / most;
                if (share < 0.004f) continue;
                Vector2 at = Centre(mind.Move(i));
                bool isBest = i == best;
                float good = Mathf.Clamp01((mind.Rate(i) - mind.Rate(best)) * 5f + 1f);
                if (!(showExpected && isBest))
                    Disc(at, 0.06f + 0.3f * Mathf.Sqrt(share), Fade(Color.Lerp(new Color(0.55f, 0.35f, 0.6f), Gold, good), 0.8f));
                else Ring(at, 0.45f, 0.06f, Gold);
                if (share > 0.35f || isBest)
                    tags.Add(new Tag { At = at, Text = AIDebugView.Enabled ? Short(mind.Visits(i)) : $"{mind.Rate(i) * 100f:F0}", Color = isBest && showExpected ? Color.white : new Color(0.12f, 0.08f, 0.02f) });
            }
        }

        /// <summary> The game it expects from here: always the most visited child, while there are enough games behind </summary>
        void DrawExpected()
        {
            var mind = Mind;
            expected.Clear();
            for (int node = mind.Best(); node >= 0 && mind.Visits(node) >= 30 && expected.Count < 8; node = mind.Best(node)) expected.Add(mind.Move(node));
            Side side = board.Turn;
            for (int i = 0; i < expected.Count; i++)
            {
                Vector2 at = Centre(expected[i]);
                Disc(at, 0.38f, Fade(side == Side.Red ? Red : Blue, 0.62f - i * 0.05f));
                if (i > 0 || !showThinking) tags.Add(new Tag { At = at, Text = (i + 1).ToString(), Color = Color.white });
                side = HexBoard.Other(side);
            }
        }

        // The tree as blocks: each row is one move deeper, and what is under a block are the replies to it

        void DrawTree()
        {
            float width = BoardHalfWidth * 2f - 0.3f, left = -width * 0.5f, row = StripHeight / StripRows, top = -BoardHalfHeight - 0.15f;
            var mind = Mind;
            Box(left, top - StripHeight, width, StripHeight, new Color(0.09f, 0.1f, 0.145f));
            float red = Over ? (board.Winner() == Side.Red ? 1f : 0f) : mind.Played > 0 ? RedChance(mind) : chances.Count > 0 ? chances[chances.Count - 1] : 0.5f;
            Box(left, top - row * 0.92f, width * red, row * 0.86f, Red * 0.85f);
            Box(left + width * red, top - row * 0.92f, width * (1f - red), row * 0.86f, Blue * 0.85f);
            blockTags.Add(new Tag { At = new Vector2(left + 0.9f, top - row * 0.5f), Text = $"{red * 100f:F0} %", Color = Color.white });
            blockTags.Add(new Tag { At = new Vector2(left + width - 0.9f, top - row * 0.5f), Text = $"{(1f - red) * 100f:F0} %", Color = Color.white });
            if (!Over && mind.Played > 0) DrawReplies(mind, 0, left, width, top - row, row, 1, board.Turn);
        }

        void DrawReplies(TreeSearch mind, int node, float left, float width, float top, float row, int depth, Side side)
        {
            float total = 0f, x = left;
            int from = mind.First(node), to = from + mind.Children(node);
            for (int i = from; i < to; i++) total += mind.Visits(i);
            if (total <= 0f) return;
            for (int i = from; i < to; i++)
            {
                float w = width * mind.Visits(i) / total;
                if (w < 0.012f) { x += w; continue; }
                float rate = side == Side.Red ? mind.Rate(i) : 1f - mind.Rate(i); // of red
                Color c = Color.Lerp(Blue, Red, Mathf.Clamp01((rate - 0.5f) * 2.2f + 0.5f));
                c = Color.Lerp(c, new Color(0.13f, 0.14f, 0.2f), 0.25f + depth * 0.05f);
                float gap = Mathf.Min(0.02f, w * 0.15f);
                Box(x + gap, top - row * 0.94f, w - gap * 2f, row * 0.88f, c);
                if (w > 0.75f) blockTags.Add(new Tag { At = new Vector2(x + w * 0.5f, top - row * 0.5f), Text = board.Name(mind.Move(i)), Color = Color.white });
                if (depth < StripRows - 1 && mind.Children(i) > 0) DrawReplies(mind, i, x, w, top - row, row, depth + 1, HexBoard.Other(side));
                x += w;
            }
        }

        static Color Fade(Color c, float alpha) { c.a = alpha; return c; }

        static void Four(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            GL.Color(color.linear); // the shader takes colours in linear space
            GL.Vertex(a); GL.Vertex(b); GL.Vertex(c); GL.Vertex(d);
        }

        static void Box(float x, float y, float w, float h, Color c) => Four(new Vector2(x, y), new Vector2(x, y + h), new Vector2(x + w, y + h), new Vector2(x + w, y), c);

        static void Line(Vector2 a, Vector2 b, float half, Color c)
        {
            Vector2 side = new Vector2(a.y - b.y, b.x - a.x).normalized * half;
            Four(a - side, a + side, b + side, b - side, c);
        }

        static Vector2 Around(Vector2 at, float radius, float turns)
        {
            float a = turns * Mathf.PI * 2f;
            return at + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius;
        }

        static void Hex(Vector2 at, float radius, Color c)
        {
            Four(Around(at, radius, 0f), Around(at, radius, 1f / 6f), Around(at, radius, 2f / 6f), Around(at, radius, 0.5f), c);
            Four(Around(at, radius, 0.5f), Around(at, radius, 4f / 6f), Around(at, radius, 5f / 6f), Around(at, radius, 0f), c);
        }

        static void Disc(Vector2 at, float radius, Color c)
        {
            const int sides = 28;
            for (int i = 0; i < sides; i += 2)
                Four(at, Around(at, radius, i / (float)sides), Around(at, radius, (i + 1f) / sides), Around(at, radius, (i + 2f) / sides), c);
        }

        static void Ring(Vector2 at, float radius, float width, Color c)
        {
            const int sides = 32;
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides, b = (i + 1f) / sides;
                Four(Around(at, radius - width, a), Around(at, radius, a), Around(at, radius, b), Around(at, radius - width, b), c);
            }
        }

        static void Stone(Vector2 at, float radius, Color c)
        {
            Disc(at + new Vector2(0.04f, -0.06f), radius * 1.05f, new Color(0f, 0f, 0f, 0.35f));
            Disc(at, radius, Fade(c * 0.68f, 1f));
            Disc(at + new Vector2(-0.015f, 0.025f), radius * 0.9f, c);
            for (int i = 0; i < 4; i++) Disc(at + new Vector2(-0.09f, 0.12f) * (radius / 0.41f), radius * (0.6f - i * 0.13f), new Color(1f, 1f, 1f, 0.07f));
        }

        static string Short(int n) => n < 1000 ? n.ToString() : n < 100000 ? $"{n / 1000f:F1}k" : $"{n / 1000}k";

        public Vector3 LabelPosition => board == null ? Vector3.zero : new Vector3(0f, BoardHalfHeight - 0.2f, 0f);
        public string DebugLabel => board == null || Over ? null : $"{Mind.Method}: {Mind.Played:N0} games, {Mind.Count:N0} moves in the tree, {Mind.Deepest} deep";

        // ---------------------------------------------------------------- control panel

        void OnGUI()
        {
            if (board == null || cam == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);
            if (Event.current.type == EventType.Repaint) DrawTags(scale);

            float margin = 12f * scale, top = margin + 40f * scale;
            float width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            GUILayout.BeginArea(panelRect);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Monte Carlo tree search", titleStyle);
            GUILayout.Label("Hex: Red joins left and right, Blue joins top and bottom. Nobody has told these players how to play well: they finish the game at random again and again.", smallStyle);
            GUILayout.Space(4 * scale);

            GUILayout.Label(Over ? $"{(board.Winner() == Side.Red ? "RED" : "BLUE")} WINS IN {board.Moves.Count} MOVES" : $"{(board.Turn == Side.Red ? "RED" : "BLUE")} TO MOVE: {PlayerNames[players[TurnIndex]].ToUpper()}", headerStyle);
            var mind = Mind;
            GUILayout.Label($"{mind.Played:N0} games from here  ·  {gamesPerSecond:N0} / s", labelStyle);
            GUILayout.Label($"Tree: {mind.Count:N0} moves, {mind.Deepest} deep  ·  won: Red {wins[0]}, Blue {wins[1]}", smallStyle);
            DrawHistory(scale);

            ChoosePlayer(0, "RED", scale);
            ChoosePlayer(1, "BLUE", scale);

            GUILayout.Space(4 * scale);
            GUILayout.Label("THINKING", headerStyle);
            GUILayout.Label($"Random games per move  {gamesPerMove:N0}", labelStyle);
            gamesPerMove = Mathf.Round(Mathf.Pow(10f, GUILayout.HorizontalSlider(Mathf.Log10(gamesPerMove), 2f, 5f)));
            showThinking = GUILayout.Toggle(showThinking, " Where it looks, with wins in % (T)");
            showExpected = GUILayout.Toggle(showExpected, " The game it expects (E)");
            showOwners = GUILayout.Toggle(showOwners, " Who ends up with each cell (V)");

            GUILayout.Space(4 * scale);
            GUILayout.Label("CELLS PER SIDE (new game)", headerStyle);
            int size = GUILayout.SelectionGrid(sizeChoice, SizeNames, 4, buttonStyle);
            if (size != sizeChoice) { sizeChoice = size; NewGame(); }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New (R)", buttonStyle)) NewGame();
            if (GUILayout.Button("Undo (U)", buttonStyle)) Undo();
            if (GUILayout.Button(paused ? "Go on (P)" : "Pause (P)", buttonStyle)) paused = !paused;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void ChoosePlayer(int side, string name, float scale)
        {
            GUILayout.Space(4 * scale);
            GUILayout.Label(name, headerStyle);
            int picked = GUILayout.SelectionGrid(players[side], PlayerNames, 4, buttonStyle);
            if (picked != players[side]) { players[side] = picked; MakeMind(side); wins[0] = wins[1] = 0; sinceMove = 0f; }
            GUILayout.Label(players[side] == You ? "Click on a cell to play. The dots are advice; switch them off for a fair game." : MethodTexts[players[side]], smallStyle);
        }

        void DrawTags(float scale)
        {
            float unit = Screen.height * 0.5f / cam.orthographicSize; // pixels per cell
            cellStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(unit * 0.32f));
            blockStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(Mathf.Min(unit * 0.36f, 18f * scale)));
            foreach (var tag in tags) Write(tag, cellStyle);
            foreach (var tag in blockTags) Write(tag, blockStyle);
            GUI.color = Color.white;
        }

        void Write(Tag tag, GUIStyle style)
        {
            Vector3 p = cam.WorldToScreenPoint(tag.At);
            GUI.color = tag.Color;
            GUI.Label(new Rect(p.x - 60f, Screen.height - p.y - 30f, 120f, 60f), tag.Text, style);
        }

        void DrawHistory(float scale)
        {
            GUILayout.Label("Chances of Red after each move", smallStyle);
            Rect rect = GUILayoutUtility.GetRect(10f, 54f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            Fill(rect, new Color(0f, 0f, 0f, 0.35f));
            int bars = Mathf.Max(40, chances.Count);
            float w = rect.width / bars;
            for (int i = 0; i < chances.Count; i++)
            {
                float h = rect.height * chances[i];
                Fill(new Rect(rect.x + i * w, rect.y, Mathf.Max(1f, w - 1f), rect.height - h), Blue * 0.8f);
                Fill(new Rect(rect.x + i * w, rect.yMax - h, Mathf.Max(1f, w - 1f), h), Red * 0.85f);
            }
            Fill(new Rect(rect.x, rect.center.y, rect.width, 1f), new Color(1f, 1f, 1f, 0.5f));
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
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(12.5f, scale), fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset(2, 2, 5, 5) };
            cellStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, normal = { textColor = Color.white } };
            blockStyle = new GUIStyle(cellStyle);
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale), fontStyle = style, wordWrap = true, normal = { textColor = color }
        };
    }
}
