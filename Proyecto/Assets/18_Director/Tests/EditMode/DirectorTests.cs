// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace AICookbook.Director.Tests
{
    public class DirectorTests
    {
        const float Dt = 1f / 30f;

        static void Simulate(Run run, float seconds, Action<Run> each = null)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                run.Step(Dt);
                each?.Invoke(run);
            }
        }

        static void Near(Vector2 expected, Vector2 actual) =>
            Assert.Less(Vector2.Distance(expected, actual), 1e-3f, $"expected {expected}, got {actual}");

        // ---------------------------------------------------------------- the level and the run

        [Test]
        public void Level_Snake_IsOneCorridorFromEndToEnd()
        {
            var level = Level.Snake(3, 60f, 12f);
            Assert.AreEqual(3 * 60f + 2 * 12f, level.Length, 1e-3f);
            Near(Vector2.Zero, level.At(0f));
            Near(new Vector2(60f, 0f), level.At(60f));
            Near(new Vector2(60f, -6f), level.At(66f));
            Near(new Vector2(60f, -24f), level.At(level.Length));
            // Sideways offsets are perpendicular to the corridor
            Near(new Vector2(30f, 2f), level.Place(30f, 2f));
            Near(new Vector2(30f, -14f), level.Place(102f, 2f));
        }

        [Test]
        public void Spawn_IsAlwaysOutOfSight_AheadOrBehind()
        {
            var run = new Run(null, 3) { S = 100f };
            for (int i = 0; i < 30; i++)
            {
                run.Enemies.Clear();
                bool ahead = i % 2 == 0;
                Assert.AreEqual(4, run.Spawn(4, ahead));
                foreach (Enemy e in run.Enemies)
                {
                    Assert.IsFalse(run.Sees(e), "spawned in sight");
                    Assert.AreEqual(ahead, e.S > run.S);
                    Assert.LessOrEqual(Math.Abs(e.Lateral), Level.HalfWidth);
                }
            }
            // Right at the start there is nowhere hidden behind the survivor
            run.S = 5f;
            Assert.AreEqual(0, run.Spawn(4, false));
        }

        [Test]
        public void Intensity_RisesWithDamage_AndFallsOnlyAfterACalmSpell()
        {
            var run = new Run(null, 1);
            run.Hurt(25f);
            Assert.AreEqual(0.5f, run.Intensity, 1e-4f);
            Assert.AreEqual(75f, run.Health, 1e-4f);
            Simulate(run, run.CalmDelay - 0.2f);
            Assert.AreEqual(0.5f, run.Intensity, 1e-4f, "fell before the calm delay");
            Simulate(run, 2f);
            Assert.Less(run.Intensity, 0.5f);
            Simulate(run, 20f);
            Assert.AreEqual(0f, run.Intensity);
        }

        [Test]
        public void Survivor_FightsOffASmallGroup_AndWalksOn()
        {
            var run = new Run(null, 2) { S = 50f };
            run.Spawn(3, true);
            Simulate(run, 15f);
            Assert.AreEqual(3, run.Kills);
            Assert.AreEqual(0, run.ActiveEnemies);
            Assert.AreEqual(0, run.Deaths);
            Assert.Greater(run.S, 70f);
            Assert.Less(run.Intensity, 0.3f, "an easy fight is not an intense one");
        }

        [Test]
        public void Survivor_OverwhelmedByAMob_Dies_AndGetsBackUp()
        {
            var run = new Run(null, 2) { S = 50f, Skill = 0.3f };
            run.Spawn(10, true);
            Simulate(run, 30f);
            Assert.AreEqual(1, run.Deaths);
            Assert.Greater(run.Health, 0f);
        }

        [Test]
        public void HealthKit_HealsTheSurvivorThatWalksOverIt()
        {
            var run = new Run(null, 2) { S = 50f, Health = 30f };
            Assert.IsTrue(run.PlaceKit());
            Simulate(run, 10f);
            Assert.AreEqual(30f + Run.KitHeal, run.Health, 1e-4f);
            Assert.AreEqual(0, run.Kits.Count);
        }

        [Test]
        public void Survivor_ReachingTheEnd_StartsTheCorridorAgain()
        {
            var run = new Run(null, 2);
            Simulate(run, run.Level.Length / Run.WalkSpeed + 2f);
            Assert.AreEqual(1, run.Laps);
            Assert.Less(run.S, 10f);
        }

        // ---------------------------------------------------------------- the pacers

        [Test]
        public void Director_GoesRoundItsCycle_InOrder()
        {
            var director = new AIDirector();
            var run = new Run(director, 4);
            var phases = new List<Phase> { director.Current };
            Simulate(run, 300f, r =>
            {
                if (director.Current != phases[phases.Count - 1]) phases.Add(director.Current);
            });
            Assert.GreaterOrEqual(director.Peaks, 3);
            for (int i = 1; i < phases.Count; i++)
            {
                Phase from = phases[i - 1], to = phases[i];
                bool next = to == (Phase)(((int)from + 1) % 4);
                bool restsEarly = from == Phase.BuildUp && to == Phase.Relax;
                Assert.IsTrue(next || restsEarly, $"{from} -> {to}");
            }
        }

        [Test]
        public void Director_SendsNothing_WhileTheSurvivorRests()
        {
            var director = new AIDirector();
            var run = new Run(director, 5);
            int spawned = 0;
            float quietTime = 0f;
            Simulate(run, 300f, r =>
            {
                bool quiet = director.Current == Phase.Relax || director.Current == Phase.PeakFade || director.Current == Phase.SustainPeak;
                if (quiet)
                {
                    Assert.AreEqual(spawned, r.Spawned, $"spawned during {director.Current}");
                    quietTime += Dt;
                }
                spawned = r.Spawned;
            });
            Assert.Greater(quietTime, 60f);
            Assert.Greater(run.Spawned, 20);
        }

        [Test]
        public void Director_SizesItsWaves_ToTheSurvivor()
        {
            var weak = new AIDirector();
            var strong = new AIDirector();
            var weakRun = new Run(weak, 6) { Skill = 0.4f };
            var strongRun = new Run(strong, 6) { Skill = 2f };
            Simulate(weakRun, 400f);
            Simulate(strongRun, 400f);
            Assert.Less(weak.GroupSize, strong.GroupSize);
            Assert.AreEqual(strong.MaxGroup, strong.GroupSize, 1e-4f, "a strong survivor gets the biggest waves");
            Assert.Greater(strongRun.Kills, 2 * weakRun.Kills);
        }

        [Test]
        public void Director_RestsABadlyHurtSurvivor_AndLeavesItAKit()
        {
            var director = new AIDirector();
            var run = new Run(director, 7);
            while (director.Current != Phase.BuildUp) run.Step(Dt);
            run.Health = director.SpareBelowHealth - 10f;
            int spawned = run.Spawned;
            run.Step(Dt);
            Assert.AreEqual(Phase.Relax, director.Current);
            Assert.AreEqual(spawned, run.Spawned);
            Assert.AreEqual(1, run.Kits.Count);
        }

        [Test]
        public void FixedTimer_SendsAGroupEveryInterval_Regardless()
        {
            var timer = new FixedTimer { Interval = 10f, Group = 4 };
            var run = new Run(timer, 8) { Skill = 5f };
            Simulate(run, 60f);
            Assert.AreEqual(6 * 4, run.Spawned);
        }

        [Test]
        public void Director_KeepsTheSameRhythm_ForWeakAndStrongSurvivors_WhereAFixedTimerCannot()
        {
            const float tenMinutes = 600f;
            foreach (float skill in new[] { 0.5f, 1.6f })
            {
                int directorDeaths = 0, timerDeaths = 0, directorSwings = 0, timerSwings = 0;
                for (int seed = 1; seed <= 3; seed++)
                {
                    var withDirector = new Run(new AIDirector(), seed) { Skill = skill };
                    var withTimer = new Run(new FixedTimer(), seed) { Skill = skill };
                    Simulate(withDirector, tenMinutes);
                    Simulate(withTimer, tenMinutes);
                    directorDeaths += withDirector.Deaths;
                    timerDeaths += withTimer.Deaths;
                    directorSwings += withDirector.Swings;
                    timerSwings += withTimer.Swings;
                    Assert.Less(withDirector.LongestQuiet, 90f, "the director never leaves the survivor alone for long");
                }
                Assert.GreaterOrEqual(directorSwings, 3 * 8, $"skill {skill}: the director builds up and relaxes again and again");
                if (skill < 1f)
                {
                    Assert.Greater(timerDeaths, 3 * 8, "the fixed timer overwhelms a weak survivor");
                    Assert.LessOrEqual(directorDeaths, 3 * 2, "the director doesn't");
                }
                else
                {
                    Assert.LessOrEqual(timerSwings, 3, "the fixed timer never stretches a strong survivor");
                }
            }
        }
    }
}
