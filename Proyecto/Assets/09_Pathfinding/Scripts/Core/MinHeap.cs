// Miguel Rodríguez Gallego
using System.Collections.Generic;

namespace AICookbook.Pathfinding
{
    /// <summary>
    ///     Binary min-heap of integers by priority: the open list of the searches. Taking the best node
    ///     costs O(log n) instead of scanning the whole list. Ties are broken by insertion order (first in, first out)
    ///     so the searches are deterministic.
    /// </summary>
    public class MinHeap
    {
        struct Entry
        {
            public int Item;
            public float Priority;
            public float TieBreak;
            public long Order;
        }

        readonly List<Entry> entries = new List<Entry>();
        long counter;

        public int Count => entries.Count;

        public void Clear()
        {
            entries.Clear();
            counter = 0;
        }

        /// <summary>
        ///     Adds <paramref name="item"/>. Between equal priorities, the lower <paramref name="tieBreak"/> comes first
        ///     (A* uses the heuristic, to prefer the nodes closer to the goal)
        /// </summary>
        public void Push(int item, float priority, float tieBreak = 0f)
        {
            entries.Add(new Entry { Item = item, Priority = priority, TieBreak = tieBreak, Order = counter++ });
            int i = entries.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Less(entries[i], entries[parent])) break;
                Swap(i, parent);
                i = parent;
            }
        }

        public int Pop() => Pop(out _);

        public int Pop(out float priority)
        {
            Entry top = entries[0];
            priority = top.Priority;
            int last = entries.Count - 1;
            entries[0] = entries[last];
            entries.RemoveAt(last);

            int i = 0;
            while (true)
            {
                int left = i * 2 + 1, right = left + 1, smallest = i;
                if (left < entries.Count && Less(entries[left], entries[smallest])) smallest = left;
                if (right < entries.Count && Less(entries[right], entries[smallest])) smallest = right;
                if (smallest == i) break;
                Swap(i, smallest);
                i = smallest;
            }
            return top.Item;
        }

        static bool Less(Entry a, Entry b)
        {
            if (a.Priority != b.Priority) return a.Priority < b.Priority;
            if (a.TieBreak != b.TieBreak) return a.TieBreak < b.TieBreak;
            return a.Order < b.Order;
        }

        void Swap(int a, int b) => (entries[a], entries[b]) = (entries[b], entries[a]);
    }
}
