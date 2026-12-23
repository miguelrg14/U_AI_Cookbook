// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;
using AICookbook.Chess;
using AICookbook.Shared;

namespace AICookbook.ChessProblems
{
    /// <summary>
    ///     A composer of chess problems: it invents positions where White has exactly one way to force mate, and looks for
    ///     the prettiest. Solve them, see the solution tree and every refutation, or follow a knight on the second page.
    /// </summary>
    public class ProblemsDemo : MonoBehaviour, IAIDebugLabel
    {
        enum Page { Problems, Knight }

        static readonly string[] PageNames = { "Problems", "Knight (Tab)" }, MoveNames = { "Mate in 1", "Mate in 2", "Mate in 3" }, Words = { "", "one", "two", "three" };
        static readonly Color Light = new Color32(232, 224, 206, 255), Dark = new Color32(140, 114, 92, 255), Frame = new Color32(54, 44, 42, 255),
            WhiteFill = new Color32(250, 247, 236, 255), WhiteEdge = new Color32(30, 26, 30, 255), BlackFill = new Color32(44, 42, 50, 255), BlackEdge = new Color32(226, 222, 214, 255),
            Picked = new Color32(110, 205, 165, 170), LastMove = new Color32(250, 205, 70, 105), Dot = new Color32(30, 60, 50, 130), Red = new Color32(224, 52, 46, 230), Green = new Color32(36, 156, 108, 230), CheckGlow = new Color32(235, 60, 50, 165);

        Page page;
        int moves = 2;
        readonly int[] index = new int[4];
        readonly MateSolver solver = new MateSolver();
        Session session; Problem problem;
        readonly List<Move> legal = new List<Move>(), promotions = new List<Move>();
        int selected = -1, hint; bool dragging; Vector2 press;
        Move shown = Move.None; float slide = 1f, wait; string message = ""; bool bad;

        // the solution, and a line of it being played over the board
        Line tree; bool solution; int open = -1; string threat; Position preview; readonly Queue<Move> queue = new Queue<Move>(); float queued;

        // composing
        Composer composer; bool composing; int seed = 1; float spent; int improvements; long lastNodes; float rate, rateClock;
        readonly Stopwatch watch = new Stopwatch();

        // the knight
        readonly int[] field = new int[64]; int knight = 1, hover = -1, tourSeed = 1; int[] far, tour; float tourStep; bool carrying;

        Camera cam; Material ink; Rect board, second; float scale, left, right; Vector2 scroll; Rect panelRect;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, rowStyle, boardTitle, message_, coordStyle, numberStyle; float stylesScale = -1f;

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Start()
        {
            cam = Camera.main;
            if (cam != null) { cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color32(17, 19, 27, 255); }
            Load(moves, 0); Measure();
        }

        void OnDestroy() { if (ink != null && !ink.hideFlags.HasFlag(HideFlags.HideAndDontSave)) Destroy(ink); }

        // ---------------------------------------------------------------- problems

        static string[] List(int n) => n == 1 ? Stored.One : n == 2 ? Stored.Two : Stored.Three;

        void Load(int n, int i)
        {
            moves = n; var list = List(n); index[n] = (i % list.Length + list.Length) % list.Length;
            Take(Problem.From(list[index[n]], n, solver));
        }

        void Take(Problem p)
        {
            problem = p; moves = p.Moves; composing = false; Reset();
        }

        void Reset()
        {
            session = new Session(problem, solver); tree = null; threat = null; solution = false; open = -1; Clean(); Say($"White to move and mate in {Words[moves]}.");
        }

        void Clean() { selected = -1; dragging = false; hint = 0; shown = Move.None; slide = 1f; wait = 0f; preview = null; queue.Clear(); promotions.Clear(); if (session != null) session.Moves(legal); }

        void Say(string text, bool wrong = false) { message = text; bad = wrong; }

        void Next() { Load(moves, index[moves] + 1); }

        void Play(Move move)
        {
            string san = session.Position.ToSan(move);
            var answer = session.Play(move); if (answer == Answer.Illegal) return;
            selected = -1; hint = 0; promotions.Clear(); shown = move; slide = 0f;
            if (answer == Answer.Mate) Say($"{san}  Mate. Solved.");
            else { wait = 0.55f; Say(answer == Answer.Wrong ? $"{san}?  Black has a way out..." : $"{san}!  Good. Black defends as well as it can.", answer == Answer.Wrong); }
        }

