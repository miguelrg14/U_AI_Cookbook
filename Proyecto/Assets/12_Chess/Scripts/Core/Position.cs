// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Text;

namespace AICookbook.Chess
{
    public enum GameResult { Playing, Checkmate, Stalemate, FiftyMoves, Repetition, InsufficientMaterial }

    /// <summary>
    ///     A chess position with all the rules: move generation (castling, en passant, promotion), check, the end of
    ///     the game, FEN and algebraic notation. Moves are made and unmade in place, which is what a search needs.
    ///     Each position carries a Zobrist hash (one random number per piece and square, XOR-ed together and
    ///     updated move by move) used for repetitions and by the engine's transposition table.
    /// </summary>
    public class Position
    {
        public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

        public const int WhiteKingSide = 1, WhiteQueenSide = 2, BlackKingSide = 4, BlackQueenSide = 8;

        public readonly int[] Board = new int[64];
        public int SideToMove { get; private set; } = Piece.White;
        public int CastlingRights { get; private set; }
        /// <summary> Square a pawn can capture en passant onto, or -1 </summary>
        public int EnPassantSquare { get; private set; } = -1;
        /// <summary> Moves since the last capture or pawn move (fifty-move rule) </summary>
        public int HalfmoveClock { get; private set; }
        public int FullmoveNumber { get; private set; } = 1;
        public ulong Hash { get; private set; }

        readonly int[] kingSquare = new int[2];
        readonly List<Undo> undos = new List<Undo>(256);
        /// <summary> Hash of every position of the game so far, for repetitions </summary>
        readonly List<ulong> hashes = new List<ulong>(256);

        struct Undo
        {
            public Move Move;
            public int Captured;
            public int CastlingRights;
            public int EnPassantSquare;
            public int HalfmoveClock;
            public ulong Hash;
        }

        public Position() : this(StartFen) { }
        public Position(string fen) => LoadFen(fen);

        public int KingSquare(int colour) => kingSquare[colour == Piece.White ? 0 : 1];
        public int Ply => undos.Count;
        public Move LastMove => undos.Count > 0 ? undos[undos.Count - 1].Move : Move.None;

        public Position Clone()
        {
            var copy = new Position(ToFen());
            // keep the history so the copy still sees repetitions
            copy.hashes.Clear();
            copy.hashes.AddRange(hashes);
            return copy;
        }

        /// <summary> Puts these pieces on the board without going through FEN (for composing problems): no castling, no en passant </summary>
        public void Set(int[] board, int sideToMove)
        {
            Array.Copy(board, Board, 64);
            for (int i = 0; i < 64; i++)
                if (Piece.Type(Board[i]) == Piece.King) kingSquare[Board[i] > 0 ? 0 : 1] = i;
            SideToMove = sideToMove;
            CastlingRights = 0;
            EnPassantSquare = -1;
            HalfmoveClock = 0;
            FullmoveNumber = 1;
            Hash = ComputeHash();
            undos.Clear();
            hashes.Clear();
            hashes.Add(Hash);
        }

        // ---------------------------------------------------------------- making moves

        public void MakeMove(Move move)
        {
            int us = SideToMove;
            int piece = Board[move.From];
            int captureSquare = move.Flag == Move.EnPassant ? move.To - 8 * us : move.To;
            int captured = Board[captureSquare];

            undos.Add(new Undo
            {
                Move = move, Captured = captured, CastlingRights = CastlingRights,
                EnPassantSquare = EnPassantSquare, HalfmoveClock = HalfmoveClock, Hash = Hash,
            });

            if (EnPassantSquare >= 0) Hash ^= Zobrist.EnPassant[Square.File(EnPassantSquare)];
            Hash ^= Zobrist.Castling[CastlingRights];

            if (captured != 0) Remove(captureSquare);
            Remove(move.From);
            Put(move.To, move.Promotion != 0 ? move.Promotion * us : piece);

            if (move.Flag == Move.Castle)
            {
                bool kingSide = move.To > move.From;
                int rookFrom = kingSide ? move.From + 3 : move.From - 4;
                int rookTo = kingSide ? move.From + 1 : move.From - 1;
                int rook = Board[rookFrom];
                Remove(rookFrom);
                Put(rookTo, rook);
            }
            if (Piece.Type(piece) == Piece.King) kingSquare[us == Piece.White ? 0 : 1] = move.To;

            CastlingRights &= CastlingMask[move.From] & CastlingMask[move.To];
            EnPassantSquare = move.Flag == Move.DoublePush ? move.From + 8 * us : -1;
            HalfmoveClock = Piece.Type(piece) == Piece.Pawn || captured != 0 ? 0 : HalfmoveClock + 1;
            if (us == Piece.Black) FullmoveNumber++;
            SideToMove = -us;

            if (EnPassantSquare >= 0) Hash ^= Zobrist.EnPassant[Square.File(EnPassantSquare)];
            Hash ^= Zobrist.Castling[CastlingRights];
            Hash ^= Zobrist.Side;
            hashes.Add(Hash);
        }

