// Miguel Rodríguez Gallego
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.Minimax
{
    /// <summary>
    ///     Connect Four between humans and search algorithms. Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>each side can be a human (click a column) or an AI: Random, Minimax, Negamax α-β, Aspiration or the
    ///               Engine (iterative deepening on a time budget, transposition table, move ordering, opening book)</item>
    ///         <item>the panel compares what every decision costs (positions visited and time) and keeps the score</item>
    ///         <item>with the AI debug view (G), the last decision of the AI is shown above the board</item>
    ///     </list>
    /// </summary>
    public class ConnectFourDemo : MonoBehaviour, IAIDebugLabel
    {
        [SerializeField] int seed = 1;

        const float DropSpeed = 14f; // cells per second
        const float PieceRadius = 0.4f;

        ConnectFourMatch match;
        readonly PlayerKind[] kinds = { PlayerKind.Human, PlayerKind.Negamax };
        readonly ConnectFourAI[] ais = new ConnectFourAI[2];
        readonly int[] wins = new int[3]; // [0] draws, [1] player 1, [2] player 2

        float moveDelay = 0.4f;
        bool autoRestart = true;
        float waitTimer;
        float restartTimer;

        // falling piece
        bool dropping;
        int dropColumn, dropRow;
        float dropY;

        int hoverColumn = -1;
        string lastMessage = "";

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, selectedStyle, cellStyle;
        float stylesScale = -1f;

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        // GL colours are in the project's colour space: these sRGB colours are converted in Start
        static Color BoardColor = new Color32(36, 70, 150, 255);
        static Color HoleColor = new Color32(17, 19, 27, 255);
        static readonly Color[] PlayerColorsSrgb = { Color.clear, new Color32(250, 200, 40, 255), new Color32(230, 70, 60, 255) };
        static Color[] PlayerColors = (Color[])PlayerColorsSrgb.Clone();
        static readonly string[] PlayerNames = { "", "Yellow", "Red" };

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                BoardColor = ((Color)new Color32(36, 70, 150, 255)).linear;
                HoleColor = ((Color)new Color32(17, 19, 27, 255)).linear;
                for (int i = 1; i < PlayerColors.Length; i++) PlayerColors[i] = PlayerColorsSrgb[i].linear;
            }
            for (int i = 0; i < 2; i++) ais[i] = new ConnectFourAI(kinds[i], DefaultDepth(kinds[i]), seed + i);
            NewGame();
        }

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        static int DefaultDepth(PlayerKind kind) => kind == PlayerKind.Minimax ? 4 : 6;
        static int MaxDepth(PlayerKind kind) => kind == PlayerKind.Minimax ? 6 : 9;

        void NewGame()
        {
            match = new ConnectFourMatch();
            foreach (var ai in ais) ai?.Engine.Clear(); // a new game starts with an empty transposition table
            dropping = false;
            waitTimer = moveDelay;
            restartTimer = 0f;
            lastMessage = "";
        }

        void SetKind(int side, PlayerKind kind)
        {
            if (kinds[side] == kind) return;
            kinds[side] = kind;
            ais[side].Kind = kind;
            ais[side].Depth = DefaultDepth(kind);
            ResetScore();
        }

        void ResetScore()
        {
            System.Array.Clear(wins, 0, wins.Length);
            foreach (var ai in ais) ai.ResetStats();
        }

        bool IsHuman(int player) => kinds[player - 1] == PlayerKind.Human;

        // ---------------------------------------------------------------- game loop

        void Update()
        {
            hoverColumn = -1;
            if (match == null) return;

            if (dropping)
            {
                dropY -= DropSpeed * Time.deltaTime;
                if (dropY <= -dropRow)
                {
                    dropping = false;
                    OnPieceLanded();
                }
                return;
            }

            if (match.State != MatchState.Playing)
            {
                if (autoRestart && !IsHuman(1) && !IsHuman(2))
                {
                    restartTimer += Time.deltaTime;
                    if (restartTimer > 2.5f) NewGame();
                }
                return;
            }

            int player = match.CurrentPlayer;
            if (IsHuman(player))
            {
                hoverColumn = MouseColumn();
                if (hoverColumn >= 0 && Input.GetMouseButtonDown(0) && !panelRect.Contains(GuiMouse()) && match.CanPlay(hoverColumn))
                    StartDrop(hoverColumn);
                return;
            }

            waitTimer -= Time.deltaTime;
            if (waitTimer > 0f) return;
            int column = ais[player - 1].ChooseMove(match.Board, player);
            if (match.CanPlay(column)) StartDrop(column);
        }

        void StartDrop(int column)
        {
            dropColumn = column;
            dropRow = match.Play(column);
            dropY = 1f;
            dropping = true;
        }

        void OnPieceLanded()
        {
            waitTimer = moveDelay;
            if (match.State == MatchState.Won)
            {
                wins[match.Winner]++;
                lastMessage = $"{PlayerNames[match.Winner]} ({Describe(match.Winner)}) wins";
            }
            else if (match.State == MatchState.Draw)
            {
                wins[0]++;
                lastMessage = "Draw";
            }
        }

        string Describe(int player) => IsHuman(player) ? "Human" : $"{ConnectFourAI.NameOf(kinds[player - 1])}, depth {ais[player - 1].Depth}";

        int MouseColumn()
        {
            if (cam == null) return -1;
            Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
            int column = Mathf.RoundToInt(world.x);
            bool inside = column >= 0 && column < match.Columns && world.y < 1.5f && world.y > -match.Rows + 0.5f;
            return inside ? column : -1;
        }

        static Vector2 GuiMouse() => new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null || match == null) return;
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;

            // board from x -0.5 to columns - 0.5 and from y 0.5 to -rows + 0.5, plus a row on top for the falling piece
            var bounds = Rect.MinMaxRect(-0.5f, -match.Rows + 0.5f, match.Columns - 0.5f, 1.5f);
            const float margin = 1.2f;
            float byHeight = (bounds.height + margin) * 0.5f;
            float byWidth = (bounds.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3(bounds.center.x - (areaCentre - 0.5f) * visibleWidth, bounds.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 420f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (match == null || Camera.current != cam || !EnsureMaterial()) return;
            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.TRIANGLES);

            // piece waiting above the column under the mouse
            if (hoverColumn >= 0 && match.CanPlay(hoverColumn) && !dropping)
            {
                Color ghost = PlayerColors[match.CurrentPlayer];
                ghost.a = 0.5f;
                Disc(new Vector2(hoverColumn, 1f), PieceRadius, ghost);
            }
            Quad(new Vector2(-0.5f, 0.5f), new Vector2(match.Columns - 0.5f, -match.Rows + 0.5f), BoardColor);

            for (int column = 0; column < match.Columns; column++)
            {
                for (int row = 0; row < match.Rows; row++)
                {
                    int cell = match.Board[column, row];
                    bool falling = dropping && column == dropColumn && row == dropRow;
                    var centre = new Vector2(column, -row);
                    Disc(centre, PieceRadius + 0.03f, HoleColor);
                    if (cell != 0 && !falling) Disc(centre, PieceRadius, PlayerColors[cell]);
                }
            }

            // falling piece, drawn over the board so it can be seen all the way down
            if (dropping) Disc(new Vector2(dropColumn, dropY), PieceRadius, PlayerColors[match.Board[dropColumn, dropRow]]);

            if (!dropping && match.State == MatchState.Won)
            {
                foreach (var (column, row) in match.WinningLine)
                    Disc(new Vector2(column, -row), PieceRadius * 0.35f, Color.white);
            }
            GL.End();

            if (!dropping && match.State == MatchState.Won && match.WinningLine.Count > 1)
            {
                GL.Begin(GL.LINES);
                GL.Color(Color.white);
                var first = match.WinningLine[0];
                var last = match.WinningLine[match.WinningLine.Count - 1];
                GL.Vertex(new Vector3(first.column, -first.row));
                GL.Vertex(new Vector3(last.column, -last.row));
                GL.End();
            }

            GL.PopMatrix();
        }

        static void Disc(Vector2 centre, float radius, Color color)
        {
            const int segments = 28;
            GL.Color(color);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                GL.Vertex(centre);
                GL.Vertex(centre + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius);
                GL.Vertex(centre + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius);
            }
        }

        static void Quad(Vector2 topLeft, Vector2 bottomRight, Color color)
        {
            GL.Color(color);
            Vector2 topRight = new Vector2(bottomRight.x, topLeft.y), bottomLeft = new Vector2(topLeft.x, bottomRight.y);
            GL.Vertex(topLeft); GL.Vertex(topRight); GL.Vertex(bottomRight);
            GL.Vertex(topLeft); GL.Vertex(bottomRight); GL.Vertex(bottomLeft);
        }

        bool EnsureMaterial()
        {
            if (lineMaterial == null) lineMaterial = GLMaterial.Get();
            return lineMaterial != null;
        }

        // ---------------------------------------------------------------- AI debug label

        public Vector3 LabelPosition => match != null ? new Vector3((match.Columns - 1) * 0.5f, 1.2f, 0f) : Vector3.zero;

        public string DebugLabel
        {
            get
            {
                if (match == null) return null;
                // the AI that moved last
                int player = match.Moves.Count % 2 == 1 ? 1 : 2;
                if (IsHuman(player)) return null;
                var ai = ais[player - 1];
                if (ai.Decisions == 0 || ai.LastSearch.Nodes == 0) return null;
                string research = ai.LastSearch.ReSearched ? " (re-searched)" : "";
                int depth = ai.Kind == PlayerKind.Engine ? ai.Engine.ReachedDepth : ai.Depth;
                return $"{PlayerNames[player]} · {ConnectFourAI.NameOf(ai.Kind)} depth {depth}: column {ai.LastSearch.Column + 1}, " +
                       $"score {ai.LastSearch.Score}, {ai.LastSearch.Nodes:N0} positions{research}, {ai.LastMilliseconds:F0} ms";
            }
        }

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (match == null) return;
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

            GUILayout.Label("Connect Four", titleStyle);
            GUILayout.Label("Every AI searches the same game tree with the same evaluation. They differ in how much of the tree " +
                            "they visit to reach a decision: compare the positions and the time of each one.", smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label(StatusText(), labelStyle);
            GUILayout.Space(6 * scale);

            for (int side = 0; side < 2; side++) PlayerControls(side, scale);

            for (int side = 0; side < 2; side++)
                if (kinds[side] == PlayerKind.Engine) EnginePanel(side, scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label("COST OF EACH DECISION (AVERAGE)", headerStyle);
            StatsTable();

            GUILayout.Space(6 * scale);
            GUILayout.Label("GAME", headerStyle);
            GUILayout.Label($"Pause before an AI move  {moveDelay:F1} s", labelStyle);
            moveDelay = GUILayout.HorizontalSlider(moveDelay, 0f, 2f);
            autoRestart = GUILayout.Toggle(autoRestart, " New game after each AI vs AI game");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New game", buttonStyle)) NewGame();
            if (GUILayout.Button("Reset score", buttonStyle)) ResetScore();
            GUILayout.EndHorizontal();
            GUILayout.Label("A human plays by clicking a column. Deeper searches play better but take longer: " +
                            "Minimax is limited to depth 6, the pruning searches go up to 9. The engine gets a time " +
                            "budget instead and goes as deep as it can; switch its techniques off to see what each one saves.", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        string StatusText()
        {
            if (match.State != MatchState.Playing && !dropping) return lastMessage;
            int player = match.CurrentPlayer;
            string who = IsHuman(player) ? "click a column" : "thinking...";
            return $"Turn {match.Moves.Count + 1}: {PlayerNames[player]} ({who})";
        }

        void PlayerControls(int side, float scale)
        {
            int player = side + 1;
            var header = new GUIStyle(headerStyle) { normal = { textColor = PlayerColorsSrgb[player] } };
            GUILayout.Label($"{PlayerNames[player].ToUpperInvariant()} · PLAYER {player}{(player == 1 ? " (starts)" : "")}", header);

            var all = (PlayerKind[])System.Enum.GetValues(typeof(PlayerKind));
            for (int start = 0; start < all.Length; start += 3)
            {
                GUILayout.BeginHorizontal();
                for (int i = start; i < Mathf.Min(start + 3, all.Length); i++)
                {
                    var kind = all[i];
                    string name = kind == PlayerKind.Negamax ? "Negamax α-β" : kind.ToString();
                    if (GUILayout.Button(name, kinds[side] == kind ? selectedStyle : buttonStyle)) SetKind(side, kind);
                }
                GUILayout.EndHorizontal();
            }

            var ai = ais[side];
            if (kinds[side] == PlayerKind.Engine)
            {
                var engine = ai.Engine;
                GUILayout.Label($"Time per move  {engine.TimeBudgetMs} ms", labelStyle);
                float log = GUILayout.HorizontalSlider(Mathf.Log10(engine.TimeBudgetMs), 1.3f, 3.5f);
                int budget = Mathf.RoundToInt(Mathf.Pow(10f, log) / 10f) * 10;
                if (budget != engine.TimeBudgetMs) { engine.TimeBudgetMs = Mathf.Max(20, budget); ResetScore(); }
                GUILayout.BeginHorizontal();
                bool table = GUILayout.Toggle(engine.UseTable, " Table");
                bool ordering = GUILayout.Toggle(engine.UseOrdering, " Ordering");
                bool book = GUILayout.Toggle(engine.UseBook, " Book");
                GUILayout.EndHorizontal();
                if (table != engine.UseTable || ordering != engine.UseOrdering || book != engine.UseBook)
                {
                    engine.UseTable = table;
                    engine.UseOrdering = ordering;
                    engine.UseBook = book;
                    engine.Clear();
                    ResetScore();
                }
            }
            else if (kinds[side] >= PlayerKind.Minimax)
            {
                GUILayout.Label($"Search depth  {ai.Depth} moves", labelStyle);
                int depth = Mathf.RoundToInt(GUILayout.HorizontalSlider(ai.Depth, 1, MaxDepth(kinds[side])));
                if (depth != ai.Depth) { ai.Depth = depth; ResetScore(); }
            }
            if (kinds[side] == PlayerKind.Aspiration)
            {
                GUILayout.Label($"Window  ±{ai.AspirationWindow} around the expected score", labelStyle);
                ai.AspirationWindow = Mathf.RoundToInt(GUILayout.HorizontalSlider(ai.AspirationWindow, 1, 200));
            }
            GUILayout.Space(4 * scale);
        }

        /// <summary> What the engine did on its last move: each iteration of the deepening, and how well it pruned </summary>
        void EnginePanel(int side, float scale)
        {
            var ai = ais[side];
            var engine = ai.Engine;
            int player = side + 1;
            GUILayout.Space(6 * scale);
            var header = new GUIStyle(headerStyle) { normal = { textColor = PlayerColorsSrgb[player] } };
            GUILayout.Label($"{PlayerNames[player].ToUpperInvariant()} ENGINE · LAST MOVE", header);

            if (ai.Decisions == 0)
            {
                GUILayout.Label("Hasn't moved yet.", smallStyle);
                return;
            }
            if (engine.FromBook)
            {
                GUILayout.Label($"Column {ai.LastSearch.Column + 1} from the opening book: no search needed.", labelStyle);
                return;
            }

            // One row per finished iteration: the decision settles as the search gets deeper
            GUILayout.BeginHorizontal();
            GUILayout.Label("Depth", smallStyle, GUILayout.Width(panelRect.width * 0.17f));
            GUILayout.Label("Column", smallStyle, GUILayout.Width(panelRect.width * 0.19f));
            GUILayout.Label("Score", smallStyle, GUILayout.Width(panelRect.width * 0.22f));
            GUILayout.Label("Positions", smallStyle);
            GUILayout.EndHorizontal();
            var iterations = engine.Iterations;
            int first = Mathf.Max(0, iterations.Count - 6);
            for (int i = first; i < iterations.Count; i++)
            {
                var it = iterations[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(it.Depth.ToString(), cellStyle, GUILayout.Width(panelRect.width * 0.17f));
                GUILayout.Label((it.Column + 1).ToString(), cellStyle, GUILayout.Width(panelRect.width * 0.19f));
                GUILayout.Label(ScoreText(it.Score), cellStyle, GUILayout.Width(panelRect.width * 0.22f));
                GUILayout.Label($"{it.Nodes:N0}", cellStyle);
                GUILayout.EndHorizontal();
            }

            string end = engine.Solved ? "stopped: the result is forced"
                : engine.TimedOut ? $"out of time during depth {engine.ReachedDepth + 1}" : "searched the whole game";
            GUILayout.Label($"Reached depth {engine.ReachedDepth} in {ai.LastMilliseconds:F0} ms ({end}).", smallStyle);
            GUILayout.Label($"Table hits {engine.TableHits:N0}   ·   cut-offs by the first move tried {engine.FirstMoveCutOffRate:P0}", smallStyle);
        }

        /// <summary> Heuristic scores as numbers, forced results as "wins in N" / "loses in N" (moves of both sides) </summary>
        static string ScoreText(int score)
        {
            int toEnd = BoardEvaluator.WinScore - Mathf.Abs(score);
            if (toEnd < 1000) return score > 0 ? $"wins in {toEnd}" : $"loses in {toEnd}";
            return score.ToString();
        }

        void StatsTable()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("", cellStyle, GUILayout.Width(panelRect.width * 0.3f));
            GUILayout.Label("Positions", smallStyle, GUILayout.Width(panelRect.width * 0.22f));
            GUILayout.Label("Time", smallStyle, GUILayout.Width(panelRect.width * 0.18f));
            GUILayout.Label("Wins", smallStyle);
            GUILayout.EndHorizontal();

            for (int side = 0; side < 2; side++)
            {
                int player = side + 1;
                var ai = ais[side];
                bool searches = kinds[side] >= PlayerKind.Minimax && ai.Decisions > 0;
                GUILayout.BeginHorizontal();
                GUILayout.Label(PlayerNames[player], cellStyle, GUILayout.Width(panelRect.width * 0.3f));
                GUILayout.Label(searches ? $"{ai.TotalNodes / ai.Decisions:N0}" : "-", cellStyle, GUILayout.Width(panelRect.width * 0.22f));
                GUILayout.Label(searches ? $"{ai.TotalMilliseconds / ai.Decisions:F1} ms" : "-", cellStyle, GUILayout.Width(panelRect.width * 0.18f));
                GUILayout.Label(wins[player].ToString(), cellStyle);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label($"Draws: {wins[0]}" + (ais[0].ReSearches + ais[1].ReSearches > 0
                ? $"   ·   Aspiration re-searches: {ais[0].ReSearches + ais[1].ReSearches}" : ""), smallStyle);
        }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;

            int pad = Mathf.RoundToInt(16 * scale);
            panelStyle = CookbookSkin.PanelStyle(scale, pad);
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            cellStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            cellStyle.wordWrap = false;
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(13, scale), fontStyle = FontStyle.Bold, wordWrap = false };
            selectedStyle = new GUIStyle(buttonStyle) { normal = buttonStyle.onNormal, hover = buttonStyle.onHover, active = buttonStyle.onActive };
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
