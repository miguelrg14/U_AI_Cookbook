// Miguel Rodríguez Gallego
using AICookbook.Chess;

namespace AICookbook.ChessProblems
{
    /// <summary>
    ///     Which arrangements of men could stand on a board with White to move. These are necessary conditions, not a proof
    ///     that a game can lead there.
    /// </summary>
    public static class Legality
    {
        static readonly int[] Most = { 0, 8, 2, 2, 2, 1, 1 };

        public static bool Fits(int[] board)
        {
            for (int colour = -1; colour <= 1; colour += 2)
            {
                int kings = 0, light = 0, dark = 0, knights = 0, rooks = 0, queens = 0, pawns = 0;
                for (int i = 0; i < 64; i++)
                {
                    int piece = board[i] * colour; if (piece <= 0) continue;
                    switch (piece)
                    {
                        case Piece.King: kings++; break;
                        case Piece.Queen: queens++; break;
                        case Piece.Rook: rooks++; break;
                        case Piece.Knight: knights++; break;
                        case Piece.Bishop: if (((i & 7) + (i >> 3)) % 2 == 1) light++; else dark++; break;
                        default: pawns++; if (i < 8 || i >= 56) return false; break;
                    }
                }
                if (kings != 1 || light > 1 || dark > 1 || knights > Most[Piece.Knight] || rooks > Most[Piece.Rook] || queens > Most[Piece.Queen] || pawns > 8) return false;
            }
            return true;
        }

        /// <summary> Legal with White to move; <paramref name="p"/> is left holding the position when it is </summary>
        public static bool Legal(int[] board, Position p)
        {
            if (!Fits(board)) return false;
            p.Set(board, Piece.White);
            return !p.IsAttacked(p.KingSquare(Piece.Black), Piece.White) && !p.InCheck();
        }

        /// <summary> Doubled pawns mean captures: there cannot be more of those than enemy men missing </summary>
        static bool PawnsAddUp(int[] board)
        {
            for (int colour = -1; colour <= 1; colour += 2)
            {
                int captures = 0, enemies = 0;
                for (int file = 0; file < 8; file++)
                {
                    int here = 0;
                    for (int rank = 0; rank < 8; rank++) if (board[rank * 8 + file] == Piece.Pawn * colour) here++;
                    if (here > 1) captures += here - 1;
                }
                foreach (int piece in board) if (piece * colour < 0) enemies++;
                if (captures > 16 - enemies) return false;
            }
            return true;
        }

        /// <summary> White is to move, so Black has just moved: some black man can be put back where it came from </summary>
        public static bool HasLastMove(int[] board)
        {
            if (!PawnsAddUp(board)) return false;
            var p = new Position(); var back = new int[64];
            bool Undo(int from, int to, int taken)
            {
                System.Array.Copy(board, back, 64); back[from] = back[to]; back[to] = taken;
                if (!Fits(back) || !PawnsAddUp(back)) return false;
                p.Set(back, Piece.Black);
                return !p.IsAttacked(p.KingSquare(Piece.White), Piece.Black);
            }
            // the man at 'to' came from 'from', perhaps capturing something there
            bool Either(int from, int to)
            {
                for (int taken = Piece.Pawn; taken <= Piece.Queen; taken++) if (Undo(from, to, taken)) return true;
                return Undo(from, to, 0);
            }
            for (int to = 0; to < 64; to++)
            {
                int piece = board[to]; if (piece >= 0) continue;
                int type = -piece, rank = to >> 3, file = to & 7;
                if (type == Piece.Pawn)
                {
                    if (rank >= 6) continue;
                    if (board[to + 8] == 0 && Undo(to + 8, to, 0)) return true;
                    if (rank == 4 && board[to + 8] == 0 && board[to + 16] == 0 && Undo(to + 16, to, 0)) return true;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (file + side < 0 || file + side > 7 || board[to + 8 + side] != 0) continue;
                        for (int taken = Piece.Pawn; taken <= Piece.Queen; taken++) if (Undo(to + 8 + side, to, taken)) return true;
                    }
                }
                else if (type == Piece.Knight || type == Piece.King)
                {
                    foreach (int from in type == Piece.Knight ? Attacks.Knight[to] : Attacks.King[to]) if (board[from] == 0 && Either(from, to)) return true;
                }
                else
                {
                    for (int d = type == Piece.Bishop ? 4 : 0; d < (type == Piece.Rook ? 4 : 8); d++)
                        foreach (int from in Attacks.Rays[to][d])
                        {
                            if (board[from] != 0) break;
                            if (Either(from, to)) return true;
                        }
                }
            }
            return false;
        }
    }
}
