// Miguel Rodríguez Gallego
using System.Linq;
using NUnit.Framework;
using AICookbook.Chess;

namespace AICookbook.ChessProblems.Tests
{
    public class KnightTests
    {
        static readonly bool[] Open = new bool[64];

        static bool Jump(int a, int b) { int x = System.Math.Abs(a % 8 - b % 8), y = System.Math.Abs(a / 8 - b / 8); return x * y == 2; }

        [Test]
        public void FromTheCornerOfAnEmptyBoard()
        {
            var far = Knight.Distances(0, Open);
            CollectionAssert.AreEqual(new[] { 1, 2, 9, 20, 21, 10, 1 }, Enumerable.Range(0, 7).Select(d => far.Count(f => f == d)).ToArray());
            Assert.AreEqual(6, far[63]); Assert.AreEqual(4, far[9]);
        }

        [Test]
        public void DistancesAreSymmetricAndPathsAsLongAsThey()
        {
            var all = Enumerable.Range(0, 64).Select(s => Knight.Distances(s, Open)).ToArray();
            for (int a = 0; a < 64; a++)
                for (int b = 0; b < 64; b++)
                {
                    Assert.AreEqual(all[a][b], all[b][a]);
                    Assert.AreEqual((a % 8 + a / 8 + b % 8 + b / 8) % 2, all[a][b] % 2, "each jump changes the colour");
                    var path = Knight.Path(all[a], b);
                    Assert.AreEqual(all[a][b] + 1, path.Count);
                    for (int i = 1; i < path.Count; i++) Assert.IsTrue(Jump(path[i - 1], path[i]));
                }
        }

        [Test]
        public void ClosedSquaresAreNeverUsed()
        {
            var field = new int[64];
            field[10] = field[17] = Knight.Block;
            var closed = Knight.Closed(field);
            var far = Knight.Distances(0, closed);
            Assert.AreEqual(-1, far[10]); Assert.AreEqual(-1, far[63], "both ways out of a1 are blocked");
            Assert.AreEqual(0, Knight.Path(far, 63).Count);
            field = new int[64]; field[27] = Piece.Rook; closed = Knight.Closed(field);
            Assert.IsTrue(closed[24]); Assert.IsTrue(closed[3]); Assert.IsFalse(closed[27], "an undefended guard can be taken");
            far = Knight.Distances(0, closed);
            for (int s = 0; s < 64; s++) if (far[s] >= 0) foreach (int on in Knight.Path(far, s)) Assert.IsFalse(closed[on]);
            field[59] = Piece.Rook; Assert.IsTrue(Knight.Closed(field)[27], "the other rook defends it");
        }

        [Test]
        public void ToursVisitEverySquare()
        {
            for (int from = 0; from < 64; from++)
            {
                var tour = Knight.Tour(from, 1, 100000);
                Assert.IsNotNull(tour, "from " + from);
                Assert.AreEqual(from, tour[0]); Assert.AreEqual(64, tour.Distinct().Count());
                for (int i = 1; i < 64; i++) Assert.IsTrue(Jump(tour[i - 1], tour[i]));
            }
        }
    }
}
