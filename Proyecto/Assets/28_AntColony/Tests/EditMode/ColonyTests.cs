// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;

namespace AICookbook.AntColony.Tests
{
    public class ColonyTests
    {
        static Colony Make(int seed, Ground ground, bool scents = true) => new Colony(seed, ground) { Grows = false, Scents = scents };

        [Test]
        public void SmellingBringsFarMoreFoodHome()
        {
            foreach (var ground in new[] { Ground.Open, Ground.Maze })
            {
                int with = 0, without = 0; for (int s = 1; s <= 3; s++) { var a = Make(s, ground); a.Run(120f); with += a.Delivered; var b = Make(s, ground, false); b.Run(120f); without += b.Delivered; }
                UnityEngine.Debug.Log($"{ground}: {with / 3} pieces in two minutes with scents and {without / 3} without"); Assert.Greater(with, without * 5);
            }
        }

        [Test]
        public void TheyAgreeOnTheShortBridge()
        {
            for (int s = 1; s <= 5; s++) { var c = Make(s, Ground.TwoBridges); int near = 0, far = 0; c.Run(60f); for (int k = 0; k < 20; k++) { c.Run(2f); var (a, b) = c.OnBridges(); near += a; far += b; } Assert.Greater(near, (near + far) * 0.95f, $"seed {s}"); }
        }

        [Test]
        public void WhenTheShortBridgeFallsTheyFindTheLongOne()
        {
            for (int s = 1; s <= 3; s++)
            {
                var c = Make(s, Ground.TwoBridges); c.Run(60f); for (float y = 48f; y < 64f; y++) c.Block(80f, y, 2.5f, true); int before = c.Delivered; c.Run(150f); int first = c.Delivered - before; before = c.Delivered; c.Run(60f);
                var (_, far) = c.OnBridges(); UnityEngine.Debug.Log($"after the fall {first} pieces, then {c.Delivered - before} in a minute"); Assert.Greater(far, 40); Assert.Greater(c.Delivered - before, 100);
            }
        }

        [Test]
        public void NothingIsLostOrMadeUp()
        {
            foreach (Ground ground in Enum.GetValues(typeof(Ground)))
            {
                var c = Make(3, ground); int start = c.Left;
                for (int k = 0; k < 30; k++) { c.Run(3f); int carried = 0, piled = 0; for (int i = 0; i < c.Count; i++) if (c.Ants[i].Carries) carried++; foreach (byte p in c.Pile) piled += p; Assert.AreEqual(c.Left, piled); Assert.AreEqual(start, c.Left + carried + c.Delivered); }
            }
        }

        [Test]
        public void NobodyIsEverInsideAWall()
        {
            var random = new Random(2); var c = Make(2, Ground.Open);
            for (int k = 0; k < 60; k++)
            {
                c.Block(random.Next(Colony.Wide), random.Next(Colony.High), 3f + random.Next(5), k % 4 != 3); c.Run(1.5f);
                for (int i = 0; i < c.Count; i++) { var a = c.Ants[i]; Assert.IsTrue(Colony.Inside(a.X, a.Y)); Assert.IsFalse(c.Blocked(a.X, a.Y), $"ant {i} after {k}"); Assert.IsFalse(float.IsNaN(a.Way)); }
                Assert.IsFalse(c.Blocked(c.NestX, c.NestY));
            }
        }

        [Test]
        public void ScentsFadeByHalfInTheTimeSaid()
        {
            var c = new Colony(1, Ground.Open, 0) { Stays = 10f }; for (int i = 0; i < c.Food.Length; i++) c.Food[i] = 1f; c.Run(10f); Assert.AreEqual(0.5f, c.Food[500], 0.01f); c.Run(200f); foreach (float f in c.Food) Assert.AreEqual(0f, f);
        }

        [Test]
        public void TheSameSeedIsTheSameColony() { Colony a = Make(7, Ground.Maze), b = Make(7, Ground.Maze); a.Run(60f); b.Run(60f); Assert.AreEqual(a.Delivered, b.Delivered); for (int i = 0; i < a.Count; i++) { Assert.AreEqual(a.Ants[i].X, b.Ants[i].X); Assert.AreEqual(a.Ants[i].Way, b.Ants[i].Way); } }

        [Test]
        public void TheColonyGrowsWithWhatItEats() { var c = new Colony(1, Ground.Open, 100); c.Run(120f); Assert.AreEqual(100 + c.Delivered / 4, c.Count); Assert.Greater(c.Count, 200); Assert.LessOrEqual(c.Count, Colony.Most); }
    }
}