        public void UnmakeMove()
        {
            Undo undo = undos[undos.Count - 1];
            undos.RemoveAt(undos.Count - 1);
            hashes.RemoveAt(hashes.Count - 1);
            Move move = undo.Move;

            SideToMove = -SideToMove;
            int us = SideToMove;
            if (us == Piece.Black) FullmoveNumber--;

            int piece = move.Promotion != 0 ? Piece.Pawn * us : Board[move.To];
            Board[move.To] = 0;
            Board[move.From] = piece;
            if (undo.Captured != 0)
                Board[move.Flag == Move.EnPassant ? move.To - 8 * us : move.To] = undo.Captured;

            if (move.Flag == Move.Castle)
            {
                bool kingSide = move.To > move.From;
                int rookFrom = kingSide ? move.From + 3 : move.From - 4;
                int rookTo = kingSide ? move.From + 1 : move.From - 1;
                Board[rookFrom] = Board[rookTo];
                Board[rookTo] = 0;
            }
            if (Piece.Type(piece) == Piece.King) kingSquare[us == Piece.White ? 0 : 1] = move.From;

            CastlingRights = undo.CastlingRights;
            EnPassantSquare = undo.EnPassantSquare;
            HalfmoveClock = undo.HalfmoveClock;
            Hash = undo.Hash;
        }

        /// <summary> Passes the turn (used only by tests and analysis, never in a real game) </summary>
        public void MakeNullMove()
        {
            undos.Add(new Undo { Move = Move.None, CastlingRights = CastlingRights, EnPassantSquare = EnPassantSquare, HalfmoveClock = HalfmoveClock, Hash = Hash });
            if (EnPassantSquare >= 0) Hash ^= Zobrist.EnPassant[Square.File(EnPassantSquare)];
            EnPassantSquare = -1;
            SideToMove = -SideToMove;
            Hash ^= Zobrist.Side;
            hashes.Add(Hash);
        }

        public void UnmakeNullMove()
        {
            Undo undo = undos[undos.Count - 1];
            undos.RemoveAt(undos.Count - 1);
            hashes.RemoveAt(hashes.Count - 1);
            SideToMove = -SideToMove;
            EnPassantSquare = undo.EnPassantSquare;
            Hash = undo.Hash;
        }

        void Put(int square, int piece)
        {
            Board[square] = piece;
            Hash ^= Zobrist.Piece(piece, square);
        }

        void Remove(int square)
        {
            Hash ^= Zobrist.Piece(Board[square], square);
            Board[square] = 0;
        }

        /// <summary> Castling rights kept when a piece moves from or to each square (a rook or king moved or was taken) </summary>
        static readonly int[] CastlingMask = BuildCastlingMask();

        static int[] BuildCastlingMask()
        {
            var mask = new int[64];
            for (int i = 0; i < 64; i++) mask[i] = 15;
            mask[0] = ~WhiteQueenSide & 15;
            mask[7] = ~WhiteKingSide & 15;
            mask[4] = ~(WhiteKingSide | WhiteQueenSide) & 15;
            mask[56] = ~BlackQueenSide & 15;
            mask[63] = ~BlackKingSide & 15;
            mask[60] = ~(BlackKingSide | BlackQueenSide) & 15;
            return mask;
        }

        // ---------------------------------------------------------------- move generation

