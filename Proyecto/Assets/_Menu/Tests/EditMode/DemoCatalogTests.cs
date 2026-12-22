using System.Linq;
using NUnit.Framework;

namespace AICookbook.Menu.Tests
{
    public class DemoCatalogTests
    {
        /// <summary> A technique nobody sorted falls into the last group, away from the demos it belongs with </summary>
        [Test]
        public void EveryDemoIsSortedIntoAGroup()
        {
            var lost = DemoCatalog.Demos.Where(d => DemoCatalog.CategoryOf(d) == "Generating").Select(d => d.Technique).ToArray();
            Assert.IsEmpty(lost, string.Join(", ", lost));
        }

        [Test]
        public void EverySceneAppearsOnce()
        {
            var scenes = DemoCatalog.Demos.Select(d => d.Scene).ToArray();
            CollectionAssert.AllItemsAreUnique(scenes);
        }
    }
}