        void BlackAnswers()
        {
            var reply = session.Reply;
            if (reply.IsNone) { if (session.Refuted) Say("Stalemate: Black has no move and is not in check. Take it back (Z).", true); return; }
            string san = session.Position.ToSan(reply); session.Respond(); shown = reply; slide = 0f; session.Moves(legal);
            if (!session.Refuted) { Say($"Black plays {san}. Mate in {Words[session.Left]}."); return; }
            if (session.Left == 0) Say($"Not mate: Black has {san}. Take it back (Z).", true);
            else Say(session.Defences == 1 ? $"Black has only {san}, and it is enough. Take it back (Z)." : $"{san} is one of {session.Defences} defences. Take it back (Z).", true);
        }

        void Back()
        {
            if (preview != null) { preview = null; queue.Clear(); return; }
            session.Back(); Clean(); Say(session.Position.Ply == 0 ? $"White to move and mate in {Words[moves]}." : $"Mate in {Words[session.Left]}.");
        }

        void Hint()
        {
            if (preview != null || session.Waiting || session.Refuted || session.Solved) return;
            hint = Mathf.Min(hint + 1, 3); var m = session.Hint();
            if (m.IsNone) return;
            Say(hint == 1 ? $"Hint: move the {Piece.Name(Piece.Type(session.Position.Board[m.From]))} on {Square.Name(m.From)}." : hint == 2 ? $"Hint: it goes to {Square.Name(m.To)}." : $"Hint: {session.Position.ToSan(m)}");
        }

        void ShowSolution()
        {
            solution = !solution; if (!solution || tree != null) return;
            solver.Clear(); tree = solver.Tree(new Position(problem.Fen), moves); Threat();
        }

        /// <summary> What the key threatens, in words </summary>
        void Threat()
        {
            if (threat != null) return;
            var s = new Session(problem, solver); s.Play(problem.Key);
            if (moves == 1) { threat = ""; return; }
            if (s.Position.InCheck()) { threat = "The key is a check."; return; }
            var m = s.Threat(moves - 1);
            if (m.IsNone) { threat = "It threatens nothing: whatever Black does makes things worse (zugzwang)."; return; }
            s.Position.MakeNullMove(); threat = $"It threatens {s.Position.ToSan(m)}{(moves == 3 ? " and mate after it" : "")}.";
        }

        void Show(params Move[] line)
        {
            preview = new Position(problem.Fen); queue.Clear(); foreach (var m in line) queue.Enqueue(m); queued = 0.35f; shown = Move.None; slide = 1f; selected = -1; hint = 0;
        }

        /// <summary> Plays a wrong move that looks right: a check or a capture if there is one </summary>
        void Tempting()
        {
            session.Restart(); Clean(); var p = session.Position; Move best = Move.None; int most = -1;
            foreach (var m in legal)
            {
                if (m == problem.Key) continue;
                int looks = p.Board[m.To] != 0 ? 1 : 0; p.MakeMove(m); if (p.InCheck()) looks += solver.HasReply(p) ? 2 : -9; p.UnmakeMove();
                if (looks > most) { most = looks; best = m; }
            }
            if (!best.IsNone) Play(best);
        }

        // ---------------------------------------------------------------- composing

        void ComposeNow()
        {
            composer = new Composer(moves, moves == 3 ? 9 : 10, seed++); composing = true; spent = 0f; improvements = 0; lastNodes = 0; rate = 0f; rateClock = 0f;
            composer.Found = _ => improvements++; page = Page.Problems; Clean();
        }

        void StopComposing() { composer?.Stop(); }
        void PlayBest() { if (composer?.Best != null) Take(composer.Best); }
        void LeaveComposer() { composing = false; Clean(); }

        void Work()
        {
            if (!composing || composer == null || composer.Done) return;
            float budget = Input.GetMouseButton(0) ? 3f : 6f; watch.Restart();
            while (watch.Elapsed.TotalMilliseconds < budget && composer.Step()) { }
            spent += Time.deltaTime; rateClock += Time.deltaTime;
            if (rateClock >= 0.5f) { rate = (composer.Nodes - lastNodes) / rateClock; lastNodes = composer.Nodes; rateClock = 0f; }
        }

        // ---------------------------------------------------------------- knight

        void PageKnight() { page = Page.Knight; Measure(); }
        void Measure() { far = Knight.Distances(knight, Knight.Closed(field)); }
        void ClearBoard() { System.Array.Clear(field, 0, 64); tour = null; Measure(); }