        /// <summary>
        ///     Pseudo-legal moves: they follow how pieces move but may leave the own king in check.
        ///     <paramref name="capturesOnly"/> gives captures and queen promotions (for the quiescence search).
        /// </summary>
        public void GenerateMoves(List<Move> moves, bool capturesOnly = false)
        {
            moves.Clear();
            int us = SideToMove;
            for (int from = 0; from < 64; from++)
            {
                int piece = Board[from];
                if (piece == 0 || Piece.Colour(piece) != us) continue;

                switch (Piece.Type(piece))
                {
                    case Piece.Pawn: PawnMoves(moves, from, us, capturesOnly); break;
                    case Piece.Knight: StepMoves(moves, from, us, Attacks.Knight[from], capturesOnly); break;
                    case Piece.King:
                        StepMoves(moves, from, us, Attacks.King[from], capturesOnly);
                        if (!capturesOnly) CastlingMoves(moves, from, us);
                        break;
                    case Piece.Bishop: SlideMoves(moves, from, us, 4, 8, capturesOnly); break;
                    case Piece.Rook: SlideMoves(moves, from, us, 0, 4, capturesOnly); break;
                    case Piece.Queen: SlideMoves(moves, from, us, 0, 8, capturesOnly); break;
                }
            }
        }

        void PawnMoves(List<Move> moves, int from, int us, bool capturesOnly)
        {
            int forward = 8 * us;
            int rank = Square.Rank(from), file = Square.File(from);
            int startRank = us == Piece.White ? 1 : 6;
            int lastRank = us == Piece.White ? 7 : 0;

            int one = from + forward;
            if (Board[one] == 0)
            {
                if (Square.Rank(one) == lastRank) AddPromotions(moves, from, one, capturesOnly);
                else if (!capturesOnly)
                {
                    moves.Add(new Move(from, one));
                    int two = one + forward;
                    if (rank == startRank && Board[two] == 0) moves.Add(new Move(from, two, Move.DoublePush));
                }
            }

            for (int side = -1; side <= 1; side += 2)
            {
                int targetFile = file + side;
                if (targetFile < 0 || targetFile > 7) continue;
                int to = one + side;
                int target = Board[to];
                if (target != 0 && Piece.Colour(target) == -us)
                {
                    if (Square.Rank(to) == lastRank) AddPromotions(moves, from, to, false);
                    else moves.Add(new Move(from, to));
                }
                else if (to == EnPassantSquare)
                    moves.Add(new Move(from, to, Move.EnPassant));
            }
        }

        static void AddPromotions(List<Move> moves, int from, int to, bool queenOnly)
        {
            moves.Add(new Move(from, to, Move.Normal, Piece.Queen));
            if (queenOnly) return;
            moves.Add(new Move(from, to, Move.Normal, Piece.Knight));
            moves.Add(new Move(from, to, Move.Normal, Piece.Rook));
            moves.Add(new Move(from, to, Move.Normal, Piece.Bishop));
        }

        void StepMoves(List<Move> moves, int from, int us, int[] targets, bool capturesOnly)
        {
            foreach (int to in targets)
            {
                int target = Board[to];
                if (target == 0) { if (!capturesOnly) moves.Add(new Move(from, to)); }
                else if (Piece.Colour(target) != us) moves.Add(new Move(from, to));
            }
        }

        void SlideMoves(List<Move> moves, int from, int us, int firstDirection, int lastDirection, bool capturesOnly)
        {
            for (int d = firstDirection; d < lastDirection; d++)
            {
                foreach (int to in Attacks.Rays[from][d])
                {
                    int target = Board[to];
                    if (target == 0)
                    {
                        if (!capturesOnly) moves.Add(new Move(from, to));
                        continue;
                    }
                    if (Piece.Colour(target) != us) moves.Add(new Move(from, to));
                    break;
                }
            }
        }

        void CastlingMoves(List<Move> moves, int from, int us)
        {
            int home = us == Piece.White ? 4 : 60;
            if (from != home || IsAttacked(home, -us)) return;
            int kingSide = us == Piece.White ? WhiteKingSide : BlackKingSide;
            int queenSide = us == Piece.White ? WhiteQueenSide : BlackQueenSide;

            if ((CastlingRights & kingSide) != 0 && Board[home + 1] == 0 && Board[home + 2] == 0 &&
                !IsAttacked(home + 1, -us) && !IsAttacked(home + 2, -us))
                moves.Add(new Move(home, home + 2, Move.Castle));
            if ((CastlingRights & queenSide) != 0 && Board[home - 1] == 0 && Board[home - 2] == 0 && Board[home - 3] == 0 &&
                !IsAttacked(home - 1, -us) && !IsAttacked(home - 2, -us))
                moves.Add(new Move(home, home - 2, Move.Castle));
        }

