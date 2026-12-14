// Miguel Rodríguez Gallego
using System;

namespace AICookbook.Chess
{
    /// <summary>
    ///     Static score of a position in centipawns (a pawn = 100), from the side to move's point of view.
    ///     <list type="bullet">
    ///         <item>material, plus a small bonus for the bishop pair</item>
    ///         <item>piece placement: knights and bishops like the centre, rooks the 7th rank, pawns advancing.
    ///               The tables are built from simple formulas (distance to the centre, rank) instead of typed numbers</item>
    ///         <item>the king hides in the corner while there is a lot of material, and walks to the centre in the endgame:
    ///               the two scores are blended by the game phase (how much non-pawn material is left)</item>
    ///         <item>pawn structure: doubled and isolated pawns cost points, passed pawns gain more as they advance</item>
    ///     </list>
    /// </summary>
    public static class Evaluation
    {
        public static readonly int[] Value = { 0, 100, 320, 330, 500, 900, 0 };

        const int BishopPair = 30;
        const int DoubledPawn = 12;
        const int IsolatedPawn = 10;
        static readonly int[] PassedPawn = { 0, 5, 10, 20, 35, 60, 100, 0 };
        static readonly int[] PawnAdvance = { 0, 0, 4, 8, 14, 24, 40, 0 };
        static readonly int[] PhaseWeight = { 0, 0, 1, 1, 2, 4, 0 };
        const int FullPhase = 24;

        /// <summary> [type][square] for white; black uses the square mirrored vertically. Middlegame and endgame </summary>
        static readonly int[][] Middlegame = new int[7][];
        static readonly int[][] Endgame = new int[7][];

        static Evaluation()
        {
            for (int type = 0; type < 7; type++)
            {
                Middlegame[type] = new int[64];
                Endgame[type] = new int[64];
            }
            for (int square = 0; square < 64; square++)
            {
                int file = Square.File(square), rank = Square.Rank(square);
                // 0 in the corners, 6 on the four central squares
                int centrality = 7 - (int)(Math.Abs(file - 3.5) + Math.Abs(rank - 3.5));
                bool centreFile = file == 3 || file == 4;

                int pawn = PawnAdvance[rank];
                Middlegame[Piece.Pawn][square] = pawn + (centreFile && (rank == 3 || rank == 4) ? 12 : 0) - (centreFile && rank == 1 ? 6 : 0);
                Endgame[Piece.Pawn][square] = pawn * 2;

                Middlegame[Piece.Knight][square] = Endgame[Piece.Knight][square] = centrality * 8 - 25;
                Middlegame[Piece.Bishop][square] = Endgame[Piece.Bishop][square] = centrality * 4 - 10 - (rank == 0 ? 8 : 0);

                int rook = (rank == 6 ? 15 : 0) + (centreFile ? 5 : 0);
                Middlegame[Piece.Rook][square] = rook;
                Endgame[Piece.Rook][square] = rank == 6 ? 10 : 0;

                Middlegame[Piece.Queen][square] = centrality * 2 - 5;
                Endgame[Piece.Queen][square] = centrality * 3 - 8;

                // King: safe behind its pawns on the first rank, near the corner; central in the endgame
                int shelter = rank == 0 ? (file == 1 || file == 2 || file == 6 ? 25 : file == 0 || file == 7 ? 15 : 0) : -15 * Math.Min(rank, 4);
                Middlegame[Piece.King][square] = shelter;
                Endgame[Piece.King][square] = centrality * 7 - 20;
            }
        }

        /// <summary> Score for the side to move: positive means it is better </summary>
        public static int Evaluate(Position position)
        {
            int middlegame = 0, endgame = 0, phase = 0;
            int whiteBishops = 0, blackBishops = 0;
            Span<int> whitePawnFiles = stackalloc int[8];
            Span<int> blackPawnFiles = stackalloc int[8];
            int[] board = position.Board;

            for (int square = 0; square < 64; square++)
            {
                int piece = board[square];
                if (piece == 0) continue;
                int type = Piece.Type(piece);
                phase += PhaseWeight[type];

                if (piece > 0)
                {
                    middlegame += Value[type] + Middlegame[type][square];
                    endgame += Value[type] + Endgame[type][square];
                    if (type == Piece.Bishop) whiteBishops++;
                    else if (type == Piece.Pawn) whitePawnFiles[Square.File(square)]++;
                }
                else
                {
                    int mirrored = square ^ 56; // same file, rank seen from black's side
                    middlegame -= Value[type] + Middlegame[type][mirrored];
                    endgame -= Value[type] + Endgame[type][mirrored];
                    if (type == Piece.Bishop) blackBishops++;
                    else if (type == Piece.Pawn) blackPawnFiles[Square.File(square)]++;
                }
            }

            int structure = 0;
            if (whiteBishops >= 2) structure += BishopPair;
            if (blackBishops >= 2) structure -= BishopPair;
            structure += PawnStructure(whitePawnFiles, blackPawnFiles);

            // passed pawns: no enemy pawn in front on the same or the neighbouring files
            int passed = 0;
            for (int square = 0; square < 64; square++)
            {
                int piece = board[square];
                if (Piece.Type(piece) != Piece.Pawn) continue;
                if (IsPassed(board, square, Piece.Colour(piece)))
                    passed += piece > 0 ? PassedPawn[Square.Rank(square)] : -PassedPawn[7 - Square.Rank(square)];
            }

            phase = Math.Min(phase, FullPhase);
            int score = (middlegame * phase + (endgame + passed) * (FullPhase - phase)) / FullPhase + passed / 2 + structure;
            return score * position.SideToMove;
        }

        static int PawnStructure(Span<int> white, Span<int> black)
        {
            int score = 0;
            for (int file = 0; file < 8; file++)
            {
                if (white[file] > 1) score -= DoubledPawn * (white[file] - 1);
                if (black[file] > 1) score += DoubledPawn * (black[file] - 1);
                bool whiteNeighbours = (file > 0 && white[file - 1] > 0) || (file < 7 && white[file + 1] > 0);
                bool blackNeighbours = (file > 0 && black[file - 1] > 0) || (file < 7 && black[file + 1] > 0);
                if (white[file] > 0 && !whiteNeighbours) score -= IsolatedPawn * white[file];
                if (black[file] > 0 && !blackNeighbours) score += IsolatedPawn * black[file];
            }
            return score;
        }

        static bool IsPassed(int[] board, int square, int colour)
        {
            int file = Square.File(square), rank = Square.Rank(square);
            int enemyPawn = -Piece.Pawn * colour;
            for (int r = rank + colour; r >= 0 && r < 8; r += colour)
                for (int f = Math.Max(0, file - 1); f <= Math.Min(7, file + 1); f++)
                    if (board[Square.At(f, r)] == enemyPawn) return false;
            return true;
        }
    }
}
