// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace AICookbook.Squad.Tests
{
    public class SquadTests
    {
        // ---------------------------------------------------------------- the map

        [Test]
        public void Buildings_BlockSight_LowWallsDont()
        {
            Map map = Map.Village();
            Assert.IsFalse(map.Sees(new Vector2(13f, 12f), new Vector2(13f, 21f)), "through the north-west house");
            Assert.IsTrue(map.Sees(new Vector2(17f, 11f), new Vector2(31f, 11f)), "over the low wall and the sandbags");
        }

        [Test]
        public void LowWall_CoversOnlyWhoIsRightBehindIt_FromTheFront()
        {
            Map map = Map.Village();
            Vector2 defender = new Vector2(31f, 11f);
            Assert.IsTrue(map.Covered(new Vector2(17f, 11f), defender), "shot from the west over the sandbags");
            Assert.IsFalse(map.Covered(new Vector2(31f, 20f), defender), "from the north, the sandbags are no use");
            Assert.IsFalse(map.Covered(defender, new Vector2(21f, 11f)), "a wall 2.5 m in front of a soldier is too far to hide behind");
            Assert.IsTrue(map.Covered(defender, new Vector2(17.9f, 11f)), "right behind the middle wall");
        }

        [Test]
        public void Paths_GoRoundTheBoxes_AndArrive()
        {
            Map map = Map.Village();
            List<Vector2> path = map.FindPath(new Vector2(2f, 11f), new Vector2(35f, 18f));
            Assert.Greater(path.Count, 1);
            Assert.AreEqual(new Vector2(35f, 18f), path[path.Count - 1]);
            for (int i = 1; i < path.Count; i++) Assert.IsTrue(map.Walkable(path[i - 1], path[i]), $"leg {i}");
        }

        [Test]
        public void TheSafestWay_IsLongerButSafer_ThanTheShortest()
        {
            var battle = new Battle(new SoloSquad(), 0);
            float[] danger = Tactics.Danger(battle);
            Map map = battle.Map;
            Vector2 from = new Vector2(6.5f, 11f), to = new Vector2(27.5f, 0.5f);
            List<Vector2> shortest = map.FindPath(from, to), safest = map.FindPath(from, to, danger);
            Assert.GreaterOrEqual(Map.Length(safest), Map.Length(shortest) - 1e-3f);
            Assert.Less(Tactics.PathCost(safest, danger, map), Tactics.PathCost(shortest, danger, map));
        }

        [Test]
        public void Danger_IsHighInTheOpen_LowBehindCover_AndNoneOutOfSight()
        {
            var battle = new Battle(new SoloSquad(), 0);
            float[] danger = Tactics.Danger(battle);
            Map map = battle.Map;
            float At(float x, float y)
            {
                var (cx, cy) = map.CellOf(new Vector2(x, y));
                return danger[cy * map.Columns + cx];
            }
            Assert.AreEqual(3f * Tactics.DangerWeight, At(22f, 11f), 1e-3f, "open field in front of all three");
            Assert.Less(At(17.9f, 11f), At(22f, 11f) * 0.25f, "behind the middle wall");
            Assert.AreEqual(0f, At(13f, 21f), "behind the house");
        }

        // ---------------------------------------------------------------- the squad's reading of the ground

        [Test]
        public void Spots_KnowCoverFromFlank()
        {
            var battle = new Battle(new SoloSquad(), 0);
            List<Spot> spots = Tactics.Spots(battle);
            Spot behindWall = spots.Find(s => s.Position == new Vector2(17.5f, 11.5f));
            Assert.IsTrue(behindWall.Covered);
            Assert.AreEqual(3, behindWall.Sees);
            Assert.AreEqual(0, behindWall.Flanks, "it shoots over the sandbags");
            Spot side = spots.Find(s => s.Position == new Vector2(27.5f, 0.5f));
            Assert.Greater(side.Flanks, 0, "from the south the sandbags don't protect them");
            Assert.IsFalse(side.Covered);
        }

        [Test]
        public void Formation_TurnsWithItsHeading()
        {
            List<Vector2> east = Tactics.Slots(Formation.Wedge, Vector2.Zero, Vector2.UnitX);
            List<Vector2> north = Tactics.Slots(Formation.Wedge, Vector2.Zero, Vector2.UnitY);
            Assert.AreEqual(Vector2.Zero, east[0], "the point of the wedge");
            Assert.AreEqual(-3.2f, east[3].X, 1e-4f, "the last one behind");
            Assert.AreEqual(-3.2f, north[3].Y, 1e-4f, "behind, when heading north");
        }

        [Test]
        public void Slots_GoToWhoeverWalksLeast()
        {
            var soldiers = new[] { new Vector2(10f, 0f), new Vector2(0f, 0f), new Vector2(0f, 10f) };
            var slots = new[] { new Vector2(0f, 1f), new Vector2(0f, 9f), new Vector2(9f, 0f) };
            CollectionAssert.AreEqual(new[] { 2, 0, 1 }, Tactics.AssignSlots(soldiers, slots));
        }

        // ---------------------------------------------------------------- fire

        [Test]
        public void Suppression_PinsAtOne_AndReleasesOnlyMuchLater()
        {
            var battle = new Battle(new SoloSquad(), 0);
            Soldier defender = battle.Defenders[0];
            defender.Suppression = 1.1f;
            battle.Step(0.05f);
            Assert.IsTrue(defender.Pinned);
            defender.Suppression = 0.6f;
            battle.Step(0.05f);
            Assert.IsTrue(defender.Pinned, "still keeping its head down at 0.6");
            defender.Suppression = 0.3f;
            battle.Step(0.05f);
            Assert.IsFalse(defender.Pinned);
        }

        [Test]
        public void Cover_AndSuppression_MakeHitsRarer()
        {
            var battle = new Battle(new SoloSquad(), 0);
            Soldier defender = battle.Defenders[1];
            float covered = battle.HitChance(new Vector2(17f, 11f), defender);
            float flank = battle.HitChance(new Vector2(31f, 17f), defender);
            Assert.Greater(flank, covered * 3f, "from the flank, the sandbags don't count");
            defender.Pinned = true;
            Assert.Less(battle.HitChance(new Vector2(17f, 11f), defender), covered, "a pinned soldier keeps lower still");
            Assert.AreEqual(0f, battle.HitChance(new Vector2(13f, 21f), defender), "out of sight");
        }

        // ---------------------------------------------------------------- whole battles

        [Test]
        public void Battles_AreRepeatable()
        {
            Battle a = Battle.Simulate(new CoordinatedSquad(), 7), b = Battle.Simulate(new CoordinatedSquad(), 7);
            Assert.AreEqual(a.Time, b.Time);
            Assert.AreEqual(a.AttackerShots, b.AttackerShots);
            Assert.AreEqual(a.Log.Count, b.Log.Count);
        }

        [Test]
        public void Coordinated_GoesThroughItsPlanInOrder()
        {
            Battle battle = Battle.Simulate(new CoordinatedSquad(), 1);
            var order = new[] { "Squad moves up", "Squad splits: support and flankers", "Support fire established", "Flankers move", "Flankers in position" };
            int at = -1;
            foreach (string step in order)
            {
                int found = battle.Log.FindIndex(e => e.text == step);
                Assert.Greater(found, at, step);
                at = found;
            }
        }

        [Test]
        public void SupportPair_NeverMovesBothAtOnce_WhenBounding()
        {
            var mind = new CoordinatedSquad();
            var battle = new Battle(mind, 2);
            while (!battle.Over && !battle.Log.Exists(e => e.text == "Support fire established"))
            {
                battle.Step(0.05f);
                int moving = 0;
                foreach (Soldier s in mind.Support)
                    if (s.Alive && s.Moving) moving++;
                Assert.LessOrEqual(moving, 1, $"at {battle.Time:F1} s");
            }
            Assert.IsTrue(battle.Log.Exists(e => e.text == "Support fire established"));
        }

        [Test]
        public void Coordinated_BeatsEverySoldierOnItsOwn([Values(1f, 2f)] float defenderAim)
        {
            int coordinatedWins = 0, soloWins = 0;
            float coordinatedLost = 0f, soloLost = 0f;
            for (int seed = 0; seed < 20; seed++)
            {
                Battle c = Battle.Simulate(new CoordinatedSquad(), seed, defenderAim);
                Battle s = Battle.Simulate(new SoloSquad(), seed, defenderAim);
                if (c.Won) coordinatedWins++;
                if (s.Won) soloWins++;
                coordinatedLost += 4 - c.Count(c.Attackers);
                soloLost += 4 - s.Count(s.Attackers);
            }
            Assert.GreaterOrEqual(coordinatedWins, 19);
            Assert.Less(soloWins, 15);
            Assert.Less(coordinatedLost, soloLost);
        }

        [Test]
        public void WithoutSuppressingFire_ThePlanFalls_Apart()
        {
            int wins = 0;
            for (int seed = 0; seed < 20; seed++)
                if (Battle.Simulate(new CoordinatedSquad { SuppressingFire = false }, seed).Won) wins++;
            Assert.Less(wins, 5);
        }

        [Test]
        public void WithoutBounding_TheSupportIsCaughtInTheOpen()
        {
            float bounding = 0f, rushing = 0f;
            for (int seed = 0; seed < 20; seed++)
            {
                Battle a = Battle.Simulate(new CoordinatedSquad(), seed);
                Battle b = Battle.Simulate(new CoordinatedSquad { Bounding = false }, seed);
                bounding += 4 - a.Count(a.Attackers);
                rushing += 4 - b.Count(b.Attackers);
            }
            Assert.Greater(rushing, bounding + 20f, "at least one more soldier lost per battle");
        }

        [Test]
        public void Flankers_EndUpWhereTheSandbagsDontProtectTheDefenders()
        {
            var mind = new CoordinatedSquad();
            var battle = new Battle(mind, 3);
            while (!battle.Over && !battle.Log.Exists(e => e.text == "Flankers in position")) battle.Step(0.05f);
            foreach (Soldier f in mind.Flankers)
            {
                bool flanks = false;
                foreach (Soldier d in battle.Alive(battle.Defenders))
                    flanks |= battle.CanShoot(f.Position, d.Position) && !battle.Map.Covered(f.Position, d.Position);
                Assert.IsTrue(flanks || battle.Count(battle.Defenders) == 0, $"flanker {f.Id} at {f.Position}");
            }
        }
    }
}