        /// <summary> True if a piece of colour <paramref name="by"/> attacks <paramref name="square"/> </summary>
        public bool IsAttacked(int square, int by)
        {
            // pawns of colour 'by' attack diagonally forward, so look one rank behind the square from their side
            int pawnRank = Square.Rank(square) - by;
            if (pawnRank >= 0 && pawnRank < 8)
            {
                int file = Square.File(square);
                if (file > 0 && Board[Square.At(file - 1, pawnRank)] == Piece.Pawn * by) return true;
                if (file < 7 && Board[Square.At(file + 1, pawnRank)] == Piece.Pawn * by) return true;
            }
            foreach (int from in Attacks.Knight[square]) if (Board[from] == Piece.Knight * by) return true;
            foreach (int from in Attacks.King[square]) if (Board[from] == Piece.King * by) return true;

            for (int d = 0; d < 8; d++)
            {
                int straightSlider = d < 4 ? Piece.Rook * by : Piece.Bishop * by;
                foreach (int from in Attacks.Rays[square][d])
                {
                    int piece = Board[from];
                    if (piece == 0) continue;
                    if (piece == straightSlider || piece == Piece.Queen * by) return true;
                    break;
                }
            }
            return false;
        }

        public bool InCheck() => IsAttacked(KingSquare(SideToMove), -SideToMove);

        /// <summary> True if the side that just moved left its own king attacked (the move was illegal) </summary>
        public bool LeftKingInCheck() => IsAttacked(KingSquare(-SideToMove), SideToMove);

        public List<Move> LegalMoves()
        {
            var pseudo = new List<Move>(64);
            GenerateMoves(pseudo);
            var legal = new List<Move>(pseudo.Count);
            foreach (Move move in pseudo)
            {
                MakeMove(move);
                if (!LeftKingInCheck()) legal.Add(move);
                UnmakeMove();
            }
            return legal;
        }

        // ---------------------------------------------------------------- end of the game

        public GameResult Result()
        {
            if (LegalMoves().Count == 0) return InCheck() ? GameResult.Checkmate : GameResult.Stalemate;
            if (HalfmoveClock >= 100) return GameResult.FiftyMoves;
            if (RepetitionCount() >= 3) return GameResult.Repetition;
            if (InsufficientMaterial()) return GameResult.InsufficientMaterial;
            return GameResult.Playing;
        }

        /// <summary> How many times the current position has appeared (same side to move, rights and pieces) </summary>
        public int RepetitionCount()
        {
            int count = 1;
            int last = hashes.Count - 1;
            for (int i = last - 2; i >= 0 && i >= last - HalfmoveClock; i -= 2)
                if (hashes[i] == Hash) count++;
            return count;
        }

        /// <summary> The position appeared before since the last irreversible move (the search treats it as a draw) </summary>
        public bool IsRepetition()
        {
            int last = hashes.Count - 1;
            for (int i = last - 2; i >= 0 && i >= last - HalfmoveClock; i -= 2)
                if (hashes[i] == Hash) return true;
            return false;
        }

        /// <summary> Only kings, or a king and a single knight or bishop against a king: nobody can mate </summary>
        public bool InsufficientMaterial()
        {
            int minors = 0;
            foreach (int piece in Board)
            {
                switch (Piece.Type(piece))
                {
                    case Piece.Pawn: case Piece.Rook: case Piece.Queen: return false;
                    case Piece.Knight: case Piece.Bishop: minors++; break;
                }
            }
            return minors <= 1;
        }

        // ---------------------------------------------------------------- notation