        void StartTour()
        {
            System.Array.Clear(field, 0, 64); Measure(); tour = Knight.Tour(knight, tourSeed++, 200000); tourStep = 0f;
        }

        void StopTour() { if (tour != null) { knight = tour[Mathf.Min(63, (int)tourStep)]; tour = null; Measure(); } }

        // something that shows the page working, for those who only press one button
        void Sample() { field[27] = Piece.Bishop; field[44] = Piece.Rook; field[10] = field[18] = field[21] = field[52] = Knight.Block; knight = 0; hover = 63; Measure(); }

        // ---------------------------------------------------------------- input

        int SquareAt(Vector2 mouse) => board.Contains(mouse) ? (int)((mouse.y - board.y) / (board.width / 8f)) * 8 + (int)((mouse.x - board.x) / (board.width / 8f)) : -1;

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Tab)) { page = page == Page.Problems ? Page.Knight : Page.Problems; promotions.Clear(); }
            Vector2 mouse = Input.mousePosition; int at = SquareAt(mouse); if (panelRect.Contains(new Vector2(mouse.x, Screen.height - mouse.y))) at = -1;
            if (page == Page.Knight) { KnightInput(at); return; }
            for (int i = 0; i < 3; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) { if (composing) { moves = i + 1; ComposeNow(); } else Load(i + 1, index[i + 1]); }
            if (Input.GetKeyDown(KeyCode.C)) ComposeNow();
            if (composing) return;
            if (Input.GetKeyDown(KeyCode.N)) Next(); if (Input.GetKeyDown(KeyCode.Z)) Back(); if (Input.GetKeyDown(KeyCode.I)) Hint(); if (Input.GetKeyDown(KeyCode.S)) ShowSolution();
            if (promotions.Count > 0) return;
            if (Input.GetMouseButtonDown(0) && at >= 0)
            {
                if (preview != null) { preview = null; queue.Clear(); return; }
                if (session.Waiting || session.Refuted || session.Solved) return;
                if (session.Position.Board[at] > 0) { selected = at; dragging = true; press = mouse; }
                else if (selected >= 0) Try(selected, at);
            }
            if (Input.GetMouseButtonUp(0) && dragging) { dragging = false; if (at >= 0 && at != selected && (mouse - press).magnitude > 4f) Try(selected, at); }
#endif
        }

        void Try(int from, int to)
        {
            var found = legal.FindAll(m => m.From == from && m.To == to);
            if (found.Count == 1) Play(found[0]);
            else if (found.Count > 1) { promotions.Clear(); promotions.AddRange(found); }
            else selected = -1;
        }

        void KnightInput(int at)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.T)) StartTour(); if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)) ClearBoard();
            hover = at;
            if (Input.GetMouseButtonDown(0) && at >= 0)
            {
                if (tour != null) { StopTour(); return; }
                if (at == knight) carrying = true;
                else { field[at] = field[at] == 0 ? Knight.Block : field[at] == Knight.Block ? Piece.Bishop : field[at] == Piece.Queen ? 0 : field[at] + 1; Measure(); }
            }
            if (Input.GetMouseButtonUp(0) && carrying)
            {
                carrying = false;
                if (at >= 0 && !Knight.Closed(field)[at]) { knight = at; field[at] = 0; Measure(); }
            }
