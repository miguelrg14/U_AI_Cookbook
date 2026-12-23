// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using AICookbook.Chess;

namespace AICookbook.ChessProblems
{
    /// <summary>
    ///     What composers like in a problem, as a number: a key that does not look like one, a sacrifice, more room for the
    ///     black king, several different mates and above all "model" mates, where every square is denied just once.
    ///     Worked out one black reply at a time. The weights are a matter of taste.
    /// </summary>
    public sealed class Beauty
    {
        public bool Quiet, Check, Capture, Promotion, Sacrifice, GivesFlight, TakesFlight;
        /// <summary> Different mating moves (mate in 1: the checks that do not mate), replies with two answers, different model mates </summary>
        public int Mates, Duals, Models, Men, BlackMen, Moves;
        public float Score;

        readonly Position p; readonly MateSolver solver; readonly Move key;
        readonly List<Move> replies = new List<Move>(), answers = new List<Move>(), second = new List<Move>(), lasts = new List<Move>();
        readonly HashSet<int> mates = new HashSet<int>(), models = new HashSet<int>();
        int next;

        public Beauty(Position p, int n, Move key, MateSolver solver)
        {
            this.p = p; this.solver = solver; this.key = key; Moves = n;
            foreach (int piece in p.Board) if (piece != 0) { Men++; if (piece < 0 && piece != -Piece.King) BlackMen++; }
            int type = Piece.Type(p.Board[key.From]);
            Capture = p.Board[key.To] != 0; Promotion = key.Promotion != 0;
            int flights = Flights(p);
            p.MakeMove(key);
            Check = p.InCheck(); GivesFlight = Flights(p) > flights; TakesFlight = Flights(p) < flights;
            solver.Legal(p, replies);
            if (type != Piece.Pawn && type != Piece.King) foreach (var r in replies) if (r.To == key.To) { Sacrifice = true; break; }
            p.UnmakeMove();
            Quiet = !Check && !Capture && !Promotion;
            if (n == 1) { replies.Clear(); Tries(flights); }
        }

        public static Beauty Of(Position p, int n, Move key, MateSolver solver) { var b = new Beauty(p, n, key, solver); while (!b.Step()) { } return b; }

        static int Code(Move m) => m.From | m.To << 6 | m.Promotion << 12;

        /// <summary> A mate in one has no defences to vary: what counts is how many moves look like the one </summary>
        void Tries(int flights)
        {
            var moves = new List<Move>(); solver.Legal(p, moves);
            foreach (var m in moves)
            {
                p.MakeMove(m);
                if (p.InCheck()) { if (solver.HasReply(p)) Mates++; else if (Model(p)) Models = 1; }
                p.UnmakeMove();
            }
            answers.Add(Move.None); Flight = flights;
        }

        int Flight;

        /// <summary> One more black reply; true when the score is ready </summary>
        public bool Step()
        {
            if (next < replies.Count)
            {
                p.MakeMove(key); p.MakeMove(replies[next++]);
                if (Moves == 2)
                {
                    solver.Keys(p, 1, answers);
                    foreach (var m in answers) Mate(m);
                }
                else
                {
                    int d = solver.Distance(p, Moves - 1);
                    solver.Keys(p, d, answers);
                    foreach (var m in answers) mates.Add(Code(m));
                    if (d == 1) foreach (var m in answers) Mate(m);
                    else if (answers.Count > 0) Deeper(answers[0]);
                }
                if (answers.Count > 1) Duals++;
                p.UnmakeMove(); p.UnmakeMove();
                if (next < replies.Count) return false;
            }
            if (Moves > 1) { Mates = mates.Count; Models = models.Count; }
            Score = Total();
            return true;
        }

        void Mate(Move m)
        {
            mates.Add(Code(m));
            p.MakeMove(m); if (Model(p)) models.Add(Code(m)); p.UnmakeMove();
        }

        // the mates that end the lines after White's second move
        void Deeper(Move m)
        {
            p.MakeMove(m); solver.Legal(p, second);
            foreach (var r in second)
            {
                p.MakeMove(r); solver.Keys(p, 1, lasts);
                foreach (var last in lasts) { p.MakeMove(last); if (Model(p)) models.Add(Code(last)); p.UnmakeMove(); }
                p.UnmakeMove();
            }
            p.UnmakeMove();
        }