        /// <summary> Standard algebraic notation of a legal move in this position: Nf3, exd5, O-O, e8=Q+, Qh7# </summary>
        public string ToSan(Move move)
        {
            int piece = Board[move.From];
            int type = Piece.Type(piece);
            var san = new StringBuilder();

            if (move.Flag == Move.Castle)
                san.Append(move.To > move.From ? "O-O" : "O-O-O");
            else
            {
                bool capture = Board[move.To] != 0 || move.Flag == Move.EnPassant;
                if (type == Piece.Pawn)
                {
                    if (capture) san.Append((char)('a' + Square.File(move.From)));
                }
                else
                {
                    san.Append(Piece.Letter(type));
                    // another piece of the same kind can reach the same square: say which one
                    bool sameFile = false, sameRank = false, ambiguous = false;
                    foreach (Move other in LegalMoves())
                    {
                        if (other.To != move.To || other.From == move.From || Board[other.From] != piece) continue;
                        ambiguous = true;
                        if (Square.File(other.From) == Square.File(move.From)) sameFile = true;
                        if (Square.Rank(other.From) == Square.Rank(move.From)) sameRank = true;
                    }
                    if (ambiguous)
                    {
                        if (!sameFile) san.Append((char)('a' + Square.File(move.From)));
                        else if (!sameRank) san.Append((char)('1' + Square.Rank(move.From)));
                        else san.Append(Square.Name(move.From));
                    }
                }
                if (capture) san.Append('x');
                san.Append(Square.Name(move.To));
                if (move.Promotion != 0) san.Append('=').Append(Piece.Letter(move.Promotion));
            }

            MakeMove(move);
            if (InCheck()) san.Append(LegalMoves().Count == 0 ? '#' : '+');
            UnmakeMove();
            return san.ToString();
        }

        /// <summary> The legal move written as e2e4 / e7e8q, or <see cref="Move.None"/> </summary>
        public Move ParseUci(string text)
        {
            foreach (Move move in LegalMoves())
                if (move.Uci == text) return move;
            return Move.None;
        }

        // ---------------------------------------------------------------- FEN

        public void LoadFen(string fen)
        {
            string[] parts = fen.Trim().Split(' ');
            Array.Clear(Board, 0, 64);
            int rank = 7, file = 0;
            foreach (char c in parts[0])
            {
                if (c == '/') { rank--; file = 0; }
                else if (char.IsDigit(c)) file += c - '0';
                else
                {
                    int type = " PNBRQK".IndexOf(char.ToUpperInvariant(c));
                    if (type <= 0) throw new FormatException($"Bad piece '{c}' in FEN");
                    int piece = char.IsUpper(c) ? type : -type;
                    Board[Square.At(file, rank)] = piece;
                    if (type == Piece.King) kingSquare[piece > 0 ? 0 : 1] = Square.At(file, rank);
                    file++;
                }
            }

            SideToMove = parts.Length > 1 && parts[1] == "b" ? Piece.Black : Piece.White;
            CastlingRights = 0;
            if (parts.Length > 2)
            {
                if (parts[2].Contains("K")) CastlingRights |= WhiteKingSide;
                if (parts[2].Contains("Q")) CastlingRights |= WhiteQueenSide;
                if (parts[2].Contains("k")) CastlingRights |= BlackKingSide;
                if (parts[2].Contains("q")) CastlingRights |= BlackQueenSide;
            }
            EnPassantSquare = parts.Length > 3 ? Square.Parse(parts[3]) : -1;
            HalfmoveClock = parts.Length > 4 ? int.Parse(parts[4]) : 0;
            FullmoveNumber = parts.Length > 5 ? int.Parse(parts[5]) : 1;

            Hash = ComputeHash();
            undos.Clear();
            hashes.Clear();
            hashes.Add(Hash);
        }

        public string ToFen()
        {
            var fen = new StringBuilder();
            for (int rank = 7; rank >= 0; rank--)
            {
                int empty = 0;
                for (int file = 0; file < 8; file++)
                {
                    int piece = Board[Square.At(file, rank)];
                    if (piece == 0) { empty++; continue; }
                    if (empty > 0) { fen.Append(empty); empty = 0; }
                    char letter = Piece.Letter(Piece.Type(piece));
                    fen.Append(piece > 0 ? letter : char.ToLowerInvariant(letter));
                }
                if (empty > 0) fen.Append(empty);
                if (rank > 0) fen.Append('/');
            }
            fen.Append(SideToMove == Piece.White ? " w " : " b ");
            string castling = (CastlingRights & WhiteKingSide) != 0 ? "K" : "";
            if ((CastlingRights & WhiteQueenSide) != 0) castling += "Q";
            if ((CastlingRights & BlackKingSide) != 0) castling += "k";
            if ((CastlingRights & BlackQueenSide) != 0) castling += "q";
            fen.Append(castling.Length > 0 ? castling : "-");
            fen.Append(' ').Append(EnPassantSquare >= 0 ? Square.Name(EnPassantSquare) : "-");
            fen.Append(' ').Append(HalfmoveClock).Append(' ').Append(FullmoveNumber);
            return fen.ToString();
        }

