// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.Chess
{
    /// <summary>
    ///     Main lines of well-known openings. Every position on the way is indexed by its hash, with the moves the
    ///     lines play from it; the engine picks one at random, so games between two engines don't repeat.
    /// </summary>
    public static class OpeningBook
    {
        /// <summary> Moves in long algebraic notation, from the starting position </summary>
        public static readonly (string name, string moves)[] Lines =
        {
            ("Ruy Lopez", "e2e4 e7e5 g1f3 b8c6 f1b5 a7a6 b5a4 g8f6 e1g1 f8e7 f1e1 b7b5 a4b3 d7d6 c2c3 e8g8"),
            ("Italian Game", "e2e4 e7e5 g1f3 b8c6 f1c4 f8c5 c2c3 g8f6 d2d3 d7d6 e1g1 e8g8"),
            ("Two Knights Defence", "e2e4 e7e5 g1f3 b8c6 f1c4 g8f6 d2d3 f8e7 e1g1 e8g8"),
            ("Scotch Game", "e2e4 e7e5 g1f3 b8c6 d2d4 e5d4 f3d4 g8f6 d4c6 b7c6"),
            ("Petrov Defence", "e2e4 e7e5 g1f3 g8f6 f3e5 d7d6 e5f3 f6e4 d2d4 d6d5"),
            ("Sicilian, Najdorf", "e2e4 c7c5 g1f3 d7d6 d2d4 c5d4 f3d4 g8f6 b1c3 a7a6 c1e3 e7e5 d4b3"),
            ("Sicilian, Sveshnikov", "e2e4 c7c5 g1f3 b8c6 d2d4 c5d4 f3d4 g8f6 b1c3 e7e5 d4b5 d7d6"),
            ("French Defence", "e2e4 e7e6 d2d4 d7d5 b1c3 g8f6 c1g5 f8e7 e4e5 f6d7 g5e7 d8e7"),
            ("Caro-Kann Defence", "e2e4 c7c6 d2d4 d7d5 b1c3 d5e4 c3e4 c8f5 e4g3 f5g6 h2h4 h7h6"),
            ("Queen's Gambit Declined", "d2d4 d7d5 c2c4 e7e6 b1c3 g8f6 c1g5 f8e7 e2e3 e8g8 g1f3 h7h6"),
            ("Slav Defence", "d2d4 d7d5 c2c4 c7c6 g1f3 g8f6 b1c3 d5c4 a2a4 c8f5 e2e3 e7e6"),
            ("Queen's Gambit Accepted", "d2d4 d7d5 c2c4 d5c4 g1f3 g8f6 e2e3 e7e6 f1c4 c7c5 e1g1 a7a6"),
            ("Nimzo-Indian Defence", "d2d4 g8f6 c2c4 e7e6 b1c3 f8b4 e2e3 e8g8 f1d3 d7d5 g1f3 c7c5"),
            ("King's Indian Defence", "d2d4 g8f6 c2c4 g7g6 b1c3 f8g7 e2e4 d7d6 g1f3 e8g8 f1e2 e7e5 e1g1 b8c6"),
            ("English Opening", "c2c4 e7e5 b1c3 g8f6 g1f3 b8c6 g2g3 d7d5 c4d5 f6d5 f1g2 d5b6"),
            ("Réti Opening", "g1f3 d7d5 g2g3 g8f6 f1g2 e7e6 e1g1 f8e7 d2d3 e8g8"),
            ("London System", "d2d4 d7d5 c1f4 g8f6 e2e3 c7c5 c2c3 b8c6 b1d2 e7e6 g1f3 f8d6"),
        };

        static Dictionary<ulong, List<(Move move, string name)>> book;

        static Dictionary<ulong, List<(Move move, string name)>> Book
        {
            get
            {
                if (book != null) return book;
                var built = new Dictionary<ulong, List<(Move, string)>>();
                foreach (var (name, line) in Lines)
                {
                    var position = new Position();
                    foreach (string text in line.Split(' '))
                    {
                        Move move = position.ParseUci(text);
                        if (move.IsNone) throw new InvalidOperationException($"{name}: illegal book move {text}");
                        if (!built.TryGetValue(position.Hash, out var options)) built[position.Hash] = options = new List<(Move, string)>();
                        if (!options.Exists(o => o.Item1 == move)) options.Add((move, name));
                        position.MakeMove(move);
                    }
                }
                book = built;
                return book;
            }
        }

        public static int PositionCount => Book.Count;

        public static bool TryGetMove(Position position, Random random, out Move move)
        {
            move = Move.None;
            if (!Book.TryGetValue(position.Hash, out var options)) return false;
            move = options[random.Next(options.Count)].move;
            return true;
        }

        /// <summary> Name of the opening if <paramref name="move"/> is a book move in <paramref name="position"/>, or null </summary>
        public static string NameOf(Position position, Move move)
        {
            if (!Book.TryGetValue(position.Hash, out var options)) return null;
            foreach (var option in options)
                if (option.move == move) return option.name;
            return null;
        }
    }
}
