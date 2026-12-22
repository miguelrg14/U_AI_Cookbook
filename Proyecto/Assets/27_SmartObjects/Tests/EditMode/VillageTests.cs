// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AICookbook.SmartObjects.Tests
{
    public class VillageTests
    {
        static (double well, double need) Live(Way way, int days = 10, int seeds = 4)
        {
            double a = 0, b = 0;
            for (int s = 0; s < seeds; s++) { var v = new Village(s + 1, way); v.Run(days); a += v.Average / seeds; b += v.TroubleShare / seeds; }
            return (a, b);
        }

        [Test]
        public void CountingTheTimeItTakes_IsTheBestWayToChoose()
        {
            var r = new (double well, double need)[4];
            for (int w = 0; w < 4; w++) { r[w] = Live((Way)w); TestContext.WriteLine($"{(Way)w}: {r[w].well * 100:F1} % well, {r[w].need * 100:F2} % of the time in need"); }
            for (int w = 1; w < 4; w++) Assert.That(r[0].well, Is.GreaterThan(r[w].well + 0.01), $"{(Way)w}");
            for (int w = 1; w < 4; w++) Assert.That(r[0].need, Is.LessThan(r[w].need * 0.7), $"{(Way)w}");
        }

        [Test]
        public void AnObjectNobodyHasEverSeen_IsUsedAtOnce()
        {
            var v = new Village(3); v.Run(1);
            var hammock = new Kind("Hammock", 3, new Advert("Swing", 1f, (Need.Fun, 0.8f)));
            var place = v.Build(hammock, new Vector2(-1.5f, -3.5f));
            v.Run(1);
            Assert.That(v.Visits.TryGetValue(hammock, out int n) ? n : 0, Is.GreaterThan(8));
            v.Remove(place); Assert.That(v.People.TrueForAll(p => p.Place != place)); v.Run(1);
            Assert.That(v.Visits[hammock], Is.EqualTo(n));
        }

        [Test]
        public void NobodySharesASpot_NorSpendsWhatTheyDoNotHave_NorGoesIntoAClosedDoor()
        {
            for (int w = 0; w < 4; w++)
            {
                var v = new Village(7, (Way)w);
                for (int m = 0; m < 1440 * 4; m++)
                {
                    v.Step();
                    foreach (var p in v.People)
                    {
                        Assert.That(p.Coins, Is.GreaterThanOrEqualTo(0f));
                        foreach (float n in p.Needs) Assert.That(n, NUnit.Framework.Is.InRange(0f, 1f));
                        if (p.Place != null) Assert.That(p.Place.Taken[p.Slot], Is.SameAs(p));
                        if (p.Busy) Assert.That(v.Hour >= p.Doing.Open && v.Hour < p.Doing.Close + 0.02f, p.Doing.Name);
                        if (p.Asleep) Assert.That(p.Place, Is.SameAs(p.Home));
                    }
                }
            }
        }

        [Test]
        public void TheySleepAtNight_ThoughNobodyTellsThem()
        {
            var v = new Village(5); v.Run(1); int asleep = 0, dark = 0, musicians = 0;
            for (int m = 0; m < 1440 * 5; m++)
            {
                v.Step();
                foreach (var p in v.People) { if (p.Asleep) { asleep++; if (v.Hour >= 20f || v.Hour < 8f) dark++; } if (p.Busy && p.Place.Kind == Kind.Stage) musicians++; }
            }
            float hours = asleep / 60f / 5f / v.People.Count;
            TestContext.WriteLine($"{hours:F1} hours of sleep a day, {dark * 100f / asleep:F0} % between eight and eight");
            Assert.That(hours, NUnit.Framework.Is.InRange(6f, 10.5f)); Assert.That(dark / (float)asleep, Is.GreaterThan(0.75f)); Assert.That(musicians, Is.GreaterThan(100));
        }

        [Test]
        public void TheSameOffer_IsWorthLessFurtherAway_AndMoreTheMoreItIsNeeded()
        {
            var v = new Village(1, Way.PerHour, false); var home = v.Build(Kind.House, Vector2.zero); var p = v.Settle("Ada", home); v.Minute = 12 * 60; p.Coins = 20f;
            var near = v.Build(Kind.Bakery, new Vector2(1f, 0f)); var far = v.Build(Kind.Bakery, new Vector2(6f, 0f)); var a = Kind.Bakery.Adverts[0];
            float last = 0f;
            for (float food = 0.6f; food > 0f; food -= 0.1f)
            {
                p.Needs[0] = food; float score = v.Weigh(p, near, a).Score;
                Assert.That(score, Is.GreaterThan(last)); Assert.That(v.Weigh(p, far, a).Score, Is.LessThan(score)); last = score;
            }
            p.Coins = 1f; Assert.That(v.Weigh(p, near, a).Score, Is.Zero, "no money");
            p.Coins = 20f; v.Minute = 3 * 60; Assert.That(v.Weigh(p, near, a).Score, Is.Zero, "closed");
        }

        [Test]
        public void CompanyCallsForCompany()
        {
            var v = new Village(1, Way.PerHour, false); var home = v.Build(Kind.House, Vector2.zero); var p = v.Settle("Ada", home); v.Minute = 12 * 60;
            var bench = v.Build(Kind.Bench, new Vector2(1f, 0f)); p.Needs[3] = 0.3f;
            float alone = v.Weigh(p, bench, Kind.Bench.Adverts[0]).Score;
            for (int i = 0; i < 3; i++) { var q = v.Settle("Q", home); bench.Taken[i] = q; q.Place = bench; q.Slot = i; q.Busy = true; }
            Assert.That(v.Weigh(p, bench, Kind.Bench.Adverts[0]).Score, Is.GreaterThan(alone * 2f));
        }

        [Test]
        public void WithoutTheWell_WashingIsWhatGoesWrong()
        {
            var with = new Village(9); var without = new Village(9); without.Remove(without.Places.Find(p => p.Kind == Kind.Well));
            with.Run(5); without.Run(5);
            float a = 0f, b = 0f; foreach (var p in with.People) a += p.Needs[4]; foreach (var p in without.People) b += p.Needs[4];
            Assert.That(b, Is.LessThan(0.01f)); Assert.That(a / with.People.Count, Is.GreaterThan(0.4f)); Assert.That(without.Average, Is.LessThan(with.Average));
        }

        [Test]
        public void TheSameSeedLivesTheSameLife()
        {
            var a = new Village(4); var b = new Village(4); a.Run(3); b.Run(3);
            for (int i = 0; i < a.People.Count; i++) { Assert.That(a.People[i].At, Is.EqualTo(b.People[i].At)); Assert.That(a.People[i].Needs, Is.EqualTo(b.People[i].Needs)); }
        }
    }
}
