// Miguel Rodríguez Gallego
using System;

namespace AICookbook.Chess
{
    /// <summary>
    ///     Pieces are plain ints: the type (1 pawn ... 6 king) with the sign of its colour,
    ///     positive for white and negative for black. 0 is an empty square.
    /// </summary>
    public static class Piece
    {
        public const int None = 0, Pawn = 1, Knight = 2, Bishop = 3, Rook = 4, Queen = 5, King = 6;
        public const int White = 1, Black = -1;

        public static int Type(int piece) => piece < 0 ? -piece : piece;
        public static int Colour(int piece) => piece > 0 ? White : piece < 0 ? Black : 0;
        public static char Letter(int type) => " PNBRQK"[type];
        public static string Name(int type) => type switch
        {
            Pawn => "pawn", Knight => "knight", Bishop => "bishop", Rook => "rook", Queen => "queen", King => "king", _ => "",
        };
        public static string ColourName(int colour) => colour == White ? "White" : "Black";
    }

    /// <summary> Squares are 0..63: a1 = 0, h1 = 7, a8 = 56, h8 = 63 </summary>
    public static class Square
    {
        public static int File(int square) => square & 7;
        public static int Rank(int square) => square >> 3;
        public static int At(int file, int rank) => rank * 8 + file;
        public static string Name(int square) => $"{(char)('a' + File(square))}{(char)('1' + Rank(square))}";

        public static int Parse(string name)
        {
            if (name == null || name.Length != 2) return -1;
            int file = name[0] - 'a', rank = name[1] - '1';
            return file is >= 0 and < 8 && rank is >= 0 and < 8 ? At(file, rank) : -1;
        }
    }

    public readonly struct Move : IEquatable<Move>
    {
        public const int Normal = 0, DoublePush = 1, EnPassant = 2, Castle = 3;

        public readonly int From;
        public readonly int To;
        /// <summary> Piece type a pawn becomes, 0 if it is not a promotion </summary>
        public readonly int Promotion;
        public readonly int Flag;

        public Move(int from, int to, int flag = Normal, int promotion = 0)
        {
            From = from;
            To = to;
            Flag = flag;
            Promotion = promotion;
        }

        public static readonly Move None = default;
        public bool IsNone => From == To;

        /// <summary> Long algebraic notation, as engines write it: e2e4, e7e8q </summary>
        public string Uci => IsNone ? "-" : Square.Name(From) + Square.Name(To) +
                                            (Promotion != 0 ? char.ToLowerInvariant(Piece.Letter(Promotion)).ToString() : "");

        public bool Equals(Move other) => From == other.From && To == other.To && Promotion == other.Promotion;
        public override bool Equals(object obj) => obj is Move other && Equals(other);
        public override int GetHashCode() => From | (To << 6) | (Promotion << 12);
        public static bool operator ==(Move a, Move b) => a.Equals(b);
        public static bool operator !=(Move a, Move b) => !a.Equals(b);
        public override string ToString() => Uci;
    }
}
