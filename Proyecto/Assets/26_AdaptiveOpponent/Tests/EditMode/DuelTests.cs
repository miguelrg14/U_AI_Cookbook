// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;
using UnityEngine;

namespace AICookbook.AdaptiveOpponent.Tests
{
    public class DuelTests
    {
        /// <summary> Share of the decided exchanges that the opponent wins, over many duels </summary>
        static float Share(Style style, int exchanges, int from = 0, Action<Mind> setUp = null, int duels = 40)
        {
            int won = 0, lost = 0;
            for (int s = 0; s < duels; s++)
            {
                var mind = new Mind(s);
                setUp?.Invoke(mind);
                var bot = new Bot(style, s + 999);
                for (int i = 0; i < exchanges; i++)
                {
                    Act theirs = bot.Choose(mind.Past), mine = mind.Choose();
                    int r = Fence.Result(mine, theirs);
                    if (i >= from) { if (r > 0) won++; else if (r < 0) lost++; }
                    mind.Learn(theirs, mine);
                }
            }
            float share = won / (float)(won + lost);
            Debug.Log($"{style}: {share:P1}");
            return share;
        }

        [Test]
        public void EachActBeatsOneAndLosesToAnother()
        {
            foreach (Act a in Enum.GetValues(typeof(Act)))
            {
                Assert.AreEqual(0, Fence.Result(a, a));
                Assert.AreEqual(1, Fence.Result(Fence.Counter(a), a));
                Assert.AreEqual(1, Fence.Result(a, Fence.Prey(a)));
                Assert.AreEqual(-Fence.Result(a, Act.Parry), Fence.Result(Act.Parry, a));
            }
        }

        [Test]
        public void GuessesAlwaysAddUpToOne()
        {
            var mind = new Mind(1);
            var bot = new Bot(Style.Changing, 2);
            for (int i = 0; i < 400; i++)
            {
                float guess = mind.Guess[0] + mind.Guess[1] + mind.Guess[2], trust = 0f;
                foreach (float t in mind.Trust) trust += t;
                Assert.AreEqual(1f, guess, 1e-3f);
                Assert.AreEqual(1f, trust, 1e-3f);
                mind.Learn(bot.Choose(mind.Past), mind.Choose());
            }
        }

        [TestCase(Style.Fan, 0.68f)]
        [TestCase(Style.Loop, 0.85f)]
        [TestCase(Style.Stubborn, 0.85f)]
        [TestCase(Style.Copycat, 0.88f)]
        [TestCase(Style.Thinker, 0.7f)]
        public void HabitsAreFound(Style style, float atLeast) => Assert.Greater(Share(style, 300), atLeast);

        [Test]
        public void NobodyWinsAgainstChance() => Assert.AreEqual(0.5f, Share(Style.Random, 600), 0.02f);

        [Test]
        public void ForgettingHelpsAgainstWhoeverChanges()
        {
            float forgets = Share(Style.Changing, 600), never = Share(Style.Changing, 600, 0, m => { m.Memory = 1f; foreach (var h in m.Habits) h.Keep = 1f; });
            Assert.Greater(forgets, never + 0.04f);
        }

        [Test]
        public void FortyExchangesAreEnoughToNotice() => Assert.Greater(Share(Style.Stubborn, 40), 0.75f);

        [TestCase(0.35f)]
        [TestCase(0.5f)]
        [TestCase(0.65f)]
        public void HoldsBackToGiveTheFightThatIsWanted(float wanted)
        {
            foreach (Style style in new[] { Style.Loop, Style.Stubborn, Style.Fan })
                Assert.AreEqual(1f - wanted, Share(style, 600, 100, m => { m.Adapts = true; m.Wanted = wanted; m.Skill = 0.5f; }), 0.03f);
        }

        [Test]
        public void DecidesBeforeSeeing()
        {
            // The same past gives the same choice whatever comes next
            Mind a = new Mind(5), b = new Mind(5);
            var bot = new Bot(Style.Loop, 1);
            for (int i = 0; i < 100; i++)
            {
                Act theirs = bot.Choose(a.Past), mine = a.Choose();
                Assert.AreEqual(mine, b.Choose());
                a.Learn(theirs, mine);
                b.Learn(theirs, mine);
            }
        }
    }
}
