// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace AICookbook.BellWarden.Tests
{
    public class FightTests
    {
        static Fight Quiet()
        {
            var f = new Fight();
            f.Brain.Tracing = false;
            return f;
        }

        static string State(Fight f) => $"{f.Tick} {f.Hero.Pos.X} {f.Hero.Pos.Y} {f.Hero.Hp} {f.Boss.Pos.X} {f.Boss.Pos.Y} {f.Boss.Face.X} {f.Boss.Hp} {f.Boss.Move} {f.Boss.T}";

        [Test]
        public void TheSameSeedGivesTheSameFight()
        {
            string Run(Fight f, int seed)
            {
                var bot = new Bot(Player.Regular, seed);
                Arena.Play(f, bot, seed, false);
                return State(f);
            }
            Fight a = Quiet(), b = Quiet();
            Run(b, 9);
            Assert.AreEqual(Run(a, 3), Run(b, 3));
            Assert.AreNotEqual(Run(a, 3), Run(b, 4));
        }

        [Test]
        public void TheIdealPlayerAvoidsEveryAttack()
        {
            Fight f = Quiet();
            var bot = new Bot(Player.Guard, 1);
            int attacks = 0;
            var seen = new int[MoveDef.Count];
            for (int seed = 0; seed < 12; seed++)
            {
                Assert.AreEqual(0, Arena.Defend(f, bot, seed), "seed " + seed);
                for (int m = 1; m < MoveDef.Count; m++) seen[m] += f.Record.Used[m];
            }
            for (int m = 1; m < MoveDef.Count; m++) { Assert.Greater(seen[m], 0, MoveDef.All[m].Name); attacks += seen[m]; }
            Assert.Greater(attacks, 300);

            f.On.Telegraphs = false;
            Assert.Greater(Arena.Defend(f, bot, 0), 20, "without wind-ups there is no answering");
        }

        [Test]
        public void TheAttackBudgetIsNeverBroken()
        {
            Fight f = Quiet();
            var bot = new Bot(Player.Expert, 1);
            for (int seed = 0; seed < 25; seed++)
            {
                f.Reset(seed, false);
                bot.Reset(seed);
                int lastAt = -1000, lastHeavy = -1000;
                Move lastMove = Move.None;
                while (f.Winner == 0)
                {
                    f.Step(bot.Act(f));
                    // Threats as they come down: what was called off never counts
                    foreach (var h in f.Hazards)
                    {
                        if (!h.Live || h.At != f.Tick - 1) continue;
                        bool samePour = h.Move == Move.Bells && lastMove == Move.Bells;
                        Assert.GreaterOrEqual(h.At - lastAt, 28, $"seed {seed} tick {f.Tick} {h.Move} after {lastMove}");
                        if (h.Heavy && !samePour) Assert.GreaterOrEqual(h.At - lastHeavy, 100, $"seed {seed} tick {f.Tick} {h.Move}");
                        lastAt = h.At; lastMove = h.Move;
                        if (h.Heavy) lastHeavy = h.At;
                    }
                }
                Assert.AreEqual(0, f.Record.Unfair);
            }
            // Without it, blows do come down on each other: the check can tell
            f.On.Budget = false;
            f.Reset(1, false);
            bot.Reset(1);
            int close = 0, at = -1000;
            while (f.Winner == 0)
            {
                f.Step(bot.Act(f));
                foreach (var h in f.Hazards)
                {
                    if (!h.Live || !h.Heavy || h.At != f.Tick - 1) continue;
                    if (h.At - at < 100) close++;
                    at = h.At;
                }
            }
            Assert.Greater(close, 0);
        }

        /// <summary> Two fights that are the same until the hero does something else: the boss cannot tell for 13 ticks </summary>
        [Test]
        public void TheBossNeverUsesInputNewerThanItsReaction()
        {
            foreach (int split in new[] { 30, 90, 170, 260 })
            {
                Fight a = new Fight(), b = new Fight();
                a.Reset(5); b.Reset(5);
                int differs = -1;
                for (int t = 0; t < split + 90 && differs < 0; t++)
                {
                    a.Step(new Orders());
                    b.Step(t < split ? new Orders() : new Orders { Move = new V(1f, -0.4f), Roll = t == split + 40, Block = t > split + 70 });
                    bool same = a.Boss.Pos.X == b.Boss.Pos.X && a.Boss.Pos.Y == b.Boss.Pos.Y && a.Boss.Face.X == b.Boss.Face.X && a.Boss.Face.Y == b.Boss.Face.Y
                        && a.Boss.Move == b.Boss.Move && a.Boss.Wind == b.Boss.Wind;
                    for (int n = 0; n < a.Brain.Full.Nodes.Length; n++) same &= a.Brain.Full.Nodes[n].Mark == b.Brain.Full.Nodes[n].Mark;
                    if (!same) differs = t;
                }
                if (differs >= 0) Assert.GreaterOrEqual(differs, split + Fight.ReactionTicks, "split at " + split);
            }
            // And with the delay switched off it does notice at once: the test can tell
            Fight c = new Fight(), d = new Fight();
            c.On.Delay = d.On.Delay = false;
            c.Reset(5); d.Reset(5);
            int first = -1;
            for (int t = 0; t < 200 && first < 0; t++)
            {
                c.Step(new Orders());
                d.Step(t < 30 ? new Orders() : new Orders { Move = new V(1f, -0.4f) });
                if (c.Boss.Face.X != d.Boss.Face.X || c.Boss.Pos.X != d.Boss.Pos.X) first = t;
            }
            Assert.That(first, NUnit.Framework.Is.InRange(30, 30 + Fight.ReactionTicks - 1));
        }

        [Test]
        public void LearningPaysAgainstAHabitAndNotWithoutOne()
        {
            float Accuracy(Player p, bool learns)
            {
                Fight f = Quiet();
                f.On.Learns = learns;
                var bot = new Bot(p, 1);
                var tally = new Tally();
                for (int i = 0; i < 60; i++) { Arena.Play(f, bot, 300 + i, i > 0); tally.Add(f); }
                return tally.Accuracy;
            }
            float habit = Accuracy(Player.Predictable, true), blind = Accuracy(Player.Predictable, false),
                loose = Accuracy(Player.Scatter, true), looseBlind = Accuracy(Player.Scatter, false);
            TestContext.WriteLine($"one habit {blind:F3} -> {habit:F3}, no habit {looseBlind:F3} -> {loose:F3}");
            Assert.Greater(habit, blind * 1.25f);
            Assert.Less(loose, looseBlind * 1.12f);
        }

        [Test]
        public void TheDirectorBringsThreeLevelsNearTheWantedWinRate()
        {
            Fight f = Quiet();
            f.On.Director = true;
            foreach (var level in Player.Levels)
            {
                var bot = new Bot(level, 1);
                var director = new Director();
                int wins = 0;
                for (int i = 0; i < 90; i++)
                {
                    f.Tempo = director.Tempo;
                    Arena.Play(f, bot, 2000 + i, i > 0);
                    director.After(f.Winner > 0);
                    if (i >= 20 && f.Winner > 0) wins++;
                }
                TestContext.WriteLine($"{level.Name} {wins / 70f:P0} tempo {director.Tempo:F2}");
                Assert.AreEqual(0.5f, wins / 70f, 0.17f, level.Name);
            }
        }

        [Test]
        public void TicksLeaveNoGarbage()
        {
            var f = new Fight();
            var bot = new Bot(Player.Expert, 1);
            for (int i = 0; i < 3; i++) Arena.Play(f, bot, i, i > 0);
            f.Reset(1); bot.Reset(1);
            Assert.That(() =>
            {
                for (int i = 0; i < 2400 && f.Winner == 0; i++) f.Step(bot.Act(f));
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void TheTimeStripPlaysBackWhatTheTreeDid()
        {
            var f = new Fight();
            var bot = new Bot(Player.Expert, 1);
            f.Reset(2); bot.Reset(2);
            var live = new List<string>();
            string Live()
            {
                var s = "";
                foreach (var n in f.Brain.Full.Nodes) s += (char)('A' + (int)n.Mark);
                return s + f.Brain.Full.Board[Key.Distance];
            }
            for (int i = 0; i < 1900 && f.Winner == 0; i++) { f.Step(bot.Act(f)); live.Add(Live()); }
            var trace = f.Brain.Trace;
            Assert.AreEqual(live.Count, trace.Count);
            Assert.AreEqual(live.Count - Trace.Frames, trace.First);
            for (int frame = trace.First; frame < trace.Count; frame++)
            {
                var s = "";
                for (int n = 0; n < f.Brain.Full.Nodes.Length; n++) s += (char)('A' + (int)trace.MarkAt(frame, n));
                Assert.AreEqual(live[frame], s + trace.BoardAt(frame, Key.Distance), "frame " + frame);
            }
        }
    }
}