        float Total()
        {
            float s = Capture ? -20 : 0;
            if (Promotion) s -= 6;
            if (Moves == 1)
            {
                s += 3 * Math.Min(Mates, 8) + 8 * Math.Min(Flight, 3) + 12 * Models;
            }
            else
            {
                if (Quiet) s += 6;
                if (Check) s -= 20;
                if (Sacrifice) s += 14;
                if (GivesFlight) s += 8;
                if (TakesFlight) s -= 5;
                s += 6 * Math.Min(Mates, 6) + 4 * Math.Min(Models, 3) - 4 * Math.Min(Duals, 5);
            }
            s += 3 * Math.Min(BlackMen, 3);
            if (Men < 6) s -= 15;
            if (Men > 8) s -= 2 * (Men - 8);
            return s;
        }

        /// <summary> The good things about it, one line each </summary>
        public List<string> Words()
        {
            var w = new List<string>();
            if (Moves == 1)
            {
                w.Add($"{Mates} other checks that do not mate");
                if (Models > 0) w.Add("A model mate: every square denied just once");
            }
            else
            {
                if (Quiet) w.Add("A quiet key: no check, no capture");
                if (Check) w.Add("The key is a check (too obvious)");
                if (Sacrifice) w.Add("A sacrifice: the key man can be taken");
                if (GivesFlight) w.Add("The key gives the black king more room");
                if (TakesFlight) w.Add("The key takes a square from the black king");
                w.Add(Mates == 1 ? "One mating move only" : $"{Mates} different {(Moves == 2 ? "mates" : "second moves")}");
                if (Models > 0) w.Add(Models == 1 ? "One model mate (every square denied once)" : $"{Models} model mates (every square denied once)");
                if (Duals > 0) w.Add(Duals == 1 ? "One defence has two answers (a flaw)" : $"{Duals} defences have two answers (a flaw)");
            }
            if (Capture) w.Add("The key captures (too obvious)");
            if (Promotion) w.Add("The key promotes a pawn");
            w.Add($"{Men} men on the board");
            return w;
        }

        // ---------------------------------------------------------------- model mates

        /// <summary> Men of a colour that attack a square, as a set of the squares they stand on </summary>
        static ulong Attackers(int[] board, int square, int by)
        {
            ulong from = 0; int file = square & 7, rank = (square >> 3) - by;
            if (rank >= 0 && rank < 8)
            {
                if (file > 0 && board[rank * 8 + file - 1] == Piece.Pawn * by) from |= 1UL << rank * 8 + file - 1;
                if (file < 7 && board[rank * 8 + file + 1] == Piece.Pawn * by) from |= 1UL << rank * 8 + file + 1;
            }
            foreach (int s in Attacks.Knight[square]) if (board[s] == Piece.Knight * by) from |= 1UL << s;
            foreach (int s in Attacks.King[square]) if (board[s] == Piece.King * by) from |= 1UL << s;
            for (int d = 0; d < 8; d++)
                foreach (int s in Attacks.Rays[square][d])
                {
                    int piece = board[s]; if (piece == 0) continue;
                    if (piece == (d < 4 ? Piece.Rook : Piece.Bishop) * by || piece == Piece.Queen * by) from |= 1UL << s;
                    break;
                }
            return from;
        }

        /// <summary>
        ///     Black is mated. A model mate if the king's square and each neighbour is denied for exactly one reason, and every
        ///     white piece but the king and the pawns takes part.
        /// </summary>
        public static bool Model(Position p)
        {
            var board = p.Board; int king = p.KingSquare(Piece.Black); ulong part = 0; bool pure = true;
            board[king] = 0; // so that lines go through it
            for (int i = -1; i < Attacks.King[king].Length && pure; i++)
            {
                int s = i < 0 ? king : Attacks.King[king][i];
                ulong by = Attackers(board, s, Piece.White);
                if (i >= 0 && board[s] < 0) { pure = by == 0; continue; }
                pure = by != 0 && (by & (by - 1)) == 0;
                part |= by;
                if (board[s] > 0) part |= 1UL << s;
            }
            board[king] = -Piece.King;
            for (int s = 0; s < 64 && pure; s++)
                if (board[s] > Piece.Pawn && board[s] < Piece.King && (part & 1UL << s) == 0) pure = false;
            return pure;
        }

        public static int FlightCount(Position p) => Flights(p);

        static int Flights(Position p)
        {
            var board = p.Board; int king = p.KingSquare(Piece.Black), count = 0;
            board[king] = 0;
            foreach (int s in Attacks.King[king]) if (board[s] >= 0 && Attackers(board, s, Piece.White) == 0) count++;
            board[king] = -Piece.King;
            return count;
        }
    }
}
