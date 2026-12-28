using System.Collections.Generic;

namespace LanternDepths.Core.Common
{
    /// <summary>
    /// Small binary heap (netstandard2.1 has no PriorityQueue). Equal priorities come out in
    /// insertion order, which keeps path-finding deterministic.
    /// </summary>
    public sealed class MinHeap<T>
    {
        private readonly List<(int Priority, int Order, T Item)> _nodes = new List<(int, int, T)>();
        private int _nextOrder;

        public int Count => _nodes.Count;

        public void Push(int priority, T item)
        {
            _nodes.Add((priority, _nextOrder++, item));
            int child = _nodes.Count - 1;
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (!Less(child, parent))
                {
                    break;
                }

                Swap(child, parent);
                child = parent;
            }
        }

        public T Pop(out int priority)
        {
            var top = _nodes[0];
            int last = _nodes.Count - 1;
            _nodes[0] = _nodes[last];
            _nodes.RemoveAt(last);

            int parent = 0;
            while (true)
            {
                int smallest = parent;
                int left = parent * 2 + 1;
                int right = left + 1;
                if (left < _nodes.Count && Less(left, smallest)) smallest = left;
                if (right < _nodes.Count && Less(right, smallest)) smallest = right;
                if (smallest == parent)
                {
                    break;
                }

                Swap(parent, smallest);
                parent = smallest;
            }

            priority = top.Priority;
            return top.Item;
        }

        private bool Less(int a, int b)
        {
            int byPriority = _nodes[a].Priority.CompareTo(_nodes[b].Priority);
            return byPriority != 0 ? byPriority < 0 : _nodes[a].Order < _nodes[b].Order;
        }

        private void Swap(int a, int b) => (_nodes[a], _nodes[b]) = (_nodes[b], _nodes[a]);
    }
}