        /// <summary> Hash computed from scratch (the incremental one must always match it) </summary>
        public ulong ComputeHash()
        {
            ulong hash = 0;
            for (int square = 0; square < 64; square++)
                if (Board[square] != 0) hash ^= Zobrist.Piece(Board[square], square);
            hash ^= Zobrist.Castling[CastlingRights];
            if (EnPassantSquare >= 0) hash ^= Zobrist.EnPassant[Square.File(EnPassantSquare)];
            if (SideToMove == Piece.Black) hash ^= Zobrist.Side;
            return hash;
        }

        /// <summary> Number of leaf positions <paramref name="depth"/> moves ahead: the standard test of a move generator </summary>
        public long Perft(int depth)
        {
            if (depth == 0) return 1;
            var moves = new List<Move>(64);
            GenerateMoves(moves);
            long total = 0;
            foreach (Move move in moves)
            {
                MakeMove(move);
                if (!LeftKingInCheck()) total += Perft(depth - 1);
                UnmakeMove();
            }
            return total;
        }
    }

    /// <summary> Squares each piece reaches from every square, computed once </summary>
    public static class Attacks
    {
        // declared first: static fields are initialised in order and BuildRays needs it
        static readonly (int file, int rank)[] Directions = { (0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, 1), (1, -1), (-1, -1) };

        public static readonly int[][] Knight = Steps(new[] { (1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2) });
        public static readonly int[][] King = Steps(new[] { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) });

        /// <summary> [square][direction]: squares in that direction, nearest first. 0-3 straight, 4-7 diagonal </summary>
        public static readonly int[][][] Rays = BuildRays();

        static int[][] Steps((int file, int rank)[] steps)
        {
            var table = new int[64][];
            for (int square = 0; square < 64; square++)
            {
                var targets = new List<int>();
                foreach (var (df, dr) in steps)
                {
                    int file = Square.File(square) + df, rank = Square.Rank(square) + dr;
                    if (file >= 0 && file < 8 && rank >= 0 && rank < 8) targets.Add(Square.At(file, rank));
                }
                table[square] = targets.ToArray();
            }
            return table;
        }

        static int[][][] BuildRays()
        {
            var rays = new int[64][][];
            for (int square = 0; square < 64; square++)
            {
                rays[square] = new int[8][];
                for (int d = 0; d < 8; d++)
                {
                    var ray = new List<int>();
                    int file = Square.File(square) + Directions[d].file, rank = Square.Rank(square) + Directions[d].rank;
                    while (file >= 0 && file < 8 && rank >= 0 && rank < 8)
                    {
                        ray.Add(Square.At(file, rank));
                        file += Directions[d].file;
                        rank += Directions[d].rank;
                    }
                    rays[square][d] = ray.ToArray();
                }
            }
            return rays;
        }
    }

    /// <summary> Random numbers for Zobrist hashing, fixed seed so hashes are the same on every run </summary>
    static class Zobrist
    {
        static readonly ulong[] Pieces = new ulong[13 * 64];
        public static readonly ulong[] Castling = new ulong[16];
        public static readonly ulong[] EnPassant = new ulong[8];
        public static readonly ulong Side;

        static Zobrist()
        {
            var random = new Random(31415);
            var bytes = new byte[8];
            ulong Next()
            {
                random.NextBytes(bytes);
                return BitConverter.ToUInt64(bytes, 0);
            }
            for (int i = 0; i < Pieces.Length; i++) Pieces[i] = Next();
            for (int i = 0; i < Castling.Length; i++) Castling[i] = Next();
            for (int i = 0; i < EnPassant.Length; i++) EnPassant[i] = Next();
            Side = Next();
        }

        public static ulong Piece(int piece, int square) => Pieces[(piece + 6) * 64 + square];
    }
}