#endif
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (session == null) return; HandleInput(); Work(); float dt = Mathf.Min(Time.deltaTime, 0.1f);
            slide = Mathf.Min(1f, slide + dt / 0.22f);
            if (wait > 0f && (wait -= dt) <= 0f) BlackAnswers();
            if (preview != null && queue.Count > 0 && (queued -= dt) <= 0f) { var m = queue.Dequeue(); preview.MakeMove(m); shown = m; slide = 0f; queued = 0.8f; }
            if (tour != null && tourStep < 63f) tourStep = Mathf.Min(63f, tourStep + dt * 7f);
        }

        void LateUpdate()
        {
            scale = OverlayScale.Current; float panel = Mathf.Min(400f * scale, Screen.width * 0.5f);
            left = HelpSpace.Right > 0f && Screen.width - panel - HelpSpace.Right > 420f * scale ? HelpSpace.Right : 0f; right = Screen.width - panel;
            float width = right - left, top = 84f * scale, below = 96f * scale, side = 24f * scale;
            if (composing && page == Page.Problems)
            {
                float size = Mathf.Floor(Mathf.Min((width - side * 4f) / 2f, Screen.height - top - below) / 8f) * 8f;
                float gap = side * 2f, x = left + (width - size * 2f - gap) / 2f, y = Mathf.Floor((Screen.height - size) / 2f);
                board = new Rect(x, y, size, size); second = new Rect(x + size + gap, y, size, size);
            }
            else
            {
                float size = Mathf.Floor(Mathf.Min(width - side * 2f, Screen.height - top - below) / 8f) * 8f;
                board = new Rect(Mathf.Floor(left + (width - size) / 2f), Mathf.Floor(below + (Screen.height - top - below - size) / 2f), size, size);
            }
        }

        // ---------------------------------------------------------------- drawing

        void OnRenderObject()
        {
            if (session == null || Camera.current != cam) return;
            if (ink == null) ink = GLMaterial.Get(); if (ink == null) return;
            ink.SetPass(0); GL.PushMatrix(); GL.LoadPixelMatrix(); GL.Begin(GL.TRIANGLES);
            if (page == Page.Knight) DrawKnight();
            else if (composing) { DrawComposing(); }
            else DrawProblem();
            GL.End(); GL.PopMatrix();
        }

        static Color C(Color srgb) => QualitySettings.activeColorSpace == ColorSpace.Linear ? srgb.linear : srgb;

        static Rect Cell(Rect b, int square) { float s = b.width / 8f; return new Rect(b.x + (square & 7) * s, b.y + (square >> 3) * s, s, s); }

        void Squares(Rect b)
        {
            float e = b.width * 0.025f;
            Box(new Rect(b.x - e, b.y - e, b.width + e * 2f, b.height + e * 2f), Frame);
            for (int i = 0; i < 64; i++) Box(Cell(b, i), ((i & 7) + (i >> 3)) % 2 == 1 ? Light : Dark);
        }

        static void Man(int piece, Vector2 centre, float size)
        {
            bool white = piece > 0;
            PieceShapes.Draw(Piece.Type(piece), centre, size * 0.94f, C(white ? WhiteFill : BlackFill), C(white ? WhiteEdge : BlackEdge), white ? 0.035f : 0.028f);
        }

        void Men(Rect b, int[] men, int skip = -1)
        {
            float t = Mathf.SmoothStep(0f, 1f, slide);
            for (int i = 0; i < 64; i++)
            {
                if (men[i] == 0 || i == skip) continue;
                var c = Cell(b, i).center; if (slide < 1f && !shown.IsNone && shown.To == i) c = Vector2.Lerp(Cell(b, shown.From).center, c, t);
                Man(men[i], c, b.width / 8f);
            }
        }

        void Glow(Rect b, Position p) { if (p.InCheck()) Disc(Cell(b, p.KingSquare(p.SideToMove)).center, b.width / 17f, CheckGlow); }

        void DrawProblem()
        {
            var p = preview ?? session.Position; float s = board.width / 8f;
            Squares(board);
            if (!shown.IsNone) { Box(Cell(board, shown.From), LastMove); Box(Cell(board, shown.To), LastMove); }
            if (selected >= 0) Box(Cell(board, selected), Picked);
            Glow(board, p);
            int held = dragging && ((Vector2)Input.mousePosition - press).magnitude > 4f ? selected : -1;
            Men(board, p.Board, held);
            if (preview == null && selected >= 0)
                foreach (var m in legal)
                    if (m.From == selected) { var c = Cell(board, m.To).center; if (p.Board[m.To] == 0) Disc(c, s * 0.14f, Dot); else Ring(c, s * 0.48f, s * 0.08f, Dot); }
            if (preview == null && session.Refuted && !session.Waiting && !shown.IsNone && p.SideToMove == Piece.White) Arrow(board, shown, Red);
            if (preview == null && hint > 0 && !session.Waiting)
            {
                var m = session.Hint();
                if (!m.IsNone) { Ring(Cell(board, m.From).center, s * 0.5f, s * 0.09f, Green); if (hint == 2) Ring(Cell(board, m.To).center, s * 0.5f, s * 0.09f, Green); if (hint == 3) Arrow(board, m, Green); }
            }
            if (held >= 0) Man(p.Board[held], Input.mousePosition, s * 1.1f);
        }

        void DrawComposing()
        {
            Squares(board); for (int i = 0; i < 64; i++) if (composer.Board[i] != 0) Man(composer.Board[i], Cell(board, i).center, board.width / 8f);
            Squares(second);
            if (composer.Best == null) return;
            var best = new Position(composer.Best.Fen);
            for (int i = 0; i < 64; i++) if (best.Board[i] != 0) Man(best.Board[i], Cell(second, i).center, second.width / 8f);
        }

        void DrawKnight()
        {
            float s = board.width / 8f; Squares(board);
            var closed = Knight.Closed(field);
            int most = 1; foreach (int f in far) most = Mathf.Max(most, f);
            for (int i = 0; i < 64; i++)
            {
                var r = Cell(board, i);
                if (tour == null && far[i] > 0) { var tint = Color.HSVToRGB(Mathf.Lerp(0.42f, 0.92f, (far[i] - 1f) / Mathf.Max(5f, most - 1f)), 0.6f, 0.82f); tint.a = 0.72f; Box(r, tint); }
                if (field[i] == Knight.Block) { float e = s * 0.08f; Box(new Rect(r.x + e, r.y + e, s - 2 * e, s - 2 * e), Frame); Stroke(new Vector2(r.x + s * 0.28f, r.y + s * 0.28f), new Vector2(r.x + s * 0.72f, r.y + s * 0.72f), s * 0.04f, Dark); Stroke(new Vector2(r.x + s * 0.28f, r.y + s * 0.72f), new Vector2(r.x + s * 0.72f, r.y + s * 0.28f), s * 0.04f, Dark); }
                else if (closed[i]) for (int k = 1; k < 6; k++) { float a = k * s / 3f; var from = new Vector2(r.x + Mathf.Max(0f, a - s), r.y + Mathf.Min(a, s)); var to = new Vector2(r.x + Mathf.Min(a, s), r.y + Mathf.Max(0f, a - s)); Stroke(from, to, s * 0.022f, new Color(0.72f, 0.1f, 0.1f, 0.75f)); }
            }
            if (tour != null)
            {
                int at = (int)tourStep;
                for (int i = 0; i <= at; i++) { var tint = Color.HSVToRGB(i / 80f, 0.55f, 0.85f); tint.a = 0.6f; Box(Cell(board, tour[i]), tint); }
                for (int i = 1; i <= at; i++) Stroke(Cell(board, tour[i - 1]).center, Cell(board, tour[i]).center, s * 0.028f, new Color(0.1f, 0.1f, 0.16f, 0.75f));
                var here = Cell(board, tour[at]).center; if (at < 63) here = Vector2.Lerp(here, Cell(board, tour[at + 1]).center, tourStep - at);
                Man(Piece.Knight, here, s);
            }
            else
            {
                if (hover >= 0 && !carrying && far[hover] > 0)
                {
                    var path = Knight.Path(far, hover);
                    for (int i = 1; i < path.Count; i++) { Stroke(Cell(board, path[i - 1]).center, Cell(board, path[i]).center, s * 0.055f, Frame); Disc(Cell(board, path[i]).center, s * 0.11f, Frame); }
                }
                if (!carrying) Man(Piece.Knight, Cell(board, knight).center, s);
            }
            for (int i = 0; i < 64; i++) if (field[i] > Knight.Block) Man(-field[i], Cell(board, i).center, s);
            if (carrying) Man(Piece.Knight, Input.mousePosition, s * 1.1f);
        }

        static void Vertex(Vector2 v) => GL.Vertex3(v.x, v.y, 0f);
        static void Triangle(Vector2 a, Vector2 b, Vector2 c) { Vertex(a); Vertex(b); Vertex(c); }
        static void Box(Rect r, Color color) { GL.Color(C(color)); var a = new Vector2(r.xMin, r.yMin); var c = new Vector2(r.xMax, r.yMax); Triangle(a, new Vector2(r.xMax, r.yMin), c); Triangle(a, c, new Vector2(r.xMin, r.yMax)); }

        static Vector2 Turn(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        static void Disc(Vector2 at, float radius, Color color) { GL.Color(C(color)); for (int i = 0; i < 24; i++) Triangle(at, at + Turn(i * Mathf.PI / 12f) * radius, at + Turn((i + 1) * Mathf.PI / 12f) * radius); }

        static void Ring(Vector2 at, float radius, float width, Color color)
        {
            GL.Color(C(color));
            for (int i = 0; i < 32; i++) { var a = Turn(i * Mathf.PI / 16f); var b = Turn((i + 1) * Mathf.PI / 16f); Triangle(at + a * (radius - width), at + a * radius, at + b * radius); Triangle(at + a * (radius - width), at + b * radius, at + b * (radius - width)); }
        }

        static void Stroke(Vector2 a, Vector2 b, float half, Color color)
        {
            GL.Color(C(color)); var side = Vector2.Perpendicular((b - a).normalized) * half;
            Triangle(a - side, a + side, b + side); Triangle(a - side, b + side, b - side);
        }

        void Arrow(Rect b, Move move, Color color)
        {
            float s = b.width / 8f; Vector2 from = Cell(b, move.From).center, to = Cell(b, move.To).center, way = (to - from).normalized, side = Vector2.Perpendicular(way);
            var neck = to - way * s * 0.42f;
            Stroke(from + way * s * 0.25f, neck, s * 0.075f, color); GL.Color(C(color)); Triangle(neck - side * s * 0.22f, neck + side * s * 0.22f, to);
        }

        // ---------------------------------------------------------------- words on screen

        static Rect Gui(Rect r) => new Rect(r.x, Screen.height - r.yMax, r.width, r.height);

        void Coordinates(Rect b)
        {
            var g = Gui(b); float s = b.width / 8f;
            for (int i = 0; i < 8; i++)
            {
                GUI.Label(new Rect(g.x + i * s, g.yMax + b.width * 0.028f, s, 18f * scale), ((char)('a' + i)).ToString(), coordStyle);
                GUI.Label(new Rect(g.x - b.width * 0.028f - 16f * scale, g.y + (7 - i) * s, 16f * scale, s), (i + 1).ToString(), coordStyle);
            }
        }

        void Over(Rect b, string text) { var g = Gui(b); GUI.Label(new Rect(g.x - 12f * scale, g.y - 36f * scale - b.width * 0.025f, g.width + 24f * scale, 34f * scale), text, boardTitle); }

        void Under(string text, Color color)
        {
            var g = Gui(board); message_.normal.textColor = color;
            float width = Mathf.Min(Mathf.Max(g.width, 460f * scale), right - left - 16f * scale);
            GUI.Label(new Rect(g.center.x - width / 2f, g.yMax + board.width * 0.028f + 22f * scale, width, 54f * scale), text, message_);
        }

        void OnGUI()
        {
            if (session == null || board.width < 8f) return; GUI.skin = CookbookSkin.Get(scale); BuildStyles(scale);
            if (page == Page.Knight) KnightWords();
            else if (composing)
            {
                Coordinates(board); Coordinates(second); Over(board, composer.Done ? "Last one tried" : "Trying now"); Over(second, composer.Best == null ? "Best so far: none yet" : $"Best so far: {Num(composer.Best.Beauty.Score)} points");
                if (composer.Done) Under("Finished.", CookbookSkin.Accent); else Under(composer.Trying, CookbookSkin.Text);
            }
            else
            {
                Coordinates(board); Over(board, preview != null ? "A line of the solution (click the board to leave)" : $"White mates in {moves}");
                Under(message, bad ? new Color(1f, 0.45f, 0.4f) : CookbookSkin.Text); Promote();
            }
            float margin = 12f * scale, top = margin + 40f * scale, width = Screen.width - right - margin; panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            GUILayout.BeginArea(panelRect); scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none); GUILayout.BeginVertical(panelStyle);
            GUILayout.Label("Chess problems", titleStyle);
            int to = GUILayout.SelectionGrid((int)page, PageNames, 2, buttonStyle); if (to != (int)page) { page = (Page)to; promotions.Clear(); }
            if (page == Page.Knight) KnightPanel(); else if (composing) ComposerPanel(); else ProblemPanel();
            GUILayout.EndVertical(); GUILayout.EndScrollView(); GUILayout.EndArea();
        }

        void Promote()
        {
            if (promotions.Count == 0) return;
            var cell = Gui(Cell(board, promotions[0].To)); float w = 74f * scale, h = 30f * scale;
            float x = Mathf.Clamp(cell.center.x - w * 2f, left, right - w * 4f);
            foreach (var m in promotions.ToArray())
            {
                if (GUI.Button(new Rect(x, cell.yMax + 2f, w - 3f, h), Piece.Name(m.Promotion), buttonStyle)) Play(m);
                x += w;
            }
        }

        void ProblemPanel()
        {
            GUILayout.Label("A problem has one solution only. Every one here was invented by this program.", smallStyle);
            int n = GUILayout.SelectionGrid(moves - 1, MoveNames, 3, buttonStyle) + 1; if (n != moves) Load(n, index[n]);
            var list = List(moves); bool stored = list[index[moves]] == problem.Fen;
            GUILayout.Label(stored ? $"STORED PROBLEM {index[moves] + 1} OF {list.Length}" : $"COMPOSED JUST NOW (SEED {problem.Seed})", headerStyle);
            GUILayout.BeginHorizontal(); if (GUILayout.Button("Next (N)", buttonStyle)) Next(); if (GUILayout.Button("Compose a new one (C)", buttonStyle)) ComposeNow(); GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal(); if (GUILayout.Button("Hint (I)", buttonStyle)) Hint(); if (GUILayout.Button("Back (Z)", buttonStyle)) Back(); if (GUILayout.Button(solution ? "Hide (S)" : "Solution (S)", buttonStyle)) ShowSolution(); GUILayout.EndHorizontal();
            if (GUILayout.Button("Show me a tempting wrong move", buttonStyle)) Tempting();
            if (!solution && !session.Solved) { GUILayout.Label("Drag a white man. A wrong move gets the answer that refutes it.", smallStyle); return; }
            GUILayout.Label("WHY IT IS A GOOD ONE", headerStyle); GUILayout.Label($"{Num(problem.Beauty.Score)} points\n· " + string.Join("\n· ", problem.Beauty.Words()), labelStyle);
            if (!solution || tree == null) return;
            GUILayout.Label("SOLUTION (click a line to see it)", headerStyle);
            if (GUILayout.Button($"1. {tree.San}", rowStyle)) Show(tree.Move);
            if (!string.IsNullOrEmpty(threat)) GUILayout.Label(threat, smallStyle);
            for (int i = 0; i < tree.Next.Count; i++)
            {
                var reply = tree.Next[i]; if (reply.Next.Count == 0) continue; var then = reply.Next[0];
                if (GUILayout.Button($"      1... {reply.San}   2. {then.San}{(then.Next.Count > 0 ? open == i ? "  [-]" : "  [+]" : "")}", rowStyle)) { open = open == i ? -1 : i; Show(tree.Move, reply.Move, then.Move); }
                if (open == i)
                    foreach (var second_ in then.Next)
                        if (second_.Next.Count > 0 && GUILayout.Button($"              2... {second_.San}   3. {second_.Next[0].San}", rowStyle)) Show(tree.Move, reply.Move, then.Move, second_.Move, second_.Next[0].Move);
            }
        }

        void ComposerPanel()
        {
            int n = GUILayout.SelectionGrid(moves - 1, MoveNames, 3, buttonStyle) + 1; if (n != moves) { moves = n; ComposeNow(); }
            GUILayout.Label(composer.Done ? "THE COMPOSER HAS STOPPED" : "COMPOSING", headerStyle);
            GUILayout.Label("It moves a man, adds one or takes one away, and asks the solver how far that is from a single solution.", smallStyle);
            GUILayout.Label($"{Num(composer.Tried)} positions tried in {Num(spent)} s\n{Num(composer.Sound)} with exactly one key\n{Num(rate / 1000f)} thousand moves a second\nFresh starts: {composer.Restarts - 1}  ·  improvements: {improvements}", labelStyle);
            if (moves == 3 && !composer.Done) GUILayout.Label("Mate in three is slow to invent: give it a minute.", smallStyle);
            GUILayout.BeginHorizontal();
            GUI.enabled = composer.Best != null; if (GUILayout.Button("Play the best one", buttonStyle)) PlayBest(); GUI.enabled = true;
            if (!composer.Done) { if (GUILayout.Button("Stop", buttonStyle)) StopComposing(); } else if (GUILayout.Button("Another (C)", buttonStyle)) ComposeNow();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Back to the stored ones", buttonStyle)) LeaveComposer();
            if (composer.Best == null) return;
            GUILayout.Label("WHAT IS BEAUTIFUL IN THE BEST", headerStyle); GUILayout.Label("· " + string.Join("\n· ", composer.Best.Beauty.Words()), labelStyle);
        }

        void KnightWords()
        {
            Coordinates(board); Over(board, tour != null ? $"Knight's tour: square {(int)tourStep + 1} of 64" : "How many jumps to each square?");
            var closed = Knight.Closed(field);
            for (int i = 0; i < 64; i++)
            {
                string text = tour != null ? null : far[i] > 0 && field[i] <= Knight.Free ? far[i].ToString() : null;
                if (tour != null) for (int k = 0; k <= (int)tourStep; k++) if (tour[k] == i && k < (int)tourStep) text = (k + 1).ToString();
                if (text != null) GUI.Label(Gui(Cell(board, i)), text, numberStyle);
            }
            if (tour != null) Under("It always jumps to the square with the fewest ways on.", CookbookSkin.Text);
            else if (hover >= 0 && far[hover] > 0) Under($"{Square.Name(hover)}: {far[hover]} {(far[hover] == 1 ? "jump" : "jumps")}", CookbookSkin.Text);
            else if (hover >= 0 && far[hover] < 0) Under(closed[hover] ? $"{Square.Name(hover)} is closed." : $"{Square.Name(hover)} cannot be reached.", CookbookSkin.Text);
        }

        void KnightPanel()
        {
            GUILayout.Label("A lone knight. The number on a square is the fewest jumps to it: breadth first search. Point at a square to see one shortest way.", smallStyle);
            GUILayout.Label("MOUSE", headerStyle);
            GUILayout.Label("Drag the knight. Click a square to change it: blocked, black bishop, rook, queen, empty again. Red stripes are attacked. A guard can be taken only if no other guard defends it, and guards never move.", smallStyle);
            int reached = 0, most = 0; long total = 0; foreach (int f in far) if (f > 0) { reached++; total += f; most = Mathf.Max(most, f); }
            GUILayout.Label($"From {Square.Name(knight)}: {reached} squares reached, {(reached == 0 ? "0" : (total / (float)reached).ToString("0.0", CultureInfo.InvariantCulture))} jumps on average, at most {most}.", labelStyle);
            GUILayout.BeginHorizontal(); if (GUILayout.Button("Clear the board", buttonStyle)) ClearBoard(); if (GUILayout.Button("An example", buttonStyle)) { tour = null; Sample(); } GUILayout.EndHorizontal();
            GUILayout.Label("KNIGHT'S TOUR", headerStyle);
            GUILayout.Label("Visit all 64 squares once. Warnsdorff's rule of 1823: always go where there are fewest ways on. If that gets stuck, go back and try the next.", smallStyle);
            if (GUILayout.Button(tour == null ? "Tour from here (T)" : "Another tour (T)", buttonStyle)) StartTour();
            if (tour != null && GUILayout.Button("Stop the tour", buttonStyle)) StopTour();
        }

        static string Num(float n) => n.ToString("#,0", CultureInfo.InvariantCulture);

        void BuildStyles(float s)
        {
            if (panelStyle != null && Mathf.Approximately(s, stylesScale)) return; stylesScale = s;
            panelStyle = CookbookSkin.PanelStyle(s, Mathf.RoundToInt(16 * s)); titleStyle = Label(24, s, FontStyle.Bold, Color.white); headerStyle = Label(13, s, FontStyle.Bold, CookbookSkin.Accent); labelStyle = Label(13, s, FontStyle.Normal, CookbookSkin.Text); smallStyle = Label(12, s, FontStyle.Normal, CookbookSkin.MutedText);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(12.5f, s), fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset(3, 3, 5, 5) };
            rowStyle = new GUIStyle(buttonStyle) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 4, 3, 3) };
            boardTitle = Label(19, s, FontStyle.Bold, Color.white); boardTitle.alignment = TextAnchor.LowerCenter; boardTitle.wordWrap = false;
            message_ = Label(16, s, FontStyle.Bold, CookbookSkin.Text); message_.alignment = TextAnchor.UpperCenter;
            coordStyle = Label(12, s, FontStyle.Normal, CookbookSkin.MutedText); coordStyle.alignment = TextAnchor.MiddleCenter; coordStyle.padding = new RectOffset();
            numberStyle = Label(20, s, FontStyle.Bold, new Color(0.08f, 0.08f, 0.12f)); numberStyle.alignment = TextAnchor.MiddleCenter;
        }

        static GUIStyle Label(float size, float s, FontStyle style, Color color) => new GUIStyle(GUI.skin.label) { fontSize = OverlayScale.Font(size, s), fontStyle = style, wordWrap = true, normal = { textColor = color } };

        // ---------------------------------------------------------------- AI debug label

        public Vector3 LabelPosition => cam == null ? Vector3.zero : cam.ScreenToWorldPoint(new Vector3(board.center.x, board.y + board.height * 0.02f, 5f));

        public string DebugLabel
        {
            get
            {
                if (session == null || page == Page.Knight) return null;
                if (composing) return composer.Done ? null : $"Composer: {composer.Trying}";
                Threat(); return string.IsNullOrEmpty(threat) ? null : $"After the key: {char.ToLowerInvariant(threat[0])}{threat.Substring(1)}";
            }
        }
    }
}
