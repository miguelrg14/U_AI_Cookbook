// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using AICookbook.Chess;

namespace AICookbook.ChessProblems.Tests
{
    public class SolverTests
    {
        const string Morphy = "kbK5/pp6/1P6/8/8/8/8/R7 w - - 0 1", Three = "8/1R6/8/8/4K3/8/8/5k2 w - - 0 1";

        /// <summary> The same question answered with no pruning at all </summary>
        internal static bool Brute(Position p, int n)
        {
            foreach (var m in p.LegalMoves())
            {
                p.MakeMove(m);
                var replies = p.LegalMoves();
                bool wins = replies.Count == 0 ? p.InCheck() : n > 1;
                if (replies.Count > 0 && n > 1)
                    foreach (var r in replies) { p.MakeMove(r); wins = Brute(p, n - 1); p.UnmakeMove(); if (!wins) break; }
                p.UnmakeMove();
                if (wins) return true;
            }
            return false;
        }

        internal static List<string> BruteKeys(Position p, int n)
        {
            var keys = new List<string>();
            foreach (var m in p.LegalMoves())
            {
                p.MakeMove(m);
                var replies = p.LegalMoves();
                bool wins = replies.Count == 0 ? p.InCheck() : n > 1;
                if (n > 1) foreach (var r in replies) { p.MakeMove(r); wins = Brute(p, n - 1); p.UnmakeMove(); if (!wins) break; }
                p.UnmakeMove();
                if (wins) keys.Add(m.Uci);
            }
            keys.Sort(StringComparer.Ordinal);
            return keys;
        }

        internal static List<string> Keys(MateSolver s, Position p, int n)
        {
            var found = new List<Move>(); s.Clear(); s.Keys(p, n, found);
            return found.Select(m => m.Uci).OrderBy(u => u, StringComparer.Ordinal).ToList();
        }

        /// <summary> Random legal positions with White to move </summary>
        static IEnumerable<Position> Positions(int count, int seed, int minMen, int maxMen)
        {
            var random = new Random(seed); var board = new int[64]; var p = new Position();
            while (count > 0)
            {
                Array.Clear(board, 0, 64);
                int men = random.Next(minMen, maxMen + 1);
                for (int i = 0; i < men; i++)
                {
                    int s; do s = random.Next(64); while (board[s] != 0);
                    board[s] = i == 0 ? Piece.King : i == 1 ? -Piece.King : random.Next(1, 6) * (random.Next(3) < 2 ? 1 : -1);
                }
                if (!Legality.Legal(board, p)) continue;
                count--; yield return new Position(p.ToFen());
            }
        }

        [TestCase(Morphy, 2, "a1a6")]
        [TestCase(Three, 3, "e4f3")]
        [TestCase("8/8/8/3K4/5B1k/8/8/3Q4 w - - 0 1", 2, "d1g1")]
        [TestCase("8/5k2/8/4Q3/K7/5p2/3R4/5R2 w - - 0 1", 2, "d2g2")]
        [TestCase("5B2/4Pk1K/8/5p1N/6N1/8/8/8 w - - 0 1", 2, "g4f6")]
        public void KnownProblemHasOneKey(string fen, int moves, string key)
        {
            var s = new MateSolver(); var p = new Position(fen);
            Assert.AreEqual(new[] { key }, Keys(s, p, moves).ToArray());
            s.Clear(); Assert.AreEqual(0, s.Distance(p, moves - 1), "no quicker mate");
        }

        [Test]
        public void AgreesWithBruteForceInTwo()
        {
            var s = new MateSolver(); int with = 0;
            foreach (var p in Positions(150, 1, 5, 8))
            {
                var expected = BruteKeys(p, 2);
                CollectionAssert.AreEqual(expected, Keys(s, p, 2), p.ToFen());
                if (expected.Count > 0) with++;
            }
            Assert.Greater(with, 5);
        }

        [Test]
        public void AgreesWithBruteForceInThree()
        {
            var s = new MateSolver();
            CollectionAssert.AreEqual(BruteKeys(new Position(Three), 3), Keys(s, new Position(Three), 3));
            foreach (var p in Positions(12, 2, 4, 5)) CollectionAssert.AreEqual(BruteKeys(p, 3), Keys(s, p, 3), p.ToFen());
        }

        [Test]
        public void StalemateIsNotMate()
        {
            var p = new Position("7k/8/5QK1/8/8/8/8/8 w - - 0 1");
            p.MakeMove(p.ParseUci("f6f7")); // the king has nowhere to go and is not in check
            Assert.AreEqual(0, p.LegalMoves().Count);
            var s = new MateSolver();
            Assert.IsFalse(s.Holds(p, 0)); Assert.IsFalse(s.Holds(p, 2)); Assert.AreEqual(99, s.Refuters(p, 1, 5));
            p.UnmakeMove();
            CollectionAssert.DoesNotContain(Keys(s, p, 1), "f6f7");
        }

        [Test]
        public void SolvingLeavesThePositionAsItWas()
        {
            var p = new Position(Three); string fen = p.ToFen(); ulong hash = p.Hash; var s = new MateSolver();
            Keys(s, p, 3); s.Tree(p, 3);
            Assert.AreEqual(fen, p.ToFen()); Assert.AreEqual(hash, p.Hash); Assert.AreEqual(0, p.Ply);
        }

        [Test]
        public void SetIsTheSameAsLoadingTheFen()
        {
            foreach (var p in Positions(20, 4, 5, 9))
            {
                var set = new Position(); set.Set(p.Board, Piece.White);
                Assert.AreEqual(p.ToFen(), set.ToFen()); Assert.AreEqual(p.Hash, set.Hash);
                Assert.AreEqual(p.KingSquare(Piece.White), set.KingSquare(Piece.White));
                Assert.AreEqual(p.KingSquare(Piece.Black), set.KingSquare(Piece.Black));
                Assert.AreEqual(p.Perft(3), set.Perft(3));
            }
        }

        [TestCase(Morphy, 2)]
        [TestCase(Three, 3)]
        public void EveryOtherMoveIsRefutedAndTheKeyHoldsToTheEnd(string fen, int moves)
        {
            var s = new MateSolver(); var p = new Position(fen); var key = Keys(s, p, moves)[0];
            foreach (var m in p.LegalMoves())
            {
                if (m.Uci == key) continue;
                p.MakeMove(m); s.Clear();
                var r = s.Refutation(p, moves - 1);
                if (!r.IsNone) { p.MakeMove(r); Assert.IsFalse(Brute(p, moves - 1), m.Uci); p.UnmakeMove(); }
                else Assert.AreEqual(0, p.LegalMoves().Count, "only a stalemate has no refutation: " + m.Uci);
                p.UnmakeMove();
            }
            var tried = new List<Move>(); int played = 0;
            for (int left = moves; left > 0; left--)
            {
                s.Clear(); s.Keys(p, s.Distance(p, left), tried, 1); p.MakeMove(tried[0]); played++;
                if (p.LegalMoves().Count == 0) break;
                p.MakeMove(s.LongestDefence(p, left - 1));
            }
            Assert.AreEqual(moves, played); Assert.IsTrue(p.InCheck()); Assert.AreEqual(0, p.LegalMoves().Count);
        }
    }
}
