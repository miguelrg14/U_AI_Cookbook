// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.Chess
{
    public enum ChessPlayer { Human, Engine, Minimax, Greedy, Random }

    /// <summary>
    ///     Chess against the engine, engine against engine, or either against simpler players (plain minimax, greedy,
    ///     random) to see what each idea of the engine is worth. Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>a human moves by clicking a piece and then one of the marked squares</item>
    ///         <item>the engine thinks on a background thread (in WebGL, where there are no threads, on the main one)</item>
    ///         <item>the panel shows how the engine's decision changes depth after depth, the line it expects and how
    ///               much each technique saves: switch them off and compare the depth it reaches in the same time</item>
    ///     </list>
    /// </summary>
    public class ChessDemo : MonoBehaviour, IAIDebugLabel
    {
        [SerializeField] int seed = 1;

        Position position;
        readonly List<Move> moves = new List<Move>();
        readonly List<string> sanMoves = new List<string>();
        string openingName;
        GameResult result = GameResult.Playing;
        string resultText = "";

        readonly ChessPlayer[] players = { ChessPlayer.Human, ChessPlayer.Engine };
        readonly ChessEngine[] engines = new ChessEngine[2];
        readonly MinimaxPlayer[] minimaxPlayers = new MinimaxPlayer[2];
        readonly GreedyPlayer[] greedyPlayers = new GreedyPlayer[2];
        readonly RandomPlayer[] randomPlayers = new RandomPlayer[2];
        readonly EngineStats[] stats = { new EngineStats(), new EngineStats() };
        readonly int[] wins = new int[3]; // [0] draws, [1] white, [2] black

        // engine thinking
        Task<ChessSearchResult> search;
        int searchSide = -1;
        float waitTimer;
        /// <summary> Evaluation of the last engine search, from white's point of view </summary>
        int lastScoreWhite;
        bool hasScore;
        /// <summary> What the last engine search did, written out once when it finished </summary>
        SearchReport report;

        // human input
        int selected = -1;
        readonly List<Move> targets = new List<Move>();
        readonly List<Move> promotionChoices = new List<Move>();
        int hoverSquare = -1;

        // piece sliding to its square
        Move animatedMove = Move.None;
        float animation = 1f;
        const float AnimationTime = 0.18f;

        bool flipped;
        bool autoRestart = true;
        float moveDelay = 0.3f;
        float restartTimer;

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, selectedStyle, cellStyle, monoStyle, coordStyle;
        float stylesScale = -1f;

        class SearchReport
        {
            public int Side;
            /// <summary> "Engine", "Minimax"... </summary>
            public string Who;
            public bool FromBook;
            public string MoveSan;
            public readonly List<(int depth, string move, string score, long nodes)> Rows = new List<(int, string, string, long)>();
            public string Line;
            public string Summary;
            public string Efficiency;
        }

        class EngineStats
        {
            public int Decisions;
            public long Nodes;
            public double Milliseconds;
            public int DepthSum;
            public void Clear() { Decisions = 0; Nodes = 0; Milliseconds = 0; DepthSum = 0; }
        }

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly Color LightSquareSrgb = new Color32(226, 230, 236, 255);
        static readonly Color DarkSquareSrgb = new Color32(120, 144, 170, 255);
        static readonly Color FrameSrgb = new Color32(44, 50, 64, 255);
        static readonly Color LastMoveSrgb = new Color32(250, 210, 90, 110);
        static readonly Color SelectedSrgb = new Color32(110, 205, 165, 150);
        static readonly Color TargetSrgb = new Color32(30, 40, 55, 110);
        static readonly Color CheckSrgb = new Color32(235, 70, 60, 170);
        static readonly Color WhiteFillSrgb = new Color32(248, 245, 236, 255);
        static readonly Color WhiteOutlineSrgb = new Color32(24, 26, 32, 255);
        static readonly Color BlackFillSrgb = new Color32(40, 42, 52, 255);
        static readonly Color BlackOutlineSrgb = new Color32(210, 214, 222, 255);
        static readonly string[] SideNames = { "White", "Black" };

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            for (int i = 0; i < 2; i++)
            {
                engines[i] = new ChessEngine(seed + i);
                minimaxPlayers[i] = new MinimaxPlayer(seed + 10 + i) { NodeLimit = 3_000_000 };
                greedyPlayers[i] = new GreedyPlayer(seed + 20 + i);
                randomPlayers[i] = new RandomPlayer(seed + 30 + i);
            }
            NewGame();
        }

        void OnEnable() => AIDebugView.Register(this);

        void OnDisable()
        {
            AIDebugView.Unregister(this);
            StopSearch();
        }

        static int SideIndex(int colour) => colour == Piece.White ? 0 : 1;
        bool IsHuman(int colour) => players[SideIndex(colour)] == ChessPlayer.Human;

        /// <summary> The simple player of <paramref name="side"/>, or null when it is a human or the engine </summary>
        SimplePlayer Bot(int side) => players[side] switch
        {
            ChessPlayer.Minimax => minimaxPlayers[side],
            ChessPlayer.Greedy => greedyPlayers[side],
            ChessPlayer.Random => randomPlayers[side],
            _ => null,
        };

        // ---------------------------------------------------------------- game

        void NewGame()
        {
            StopSearch();
            position = new Position();
            moves.Clear();
            sanMoves.Clear();
            openingName = null;
            report = null;
            result = GameResult.Playing;
            resultText = "";
            hasScore = false;
            Deselect();
            animatedMove = Move.None;
            animation = 1f;
            waitTimer = 0.5f;
            restartTimer = 0f;
            foreach (var engine in engines) engine.Clear();
        }

        void Play(Move move)
        {
            moves.Add(move);
            sanMoves.Add(position.ToSan(move));
            string name = OpeningBook.NameOf(position, move);
            if (name != null) openingName = name;
            position.MakeMove(move);
            animatedMove = move;
            animation = 0f;
            waitTimer = moveDelay;
            Deselect();

            result = position.Result();
            if (result == GameResult.Playing) return;
            int winner = 0;
            switch (result)
            {
                case GameResult.Checkmate:
                    int winnerColour = -position.SideToMove;
                    winner = SideIndex(winnerColour) + 1;
                    resultText = $"Checkmate: {Piece.ColourName(winnerColour)} wins";
                    break;
                case GameResult.Stalemate: resultText = "Draw by stalemate"; break;
                case GameResult.FiftyMoves: resultText = "Draw: fifty moves without a capture or a pawn move"; break;
                case GameResult.Repetition: resultText = "Draw by threefold repetition"; break;
                case GameResult.InsufficientMaterial: resultText = "Draw: not enough material to mate"; break;
            }
            wins[winner]++;
        }

        /// <summary> Takes back moves until it is a human's turn again (or to the start) </summary>
        void TakeBack()
        {
            StopSearch();
            if (position.Ply == 0) return;
            do
            {
                position.UnmakeMove();
                moves.RemoveAt(moves.Count - 1);
                sanMoves.RemoveAt(sanMoves.Count - 1);
            } while (position.Ply > 0 && !IsHuman(position.SideToMove));
            result = GameResult.Playing;
            resultText = "";
            animatedMove = Move.None;
            animation = 1f;
            waitTimer = 1f;
            Deselect();
            report = null;
            RefreshOpeningName();
        }

        /// <summary> Replays the game to find the last move that came from the opening book </summary>
        void RefreshOpeningName()
        {
            openingName = null;
            var replay = new Position();
            foreach (Move move in moves)
            {
                string name = OpeningBook.NameOf(replay, move);
                if (name != null) openingName = name;
                replay.MakeMove(move);
            }
        }

        void SetPlayer(int side, ChessPlayer player)
        {
            if (players[side] == player) return;
            if (searchSide == side) StopSearch();
            players[side] = player;
            Deselect();
            ResetStats();
        }

        void ResetStats()
        {
            System.Array.Clear(wins, 0, wins.Length);
            foreach (var s in stats) s.Clear();
        }

        // ---------------------------------------------------------------- engine

        void StartSearch()
        {
            int side = SideIndex(position.SideToMove);
            Position snapshot = position.Clone();
            searchSide = side;
            System.Func<ChessSearchResult> think;
            SimplePlayer bot = Bot(side);
            if (bot == null)
            {
                ChessEngine engine = engines[side];
                think = () => engine.Search(snapshot);
            }
            else
            {
                think = () => new ChessSearchResult { Move = bot.Choose(snapshot), Score = bot.Score, Nodes = bot.Nodes };
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            search = Task.FromResult(think()); // no threads in WebGL: think on the main thread
#else
            search = Task.Run(think);
#endif
        }

        void FinishSearch()
        {
            ChessSearchResult found = search.Result;
            int side = searchSide;
            search = null;
            searchSide = -1;
            SimplePlayer bot = Bot(side);
            if (bot != null)
            {
                if (bot.HasScore && !found.Move.IsNone)
                {
                    lastScoreWhite = found.Score * position.SideToMove;
                    hasScore = true;
                }
                var botStats = stats[side];
                botStats.Decisions++;
                botStats.Nodes += found.Nodes;
                botStats.Milliseconds += bot.Milliseconds;
                botStats.DepthSum += bot.Depth;
                report = BuildBotReport(side, bot, found.Move);
                if (!found.Move.IsNone) Play(found.Move);
                return;
            }

            ChessEngine engine = engines[side];
            if (!engine.FromBook && engine.Iterations.Count > 0)
            {
                lastScoreWhite = found.Score * position.SideToMove;
                hasScore = true;
                var s = stats[side];
                s.Decisions++;
                s.Nodes += found.Nodes;
                s.Milliseconds += engine.Milliseconds;
                s.DepthSum += engine.ReachedDepth;
            }
            report = BuildReport(side, engine, found.Move);
            if (!found.Move.IsNone) Play(found.Move);
        }

        void StopSearch()
        {
            if (search == null) return;
            if (searchSide >= 0)
            {
                engines[searchSide].Stop();
                Bot(searchSide)?.Stop();
            }
            try { search.Wait(); }
            catch (System.AggregateException) { }
            search = null;
            searchSide = -1;
        }

        // ---------------------------------------------------------------- loop

        void Update()
        {
            hoverSquare = -1;
            if (position == null) return;
            if (animation < 1f) animation = Mathf.Min(1f, animation + Time.deltaTime / AnimationTime);

            if (result != GameResult.Playing)
            {
                if (autoRestart && !IsHuman(Piece.White) && !IsHuman(Piece.Black))
                {
                    restartTimer += Time.deltaTime;
                    if (restartTimer > 4f) NewGame();
                }
                return;
            }

            if (IsHuman(position.SideToMove))
            {
                HumanInput();
                return;
            }

            if (search != null)
            {
                if (search.IsCompleted) FinishSearch();
                return;
            }
            if (animation < 1f) return;
            waitTimer -= Time.deltaTime;
            if (waitTimer <= 0f) StartSearch();
        }

        void HumanInput()
        {
            if (promotionChoices.Count > 0) return; // the promotion buttons are waiting
            hoverSquare = MouseSquare();
            if (!Input.GetMouseButtonDown(0) || panelRect.Contains(GuiMouse())) return;
            if (hoverSquare < 0) { Deselect(); return; }

            // a marked square: play there
            if (selected >= 0)
            {
                var matching = targets.FindAll(m => m.To == hoverSquare);
                if (matching.Count == 1) { Play(matching[0]); return; }
                if (matching.Count > 1)
                {
                    promotionChoices.AddRange(matching); // pawn reaching the last rank: choose the piece
                    return;
                }
            }

            // one of the own pieces: select it
            int piece = position.Board[hoverSquare];
            if (piece != 0 && Piece.Colour(piece) == position.SideToMove && hoverSquare != selected)
            {
                selected = hoverSquare;
                targets.Clear();
                foreach (Move move in position.LegalMoves())
                    if (move.From == selected) targets.Add(move);
            }
            else Deselect();
        }

        void Deselect()
        {
            selected = -1;
            targets.Clear();
            promotionChoices.Clear();
        }

        int MouseSquare()
        {
            if (cam == null) return -1;
            Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
            int x = Mathf.RoundToInt(world.x), y = Mathf.RoundToInt(world.y);
            if (x < 0 || x > 7 || y < 0 || y > 7) return -1;
            return flipped ? Square.At(7 - x, 7 - y) : Square.At(x, y);
        }

        Vector2 SquareCentre(int square)
        {
            int file = Square.File(square), rank = Square.Rank(square);
            return flipped ? new Vector2(7 - file, 7 - rank) : new Vector2(file, rank);
        }

        static Vector2 GuiMouse() => new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;

            var bounds = Rect.MinMaxRect(-0.5f, -0.5f, 7.5f, 7.5f);
            const float margin = 1.6f; // room for the coordinates
            float byHeight = (bounds.height + margin) * 0.5f;
            float byWidth = (bounds.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3(bounds.center.x - (areaCentre - 0.5f) * visibleWidth, bounds.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 430f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (position == null || Camera.current != cam || !EnsureMaterial()) return;
            lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.TRIANGLES);

            Quad(new Vector2(-0.62f, -0.62f), new Vector2(7.62f, 7.62f), Colour(FrameSrgb));
            for (int square = 0; square < 64; square++)
            {
                bool light = (Square.File(square) + Square.Rank(square)) % 2 == 1;
                Vector2 c = SquareCentre(square);
                Quad(c - Vector2.one * 0.5f, c + Vector2.one * 0.5f, Colour(light ? LightSquareSrgb : DarkSquareSrgb));
            }

            Move last = position.LastMove;
            if (!last.IsNone)
            {
                foreach (int square in new[] { last.From, last.To })
                {
                    Vector2 c = SquareCentre(square);
                    Quad(c - Vector2.one * 0.5f, c + Vector2.one * 0.5f, Colour(LastMoveSrgb));
                }
            }
            if (selected >= 0)
            {
                Vector2 c = SquareCentre(selected);
                Quad(c - Vector2.one * 0.5f, c + Vector2.one * 0.5f, Colour(SelectedSrgb));
            }
            if (position.InCheck())
            {
                Vector2 c = SquareCentre(position.KingSquare(position.SideToMove));
                Disc(c, 0.48f, Colour(CheckSrgb));
            }
            if (hoverSquare >= 0 && IsHuman(position.SideToMove) && result == GameResult.Playing)
            {
                int piece = position.Board[hoverSquare];
                bool interesting = targets.Exists(m => m.To == hoverSquare) || (piece != 0 && Piece.Colour(piece) == position.SideToMove);
                if (interesting) Frame(SquareCentre(hoverSquare), 0.5f, 0.05f, Colour(SelectedSrgb));
            }

            // pieces; the one that just moved slides from its old square
            float t = Mathf.SmoothStep(0f, 1f, animation);
            for (int square = 0; square < 64; square++)
            {
                int piece = position.Board[square];
                if (piece == 0) continue;
                Vector2 c = SquareCentre(square);
                if (animation < 1f && square == animatedMove.To) c = Vector2.Lerp(SquareCentre(animatedMove.From), c, t);
                else if (animation < 1f && animatedMove.Flag == Move.Castle && square == RookSquareAfterCastle(animatedMove))
                    c = Vector2.Lerp(SquareCentre(RookSquareBeforeCastle(animatedMove)), c, t);
                DrawPiece(piece, c);
            }

            // legal targets of the selected piece: dots on empty squares, rings on captures
            foreach (Move move in targets)
            {
                Vector2 c = SquareCentre(move.To);
                if (position.Board[move.To] != 0) Ring(c, 0.47f, 0.38f, Colour(TargetSrgb));
                else Disc(c, 0.14f, Colour(TargetSrgb));
            }
            GL.End();
            GL.PopMatrix();
        }

        static int RookSquareAfterCastle(Move move) => move.To > move.From ? move.From + 1 : move.From - 1;
        static int RookSquareBeforeCastle(Move move) => move.To > move.From ? move.From + 3 : move.From - 4;

        static void DrawPiece(int piece, Vector2 centre)
        {
            bool white = piece > 0;
            PieceShapes.Draw(Piece.Type(piece), centre, 0.92f,
                Colour(white ? WhiteFillSrgb : BlackFillSrgb), Colour(white ? WhiteOutlineSrgb : BlackOutlineSrgb), white ? 0.035f : 0.028f);
        }

        // GL colours are in the project's colour space
        static Color Colour(Color srgb) => QualitySettings.activeColorSpace == ColorSpace.Linear ? srgb.linear : srgb;

        static void Quad(Vector2 min, Vector2 max, Color color)
        {
            GL.Color(color);
            GL.Vertex(new Vector2(min.x, min.y)); GL.Vertex(new Vector2(max.x, min.y)); GL.Vertex(new Vector2(max.x, max.y));
            GL.Vertex(new Vector2(min.x, min.y)); GL.Vertex(new Vector2(max.x, max.y)); GL.Vertex(new Vector2(min.x, max.y));
        }

        static void Frame(Vector2 centre, float half, float width, Color color)
        {
            Quad(centre + new Vector2(-half, -half), centre + new Vector2(half, -half + width), color);
            Quad(centre + new Vector2(-half, half - width), centre + new Vector2(half, half), color);
            Quad(centre + new Vector2(-half, -half + width), centre + new Vector2(-half + width, half - width), color);
            Quad(centre + new Vector2(half - width, -half + width), centre + new Vector2(half, half - width), color);
        }

        static void Disc(Vector2 centre, float radius, Color color)
        {
            const int segments = 28;
            GL.Color(color);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                GL.Vertex(centre);
                GL.Vertex(centre + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius);
                GL.Vertex(centre + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius);
            }
        }

        static void Ring(Vector2 centre, float outer, float inner, Color color)
        {
            const int segments = 32;
            GL.Color(color);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                GL.Vertex(centre + d0 * inner); GL.Vertex(centre + d0 * outer); GL.Vertex(centre + d1 * outer);
                GL.Vertex(centre + d0 * inner); GL.Vertex(centre + d1 * outer); GL.Vertex(centre + d1 * inner);
            }
        }

        bool EnsureMaterial()
        {
            if (lineMaterial == null) lineMaterial = GLMaterial.Get();
            return lineMaterial != null;
        }

        // ---------------------------------------------------------------- AI debug label

        public Vector3 LabelPosition => new Vector3(3.5f, 8.1f, 0f);

        public string DebugLabel
        {
            get
            {
                if (report == null) return null;
                string side = SideNames[report.Side];
                if (report.FromBook) return $"{side} engine: {report.MoveSan} from the opening book";
                if (report.Rows.Count == 0) return report.Summary == null ? null : $"{side} {report.Who.ToLowerInvariant()}: {report.MoveSan}. {report.Summary}";
                var last = report.Rows[report.Rows.Count - 1];
                return $"{side} engine: {report.MoveSan}, depth {last.depth}, score {last.score}, expects {report.Line}";
            }
        }

        // ---------------------------------------------------------------- panel (IMGUI)

        void OnGUI()
        {
            if (position == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            Coordinates();
            PromotionPicker(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Chess", titleStyle);
            GUILayout.Label("The engine searches the game tree with alpha-beta pruning, plus the techniques real engines use " +
                            "to play in real time. Switch them off and compare how deep it gets in the same time, or set it " +
                            "against plain minimax, a greedy player or a random one.", smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label(StatusText(), labelStyle);
            if (openingName != null) GUILayout.Label($"Opening: {openingName}", smallStyle);
            EvaluationBar(scale);
            GUILayout.Space(4 * scale);

            for (int side = 0; side < 2; side++) PlayerControls(side, scale);

            LastSearch(scale);
            MoveList(scale);
            StatsTable();

            GUILayout.Space(6 * scale);
            GUILayout.Label("GAME", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New game", buttonStyle)) NewGame();
            GUI.enabled = position.Ply > 0 && (IsHuman(Piece.White) || IsHuman(Piece.Black));
            if (GUILayout.Button("Take back", buttonStyle)) TakeBack();
            GUI.enabled = true;
            if (GUILayout.Button("Flip board", buttonStyle)) flipped = !flipped;
            GUILayout.EndHorizontal();
            GUILayout.Label($"Pause before a computer move  {moveDelay:F1} s", labelStyle);
            moveDelay = GUILayout.HorizontalSlider(moveDelay, 0f, 2f);
            autoRestart = GUILayout.Toggle(autoRestart, " New game after each game between two computer players");
            GUILayout.Label("Click one of your pieces and then a marked square to move it.", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        string StatusText()
        {
            if (result != GameResult.Playing) return resultText;
            string side = Piece.ColourName(position.SideToMove);
            string what;
            if (IsHuman(position.SideToMove)) what = position.InCheck() ? "in check, your move" : "your move";
            else if (search != null && Bot(SideIndex(position.SideToMove)) == null) what = $"thinking... depth {engines[SideIndex(position.SideToMove)].CurrentDepth}";
            else if (search != null) what = "thinking...";
            else what = players[SideIndex(position.SideToMove)].ToString().ToLowerInvariant();
            return $"Move {position.FullmoveNumber} · {side} ({what})";
        }

        void EvaluationBar(float scale)
        {
            // share of the bar for white: 50 % when equal, saturating around ±6 pawns
            float share = 0.5f;
            string text = "Evaluation: no engine search yet";
            if (hasScore)
            {
                share = ChessEngine.IsMateScore(lastScoreWhite) ? (lastScoreWhite > 0 ? 1f : 0f)
                    : 0.5f + 0.5f * (float)System.Math.Tanh(lastScoreWhite / 400.0);
                string who = Mathf.Abs(lastScoreWhite) < 30 ? "about equal"
                    : lastScoreWhite > 0 ? "White is better" : "Black is better";
                text = $"Evaluation {ChessEngine.ScoreText(lastScoreWhite)} for White ({who})";
            }
            GUILayout.Label(text, smallStyle);
            Rect bar = GUILayoutUtility.GetRect(10f, 10f * scale, GUILayout.ExpandWidth(true));
            Color old = GUI.color;
            GUI.color = new Color32(40, 42, 52, 255);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color32(240, 236, 226, 255);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * share, bar.height), Texture2D.whiteTexture);
            GUI.color = Accent;
            GUI.DrawTexture(new Rect(bar.x + bar.width * 0.5f - 1f, bar.y, 2f, bar.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        void PlayerControls(int side, float scale)
        {
            GUILayout.Space(4 * scale);
            GUILayout.Label(side == 0 ? "WHITE (moves first)" : "BLACK", headerStyle);
            GUILayout.BeginHorizontal();
            foreach (ChessPlayer player in System.Enum.GetValues(typeof(ChessPlayer)))
                if (GUILayout.Button(player.ToString(), players[side] == player ? selectedStyle : buttonStyle)) SetPlayer(side, player);
            GUILayout.EndHorizontal();
            switch (players[side])
            {
                case ChessPlayer.Minimax:
                {
                    MinimaxPlayer minimax = minimaxPlayers[side];
                    GUILayout.Label($"Depth  {minimax.SearchDepth} plies", labelStyle);
                    minimax.SearchDepth = Mathf.RoundToInt(GUILayout.HorizontalSlider(minimax.SearchDepth, 1f, 4f));
                    GUILayout.Label("Every position of the tree down to that depth, with no pruning: each ply costs about thirty times more.", smallStyle);
                    return;
                }
                case ChessPlayer.Greedy:
                    GUILayout.Label("Plays the move that leaves the best position by the evaluation, without looking at the answer.", smallStyle);
                    return;
                case ChessPlayer.Random:
                    GUILayout.Label("Any legal move: the floor every other player should beat.", smallStyle);
                    return;
                case ChessPlayer.Human:
                    return;
            }

            ChessEngine engine = engines[side];
            GUILayout.Label($"Time per move  {engine.TimeBudgetMs / 1000f:0.0#} s", labelStyle);
            float log = GUILayout.HorizontalSlider(Mathf.Log10(engine.TimeBudgetMs), 2f, 3.7f);
            int budget = Mathf.RoundToInt(Mathf.Pow(10f, log) / 50f) * 50;
            engine.TimeBudgetMs = Mathf.Clamp(budget, 100, 5000);

            GUILayout.BeginHorizontal();
            bool table = GUILayout.Toggle(engine.UseTable, " Table");
            bool ordering = GUILayout.Toggle(engine.UseOrdering, " Ordering");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            bool quiescence = GUILayout.Toggle(engine.UseQuiescence, " Quiescence");
            bool book = GUILayout.Toggle(engine.UseBook, " Opening book");
            GUILayout.EndHorizontal();
            if (table != engine.UseTable || ordering != engine.UseOrdering || quiescence != engine.UseQuiescence || book != engine.UseBook)
            {
                if (searchSide == side) StopSearch(); // never change the settings of a running search
                engine.UseTable = table;
                engine.UseOrdering = ordering;
                engine.UseQuiescence = quiescence;
                engine.UseBook = book;
                engine.Clear();
                stats[side].Clear();
            }
        }

        /// <summary> Writes out what the engine did, in the position it searched, so the panel only has to draw it </summary>
        SearchReport BuildReport(int side, ChessEngine engine, Move chosen)
        {
            var built = new SearchReport { Side = side, Who = "Engine", FromBook = engine.FromBook };
            if (chosen.IsNone) return built;
            built.MoveSan = position.ToSan(chosen);
            if (engine.FromBook) return built;

            foreach (var it in engine.Iterations)
                built.Rows.Add((it.Depth, position.ToSan(it.Move), ChessEngine.ScoreText(it.Score), it.Nodes));

            var line = new System.Text.StringBuilder();
            Position walk = position.Clone();
            foreach (Move move in engine.PrincipalVariation)
            {
                if (!walk.LegalMoves().Contains(move)) break;
                line.Append(walk.ToSan(move)).Append(' ');
                walk.MakeMove(move);
            }
            built.Line = line.ToString().TrimEnd();

            string end = engine.Solved ? "stopped: forced mate found"
                : engine.TimedOut ? $"out of time during depth {engine.ReachedDepth + 1}" : "stopped: the next depth wouldn't finish in time";
            double quiet = engine.Nodes > 0 ? (double)engine.QuiescenceNodes / engine.Nodes : 0.0;
            built.Summary = $"Reached depth {engine.ReachedDepth} in {engine.Milliseconds:F0} ms ({end}). " +
                            $"{engine.Nodes:N0} positions, {quiet:P0} of them in the quiescence search.";
            built.Efficiency = $"Table hits {engine.TableHits:N0}   ·   cut-offs by the first move tried {engine.FirstMoveCutOffRate:P0}";
            return built;
        }

        /// <summary> What a simple player did: how much of the tree it looked at and what it thought of its move </summary>
        SearchReport BuildBotReport(int side, SimplePlayer bot, Move chosen)
        {
            var built = new SearchReport { Side = side, Who = bot.Name };
            if (chosen.IsNone) return built;
            built.MoveSan = position.ToSan(chosen);
            string score = bot.HasScore ? $", score {ChessEngine.ScoreText(bot.Score)}" : "";
            string ties = bot.Ties > 1 ? $" (picked at random among {bot.Ties} equally good moves)" : "";
            built.Summary = bot.Depth == 0
                ? $"Picked at random among {bot.Ties} legal moves."
                : $"Looked {bot.Depth} {(bot.Depth == 1 ? "ply" : "plies")} ahead: {bot.Nodes:N0} positions in {bot.Milliseconds:F0} ms{score}{ties}.";
            return built;
        }

        /// <summary> What the engine that moved last did: each iteration of the deepening, the line it expects, its costs </summary>
        void LastSearch(float scale)
        {
            if (report == null) return;
            GUILayout.Space(6 * scale);
            GUILayout.Label($"{SideNames[report.Side].ToUpperInvariant()} {report.Who.ToUpperInvariant()} · LAST MOVE {report.MoveSan}", headerStyle);
            if (report.Who != "Engine")
            {
                if (report.Summary != null) GUILayout.Label(report.Summary, labelStyle);
                return;
            }
            if (report.FromBook)
            {
                GUILayout.Label($"{report.MoveSan} from the opening book: no search needed.", labelStyle);
                return;
            }

            float w = panelRect.width;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Depth", smallStyle, GUILayout.Width(w * 0.16f));
            GUILayout.Label("Best", smallStyle, GUILayout.Width(w * 0.2f));
            GUILayout.Label("Score", smallStyle, GUILayout.Width(w * 0.24f));
            GUILayout.Label("Positions", smallStyle);
            GUILayout.EndHorizontal();
            for (int i = Mathf.Max(0, report.Rows.Count - 6); i < report.Rows.Count; i++)
            {
                var row = report.Rows[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(row.depth.ToString(), cellStyle, GUILayout.Width(w * 0.16f));
                GUILayout.Label(row.move, cellStyle, GUILayout.Width(w * 0.2f));
                GUILayout.Label(row.score, cellStyle, GUILayout.Width(w * 0.24f));
                GUILayout.Label($"{row.nodes:N0}", cellStyle);
                GUILayout.EndHorizontal();
            }
            if (!string.IsNullOrEmpty(report.Line)) GUILayout.Label($"Expected line: {report.Line}", smallStyle);
            GUILayout.Label(report.Summary, smallStyle);
            GUILayout.Label(report.Efficiency, smallStyle);
        }

        void MoveList(float scale)
        {
            if (sanMoves.Count == 0) return;
            GUILayout.Space(6 * scale);
            GUILayout.Label("MOVES", headerStyle);
            var text = new System.Text.StringBuilder();
            int firstPair = Mathf.Max(0, (sanMoves.Count + 1) / 2 - 8); // last 8 full moves
            for (int pair = firstPair; pair * 2 < sanMoves.Count; pair++)
            {
                text.Append($"{pair + 1}. {sanMoves[pair * 2]}");
                if (pair * 2 + 1 < sanMoves.Count) text.Append($"  {sanMoves[pair * 2 + 1]}");
                text.Append("    ");
            }
            GUILayout.Label(text.ToString(), monoStyle);
        }

        void StatsTable()
        {
            if (players[0] == ChessPlayer.Human && players[1] == ChessPlayer.Human) return;
            GUILayout.Space(6);
            GUILayout.Label("COST OF EACH DECISION (AVERAGE)", headerStyle);
            float w = panelRect.width;
            GUILayout.BeginHorizontal();
            GUILayout.Label("", cellStyle, GUILayout.Width(w * 0.3f));
            GUILayout.Label("Depth", smallStyle, GUILayout.Width(w * 0.12f));
            GUILayout.Label("Positions", smallStyle, GUILayout.Width(w * 0.22f));
            GUILayout.Label("Time", smallStyle, GUILayout.Width(w * 0.16f));
            GUILayout.Label("Wins", smallStyle);
            GUILayout.EndHorizontal();
            for (int side = 0; side < 2; side++)
            {
                var s = stats[side];
                bool any = players[side] != ChessPlayer.Human && s.Decisions > 0;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{SideNames[side]} · {players[side]}", cellStyle, GUILayout.Width(w * 0.3f));
                GUILayout.Label(any ? $"{(float)s.DepthSum / s.Decisions:F1}" : "-", cellStyle, GUILayout.Width(w * 0.12f));
                GUILayout.Label(any ? $"{s.Nodes / s.Decisions:N0}" : "-", cellStyle, GUILayout.Width(w * 0.22f));
                GUILayout.Label(any ? $"{s.Milliseconds / s.Decisions:F0} ms" : "-", cellStyle, GUILayout.Width(w * 0.16f));
                GUILayout.Label(wins[side + 1].ToString(), cellStyle);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label($"Draws: {wins[0]}", smallStyle);
        }

        /// <summary> Files and ranks around the board </summary>
        void Coordinates()
        {
            if (cam == null || Event.current.type != EventType.Repaint) return;
            for (int i = 0; i < 8; i++)
            {
                int file = flipped ? 7 - i : i, rank = flipped ? 7 - i : i;
                CoordinateLabel(new Vector3(i, -0.85f), ((char)('a' + file)).ToString());
                CoordinateLabel(new Vector3(-0.9f, i), ((char)('1' + rank)).ToString());
            }
        }

        void CoordinateLabel(Vector3 world, string text)
        {
            Vector3 screen = cam.WorldToScreenPoint(world);
            var rect = new Rect(screen.x - 20f, Screen.height - screen.y - 12f, 40f, 24f);
            GUI.Label(rect, text, coordStyle);
        }

        /// <summary> Four buttons over the promotion square: the human chooses the new piece </summary>
        void PromotionPicker(float scale)
        {
            if (promotionChoices.Count == 0 || cam == null) return;
            Vector3 screen = cam.WorldToScreenPoint(SquareCentre(promotionChoices[0].To));
            float width = 110f * scale, height = 30f * scale;
            var area = new Rect(screen.x - width * 0.5f, Screen.height - screen.y - height * 2f, width, height * 4f + 8f * scale);
            area.y = Mathf.Clamp(area.y, 0f, Screen.height - area.height);
            GUILayout.BeginArea(area, panelStyle);
            foreach (int type in new[] { Piece.Queen, Piece.Rook, Piece.Bishop, Piece.Knight })
            {
                Move choice = promotionChoices.Find(m => m.Promotion == type);
                if (GUILayout.Button(Piece.Name(type), buttonStyle)) { Play(choice); break; }
            }
            GUILayout.EndArea();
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
            monoStyle = Label(14, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            coordStyle = Label(14, scale, FontStyle.Bold, new Color32(150, 160, 180, 255));
            coordStyle.alignment = TextAnchor.MiddleCenter;
            coordStyle.wordWrap = false;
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
