// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using AICookbook.Chess;

namespace AICookbook.ChessProblems.Tests
{
    public class ComposerTests
    {
        static Problem Compose(int moves, int seed, int steps, int slice)
        {
            var c = new Composer(moves, 10, seed);
            for (int i = 0; i < steps && !c.Done; i += slice)
                for (int k = 0; k < slice && i + k < steps; k++) c.Step();
            return c.Best;
        }

        /// <summary> Everything a problem must be </summary>
        static void Check(string fen, int moves, MateSolver s)
        {
            var p = new Position(fen);
            Assert.IsTrue(Legality.Legal(p.Board, new Position()), fen);
            Assert.IsTrue(Legality.HasLastMove(p.Board), "no last move: " + fen);
            Assert.AreEqual(1, SolverTests.Keys(s, p, moves).Count, "keys: " + fen);
            s.Clear(); Assert.AreEqual(0, s.Distance(p, moves - 1), "quicker mate: " + fen);
        }

        [Test]
        public void ComposesAMateInTwoThatBruteForceAccepts()
        {
            var problem = Compose(2, 7, 40000, 1);
            Assert.IsNotNull(problem);
            var p = new Position(problem.Fen);
            CollectionAssert.AreEqual(new[] { problem.Key.Uci }, SolverTests.BruteKeys(p, 2));
            Assert.AreEqual(0, SolverTests.BruteKeys(p, 1).Count);
            Check(problem.Fen, 2, new MateSolver());
            // no man is there for nothing: without any of them it is no longer a problem
            var search = new RootSearch(new MateSolver()); var board = new int[64]; var q = new Position();
            for (int i = 0; i < 64; i++)
            {
                if (p.Board[i] == 0 || Piece.Type(p.Board[i]) == Piece.King) continue;
                System.Array.Copy(p.Board, board, 64); board[i] = 0;
                if (!Legality.Legal(board, q)) continue;
                search.Begin(q, 2); search.Run();
                Assert.IsFalse(search.Sound, "useless man on " + Square.Name(i));
            }
        }

        [Test]
        public void SameSeedSameProblemHoweverItIsSliced()
        {
            var a = Compose(2, 7, 30000, 1); var b = Compose(2, 7, 30000, 113);
            Assert.IsNotNull(a); Assert.AreEqual(a.Fen, b.Fen); Assert.AreEqual(a.Beauty.Score, b.Beauty.Score);
        }

        [Test]
        public void ComposesAMateInOne()
        {
            var problem = Compose(1, 1, 40000, 1);
            Assert.IsNotNull(problem);
            CollectionAssert.AreEqual(new[] { problem.Key.Uci }, SolverTests.BruteKeys(new Position(problem.Fen), 1));
        }

        [Test]
        public void RootSearchCountsTheSameAsTheSolver()
        {
            var s = new MateSolver(); var search = new RootSearch(new MateSolver());
            foreach (var fen in Stored.Two)
            {
                var p = new Position(fen); search.Begin(p, 2); search.Run();
                Assert.IsTrue(search.Sound, fen);
                Assert.AreEqual(SolverTests.Keys(s, new Position(fen), 2)[0], search.Key.Uci);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EveryStoredProblemIsSound(int moves)
        {
            var list = moves == 1 ? Stored.One : moves == 2 ? Stored.Two : Stored.Three;
            Assert.GreaterOrEqual(list.Length, 20);
            Assert.AreEqual(list.Length, new HashSet<string>(list).Count, "no repeats");
            var s = new MateSolver();
            foreach (var fen in list) Check(fen, moves, s);
        }

        [TestCase("P6k/8/8/8/8/8/8/K7 w - - 0 1", TestName = "pawn on the last rank")]
        [TestCase("7k/8/8/8/8/8/8/K6p w - - 0 1", TestName = "pawn on the first rank")]
        [TestCase("8/8/8/3kK3/8/8/8/8 w - - 0 1", TestName = "kings together")]
        [TestCase("7k/8/8/8/8/8/8/K6R w - - 0 1", TestName = "black already in check")]
        [TestCase("k7/8/8/8/8/1Q6/1Q6/4K3 w - - 0 1", TestName = "two queens")]
        [TestCase("k7/8/8/8/8/8/1B6/K1B5 w - - 0 1", TestName = "nothing wrong but two bishops on one colour")]
        public void IllegalPositionsAreRejected(string fen)
        {
            var p = new Position(); p.LoadFen(fen);
            Assert.IsFalse(Legality.Legal(p.Board, new Position()));
        }

        [Test]
        public void ThereMustBeAMoveBlackCouldHaveMade()
        {
            Assert.IsTrue(Legality.HasLastMove(new Position("7k/8/8/8/8/8/8/K7 w - - 0 1").Board));
            // the king in the corner cannot have come from anywhere: two squares touch the white king and a pawn is on the third
            Assert.IsFalse(Legality.HasLastMove(new Position("k7/P1K5/8/8/8/8/8/8 w - - 0 1").Board));
        }

        [Test]
        public void ModelMateIsOneWithNothingDeniedTwice()
        {
            Assert.IsFalse(Beauty.Model(new Position("7k/6Q1/6K1/8/8/8/8/8 b - - 0 1")), "queen and king both deny h7");
            Assert.IsTrue(Beauty.Model(new Position("R6k/8/6K1/8/8/8/8/8 b - - 0 1")));
            Assert.IsFalse(Beauty.Model(new Position("R6k/8/6K1/8/8/8/8/6RQ b - - 0 1")));
        }

        [Test]
        public void SessionTakesTheKeyRefutesTheRestAndTakesBack()
        {
            var s = new MateSolver(); var problem = Problem.From("kbK5/pp6/1P6/8/8/8/8/R7 w - - 0 1", 2, s);
            Assert.AreEqual("a1a6", problem.Key.Uci);
            var session = new Session(problem, new MateSolver()); string start = session.Position.ToFen();
            var wrong = session.Position.ParseUci("a1a5");
            Assert.AreEqual(Answer.Wrong, session.Play(wrong)); Assert.IsTrue(session.Refuted);
            Assert.IsFalse(session.Respond().IsNone); Assert.GreaterOrEqual(session.Defences, 1);
            session.Back(); Assert.AreEqual(start, session.Position.ToFen()); Assert.AreEqual(2, session.Left);
            // taken back before Black has answered
            session.Play(wrong); session.Back(); Assert.AreEqual(start, session.Position.ToFen());
            Assert.AreEqual(Answer.Key, session.Play(problem.Key)); session.Respond();
            Assert.AreEqual(Answer.Mate, session.Play(session.Hint())); Assert.IsTrue(session.Solved);
            session.Back(); Assert.AreEqual(1, session.Left); session.Back(); Assert.AreEqual(start, session.Position.ToFen()); Assert.AreEqual(2, session.Left);
            Assert.AreEqual(Answer.Illegal, session.Play(new Move(0, 63)));
        }
    }
}
