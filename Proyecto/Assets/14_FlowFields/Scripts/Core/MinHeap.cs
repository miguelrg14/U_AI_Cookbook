// Miguel Rodríguez Gallego
using System.Collections.Generic;

namespace AICookbook.FlowFields
{
    /// <summary> Binary min-heap of cell indices by priority (the searches push a cell again instead of updating it) </summary>
    public class MinHeap
    {
        readonly List<(int item, float priority)> items = new List<(int, float)>();

        public int Count => items.Count;

        public void Enqueue(int item, float priority)
        {
            items.Add((item, priority));
            int i = items.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (items[parent].priority <= items[i].priority) break;
                (items[parent], items[i]) = (items[i], items[parent]);
                i = parent;
            }
        }

        public bool TryDequeue(out int item, out float priority)
        {
            if (items.Count == 0)
            {
                item = 0;
                priority = 0f;
                return false;
            }
            (item, priority) = items[0];
            items[0] = items[items.Count - 1];
            items.RemoveAt(items.Count - 1);
            int i = 0;
            while (true)
            {
                int left = 2 * i + 1, right = left + 1, smallest = i;
                if (left < items.Count && items[left].priority < items[smallest].priority) smallest = left;
                if (right < items.Count && items[right].priority < items[smallest].priority) smallest = right;
                if (smallest == i) break;
                (items[smallest], items[i]) = (items[i], items[smallest]);
                i = smallest;
            }
            return true;
        }
    }
}
