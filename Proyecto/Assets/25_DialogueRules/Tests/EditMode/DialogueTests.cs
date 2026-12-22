// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace AICookbook.DialogueRules.Tests
{
    public class DialogueTests
    {
        static string Lines => Resources.Load<TextAsset>("Lines").text;

        static Journey Travel(int seed, float seconds, Choice choice = Choice.MostSpecific)
        {
            var book = RuleBook.Read(Lines);
            book.Choice = choice;
            var journey = new Journey(book, seed);
            while (journey.Time < seconds) journey.Step(0.05f);
            return journey;
        }

        [Test]
        public void ReadsConditionsChangesAndWhatFollows()
        {
            var rule = RuleBook.Read("# nothing\nplace pip | at=bridge broken !night hunger>0.5 coins<3 once | Oh no! | seen+1 my_fear=2 | mara:calm").Rules.Single();
            Assert.AreEqual(5, rule.Score);
            Assert.IsTrue(rule.Once);
            Assert.AreEqual("Oh no!", rule.Line);
            Assert.IsTrue(rule.Changes[0].Adds && !rule.Changes[1].Adds);
            Assert.AreEqual("mara", rule.ThenWho);
            var facts = new Facts();
            facts.Set("at", "bridge"); facts.Set("broken", true); facts["hunger"] = 0.6f; facts["coins"] = 2f;
            Assert.IsTrue(rule.Holds(facts));
            facts.Set("night", true);
            Assert.IsFalse(rule.Holds(facts));
            Assert.Throws<FormatException>(() => RuleBook.Read("place | at=bridge"));
        }

        [Test]
        public void TheMostParticularLineWinsWithoutBeingTold()
        {
            var book = RuleBook.Read("howl a | | general\nhowl a | night | by night\nhowl a | night hurt | by night and hurt");
            var facts = new Facts();
            var random = new Random(1);
            Assert.AreEqual("general", book.Find("howl", "a", facts, 0, random).Line);
            facts.Set("night", true);
            Assert.AreEqual("by night", book.Find("howl", "a", facts, 0, random).Line);
            facts.Set("hurt", true);
            var best = book.Find("howl", "a", facts, 0, random);
            Assert.AreEqual("by night and hurt", best.Line);
            Assert.AreEqual(1, book.Looked, "the most demanding come first, so one look is enough");
            // Heard a moment ago: the next one
            book.Say(best, 0);
            Assert.AreEqual("by night", book.Find("howl", "a", facts, 1, random).Line);
            Assert.AreEqual("by night and hurt", book.Find("howl", "a", facts, book.Rest + 1, random).Line);
        }

        [Test]
        public void ShelvesFindTheSameAsAskingEveryRule()
        {
            var random = new Random(3);
            var book = new RuleBook();
            for (int i = 0; i < 10000; i++)
                book.Add(new Rule
                {
                    Concept = "c" + random.Next(30), Who = "w" + random.Next(4), Line = "", Changes = new Change[0],
                    Criteria = Enumerable.Range(0, random.Next(1, 7)).Select(_ => new Criterion(Words.Code("k" + random.Next(30)), random.Next(4), 3, "")).ToArray()
                });
            long looked = 0;
            for (int i = 0; i < 300; i++)
            {
                var facts = new Facts();
                for (int k = 0; k < 30; k++) facts["k" + k] = random.Next(4);
                string concept = "c" + i % 30, who = "w" + i % 4;
                var quick = book.Find(concept, who, facts, 0, random);
                looked += book.Looked;
                Assert.AreEqual(book.FindSlowly(concept, who, facts, 0)?.Score, quick?.Score);
            }
            Assert.Less(looked / 300, 100, "of 10,000");
        }

        [Test]
        public void EveryAnswerHasSomebodyToGiveIt()
        {
            var book = RuleBook.Read(Lines);
            var party = new[] { "mara", "odo", "pip", "sable" };
            foreach (var rule in book.Rules)
            {
                CollectionAssert.Contains(party, rule.Who, rule.Line);
                if (rule.ThenConcept == null) continue;
                bool any = party.Any(p => (rule.ThenWho == "any" || rule.ThenWho == p) && book.Shelf(rule.ThenConcept, p).Count > 0);
                Assert.IsTrue(any, $"nobody answers {rule.ThenWho}:{rule.ThenConcept} after \"{rule.Line}\"");
            }
        }

        [Test]
        public void NothingOutOfPlaceIsSaidUnlessConditionsAreIgnored()
        {
            foreach (Choice choice in new[] { Choice.MostSpecific, Choice.AnyThatFits })
                Assert.AreEqual(0, Travel(1, 1800f, choice).Log.Count(l => l.Wrong), choice.ToString());
            var careless = Travel(1, 1800f, Choice.OnlyTheEvent);
            float share = careless.Log.Count(l => l.Wrong) / (float)careless.Log.Count;
            Debug.Log($"Out of place when only the event counts: {share:P0} of {careless.Log.Count}");
            Assert.Greater(share, 0.3f);
        }

        [Test]
        public void HalfAnHourDoesNotRepeatMuch()
        {
            var log = Travel(2, 1800f).Log;
            int different = log.Select(l => l.Rule.Index).Distinct().Count();
            Debug.Log($"{log.Count} lines, {different} different");
            Assert.Greater(log.Count, 200);
            Assert.Greater(different, 110);
            var heard = new Dictionary<int, double>();
            foreach (var l in log)
            {
                if (heard.TryGetValue(l.Rule.Index, out double before)) Assert.GreaterOrEqual(l.At - before, 259.9);
                heard[l.Rule.Index] = l.At;
            }
            foreach (var who in log.GroupBy(l => l.Who.Name)) Assert.Greater(who.Count(), log.Count / 8, who.Key + " hardly speaks");
        }

        [Test]
        public void WhatIsSaidIsRemembered()
        {
            var book = RuleBook.Read("quiet mara | | first | told+1 my_turn=1\nquiet mara | told>0 | second\nquiet odo | my_turn | never");
            var journey = new Journey(book, 1);
            while (journey.Time < 13f) journey.Step(0.05f);
            CollectionAssert.AreEqual(new[] { "first", "second" }, journey.Log.Where(l => l.Concept == "quiet").Select(l => l.Rule.Line).ToArray());
        }

        [Test]
        public void ABlowInterruptsAndIsAnswered()
        {
            var journey = Travel(4, 60f);
            foreach (var t in journey.Party) t.Health = 60f;
            journey.Hit(journey.Find("pip"), 30f);
            for (float t = 0f; t < 1.5f; t += 0.05f) journey.Step(0.05f);
            var ouch = journey.Log.Last(l => l.Concept == "hurt");
            Assert.AreEqual("pip", ouch.Who.Name);
            for (float t = 0f; t < 6f; t += 0.05f) journey.Step(0.05f);
            if (ouch.Rule.ThenConcept != null) Assert.IsTrue(journey.Log.Any(l => l.Concept == ouch.Rule.ThenConcept && l.At > ouch.At));
        }

        [Test]
        public void TheSameSeedTellsTheSameStory()
        {
            var a = Travel(9, 300f).Log.Select(l => l.Rule.Line);
            CollectionAssert.AreEqual(a.ToArray(), Travel(9, 300f).Log.Select(l => l.Rule.Line).ToArray());
        }
    }
}
