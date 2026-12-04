using System;
using System.Collections.Generic;
using UnityEngine;

namespace NipaDebugs
{
    internal sealed class LabelOverlapLayout
    {
        private const int CellSize = 64;
        private const float Gap = 2f;
        private const int MaxSideSteps = 8;
        private const int IndividualSearchLimit = 8;
        private static readonly Comparison<Entry> CompareEntries = Entry.Compare;
        private static readonly Comparison<VerticalSpan> CompareSpans = VerticalSpan.Compare;

        private readonly List<Entry> entries = new List<Entry>();
        private readonly Vector3[] corners = new Vector3[4];
        private readonly Dictionary<Rect, int> identicalRects = new Dictionary<Rect, int>();
        private readonly Grid grid = new Grid();
        private readonly List<VerticalSpan> blockedSpans = new List<VerticalSpan>();
        private readonly List<VerticalSpan> freeSpans = new List<VerticalSpan>();
        private int[] parents = Array.Empty<int>();
        private int[] heads = Array.Empty<int>();
        private int[] tails = Array.Empty<int>();
        private int[] next = Array.Empty<int>();
        private bool[] placed = Array.Empty<bool>();
        private Rect viewport;

        internal void Arrange(List<LabelUI> labels, Rect viewport)
        {
            this.viewport = viewport;
            this.entries.Clear();
            for(var i = 0; i < labels.Count; i++)
            {
                var label = labels[i];
                if(label.TryGetScreenRect(this.corners, out var projected, out var rect) &&
                    rect.width <= viewport.width && rect.height <= viewport.height && viewport.Overlaps(rect))
                {
                    this.entries.Add(new Entry(label, projected, rect, i));
                }
                else
                {
                    label.SetLayoutVisible(false);
                }
            }

            var count = this.entries.Count;
            if(count == 0)
            {
                return;
            }

            this.entries.Sort(CompareEntries);
            this.PrepareGroups(count);
            this.grid.Reset(viewport, count);
            this.identicalRects.Clear();
            for(var i = 0; i < count; i++)
            {
                var rect = this.entries[i].Rect;
                if(this.identicalRects.TryGetValue(rect, out var identical))
                {
                    this.Union(i, identical);
                    continue;
                }

                this.identicalRects.Add(rect, i);
                var candidates = this.grid.Query(rect);
                foreach(var candidate in candidates)
                {
                    if(rect.Overlaps(candidate.Rect))
                    {
                        this.Union(i, candidate.Index);
                    }
                }

                this.grid.Add(i, rect);
            }

            // ソート順で連結リストを組むと、グループごとの List を作らずに並び順を保てる。
            for(var i = 0; i < count; i++)
            {
                var group = this.Find(i);
                if(this.heads[group] < 0)
                {
                    this.heads[group] = i;
                }
                else
                {
                    this.next[this.tails[group]] = i;
                }

                this.tails[group] = i;
            }

            this.grid.Reset(viewport, count);
            for(var i = 0; i < count; i++)
            {
                var entry = this.entries[i];
                var group = this.Find(i);
                if(this.next[i] < 0 && this.heads[group] == i && this.FitsViewport(entry.Rect))
                {
                    this.Place(i, entry.Rect);
                    this.heads[group] = -1;
                }
            }

            for(var i = 0; i < count; i++)
            {
                if(this.heads[this.Find(i)] == i)
                {
                    this.PlaceGroup(i);
                }
            }
        }

        private void PlaceGroup(int first)
        {
            var top = this.entries[first].Rect;
            var width = top.width;
            var height = top.height;
            var count = 1;
            for(var i = this.next[first]; i >= 0; i = this.next[i])
            {
                var rect = this.entries[i].Rect;
                width = Mathf.Max(width, rect.width);
                height += Gap + rect.height;
                count++;
            }

            var column = new Rect(top.xMin, top.yMax - height, width, height);
            if(this.TryPlaceRect(column, out var position))
            {
                var y = position.y + height;
                for(var i = first; i >= 0; i = this.next[i])
                {
                    var rect = this.entries[i].Rect;
                    y -= rect.height;
                    this.Place(i, new Rect(position.x, y, rect.width, rect.height));
                    y -= Gap;
                }

                return;
            }

            // 大きなグループでは列ごとに空き範囲を計算し、その範囲を複数のラベルで使う。
            if(count > IndividualSearchLimit)
            {
                count = this.PlaceInColumns(first, top.xMin, width, count);
            }

            var attempts = Mathf.Min(count, IndividualSearchLimit);
            for(var i = first; i >= 0; i = this.next[i])
            {
                if(this.placed[i])
                {
                    continue;
                }

                var entry = this.entries[i];
                var rect = entry.Rect;
                var found = attempts > 0 && this.TryPlaceRect(rect, out position);
                attempts--;
                if(found)
                {
                    rect.position = position;
                    this.Place(i, rect);
                }
                else
                {
                    entry.Label.SetLayoutVisible(false);
                }
            }
        }

        private int PlaceInColumns(int first, float preferredX, float width, int remaining)
        {
            var step = width + Gap;
            var right = this.viewport.xMax - width;
            var left = this.viewport.xMin;
            // 画面内に収まる列を、元の位置に近い順で試す。
            left += Mathf.Clamp(preferredX - left, 0f, right - left) % step;
            var columns = Mathf.FloorToInt((right - left) / step) + 1;
            var preferredColumn = Mathf.Clamp(Mathf.RoundToInt((preferredX - left) / step), 0, columns - 1);
            for(var distance = 0; distance < columns && remaining > 0; distance++)
            {
                var leftColumn = preferredColumn - distance;
                if(leftColumn >= 0)
                {
                    remaining -= this.FillColumn(first, left + leftColumn * step, width);
                }

                var rightColumn = preferredColumn + distance;
                if(distance > 0 && rightColumn < columns && remaining > 0)
                {
                    remaining -= this.FillColumn(first, left + rightColumn * step, width);
                }
            }

            return remaining;
        }

        private int FillColumn(int first, float x, float width)
        {
            this.FindFreeSpans(x, width);
            var placedCount = 0;
            for(var i = first; i >= 0 && this.freeSpans.Count > 0; i = this.next[i])
            {
                if(this.placed[i])
                {
                    continue;
                }

                var rect = this.entries[i].Rect;
                for(var slot = this.freeSpans.Count - 1; slot >= 0; slot--)
                {
                    var span = this.freeSpans[slot];
                    var y = span.End - rect.height;
                    if(y < span.Start)
                    {
                        continue;
                    }

                    rect.position = new Vector2(x, y);
                    this.Place(i, rect);
                    placedCount++;
                    if(y - Gap <= span.Start)
                    {
                        this.freeSpans.RemoveAt(slot);
                    }
                    else
                    {
                        this.freeSpans[slot] = new VerticalSpan(span.Start, y - Gap);
                    }

                    break;
                }
            }

            return placedCount;
        }

        private void Place(int index, Rect position)
        {
            var entry = this.entries[index];
            entry.Label.ApplyScreenPosition(entry.Projected, position.position - entry.Rect.position);
            this.grid.Add(index, position);
            this.placed[index] = true;
        }

        private bool FitsViewport(Rect rect)
            => rect.xMin >= this.viewport.xMin && rect.xMax <= this.viewport.xMax &&
                rect.yMin >= this.viewport.yMin && rect.yMax <= this.viewport.yMax;

        private bool TryPlaceRect(Rect rect, out Vector2 position)
        {
            position = default;
            if(rect.width > this.viewport.width || rect.height > this.viewport.height)
            {
                return false;
            }

            var left = this.viewport.xMin;
            var right = this.viewport.xMax - rect.width;
            rect.x = Mathf.Clamp(rect.x, left, right);
            rect.y = Mathf.Clamp(rect.y, this.viewport.yMin, this.viewport.yMax - rect.height);
            if(this.TryPlaceAtX(rect, out position))
            {
                return true;
            }

            var originX = rect.x;
            var step = Mathf.Max(CellSize, rect.width + Gap);
            for(var i = 1; i <= MaxSideSteps; i++)
            {
                rect.x = originX - i * step;
                if(rect.x > left && this.TryPlaceAtX(rect, out position))
                {
                    return true;
                }

                rect.x = originX + i * step;
                if(rect.x < right && this.TryPlaceAtX(rect, out position))
                {
                    return true;
                }

                if(originX - i * step <= left && rect.x >= right)
                {
                    break;
                }
            }

            rect.x = left;
            if(left < originX && this.TryPlaceAtX(rect, out position))
            {
                return true;
            }

            rect.x = right;
            return right > originX && this.TryPlaceAtX(rect, out position);
        }

        private bool TryPlaceAtX(Rect rect, out Vector2 position)
        {
            var expanded = Rect.MinMaxRect(rect.xMin - Gap, rect.yMin - Gap,
                rect.xMax + Gap, rect.yMax + Gap);
            var blocked = false;
            foreach(var candidate in this.grid.Query(expanded))
            {
                if(expanded.Overlaps(candidate.Rect))
                {
                    blocked = true;
                    break;
                }
            }

            position = rect.position;
            if(blocked == false)
            {
                return true;
            }

            this.FindFreeSpans(rect.x, rect.width);
            var bestDistance = float.PositiveInfinity;
            foreach(var span in this.freeSpans)
            {
                var maxY = span.End - rect.height;
                if(maxY < span.Start)
                {
                    continue;
                }

                var y = Mathf.Clamp(rect.y, span.Start, maxY);
                var distance = Mathf.Abs(y - rect.y);
                if(distance < bestDistance)
                {
                    bestDistance = distance;
                    position.y = y;
                }
            }

            return bestDistance < float.PositiveInfinity;
        }

        private void FindFreeSpans(float x, float width)
        {
            this.blockedSpans.Clear();
            this.freeSpans.Clear();
            var xMin = x - Gap;
            var xMax = x + width + Gap;
            var strip = Rect.MinMaxRect(xMin, this.viewport.yMin, xMax, this.viewport.yMax);
            foreach(var candidate in this.grid.Query(strip))
            {
                var obstacle = candidate.Rect;
                if(xMin < obstacle.xMax && obstacle.xMin < xMax)
                {
                    this.blockedSpans.Add(new VerticalSpan(
                        Mathf.Floor(obstacle.yMin - Gap), Mathf.Ceil(obstacle.yMax + Gap)));
                }
            }

            this.blockedSpans.Sort(CompareSpans);
            var y = this.viewport.yMin;
            foreach(var span in this.blockedSpans)
            {
                if(span.Start > y)
                {
                    this.freeSpans.Add(new VerticalSpan(y, span.Start));
                }

                y = Mathf.Max(y, span.End);
            }

            if(y < this.viewport.yMax)
            {
                this.freeSpans.Add(new VerticalSpan(y, this.viewport.yMax));
            }
        }

        private void PrepareGroups(int count)
        {
            if(this.parents.Length < count)
            {
                var capacity = Mathf.NextPowerOfTwo(count);
                this.parents = new int[capacity];
                this.heads = new int[capacity];
                this.tails = new int[capacity];
                this.next = new int[capacity];
                this.placed = new bool[capacity];
            }

            Array.Fill(this.parents, -1, 0, count);
            Array.Fill(this.heads, -1, 0, count);
            Array.Fill(this.next, -1, 0, count);
            Array.Clear(this.placed, 0, count);
        }

        private int Find(int index)
        {
            while(this.parents[index] >= 0)
            {
                var parent = this.parents[index];
                if(this.parents[parent] >= 0)
                {
                    this.parents[index] = this.parents[parent];
                }

                index = this.parents[index];
            }

            return index;
        }

        private void Union(int first, int second)
        {
            first = this.Find(first);
            second = this.Find(second);
            if(first == second)
            {
                return;
            }

            // 根では負のグループサイズを保持する。
            if(this.parents[first] > this.parents[second])
            {
                (first, second) = (second, first);
            }

            this.parents[first] += this.parents[second];
            this.parents[second] = first;
        }

        private readonly struct Entry
        {
            internal readonly LabelUI Label;
            internal readonly Vector3 Projected;
            internal readonly Rect Rect;
            private readonly int drawIndex;

            internal Entry(LabelUI label, Vector3 projected, Rect rect, int drawIndex)
            {
                this.Label = label;
                this.Projected = projected;
                this.Rect = rect;
                this.drawIndex = drawIndex;
            }

            internal static int Compare(Entry a, Entry b)
            {
                var order = b.Rect.center.y.CompareTo(a.Rect.center.y);
                return order != 0 ? order : a.drawIndex.CompareTo(b.drawIndex);
            }
        }

        private readonly struct VerticalSpan
        {
            internal readonly float Start;
            internal readonly float End;

            internal VerticalSpan(float start, float end)
            {
                this.Start = start;
                this.End = end;
            }

            internal static int Compare(VerticalSpan a, VerticalSpan b) => a.Start.CompareTo(b.Start);
        }

        private sealed class Grid
        {
            private readonly Dictionary<Vector2Int, int> cells = new Dictionary<Vector2Int, int>();
            private readonly List<BucketEntry> nodes = new List<BucketEntry>();
            private readonly List<BucketEntry> candidates = new List<BucketEntry>();
            private int[] seen = Array.Empty<int>();
            private int queryId;
            private Rect bounds;

            internal void Reset(Rect bounds, int count)
            {
                this.bounds = bounds;
                this.cells.Clear();
                this.nodes.Clear();
                this.candidates.Clear();
                this.queryId = 0;
                if(this.seen.Length < count)
                {
                    this.seen = new int[Mathf.NextPowerOfTwo(count)];
                }
                else
                {
                    Array.Clear(this.seen, 0, count);
                }
            }

            internal void Add(int index, Rect rect)
            {
                var min = this.Cell(rect.min);
                var max = this.Cell(rect.max);
                for(var y = min.y; y <= max.y; y++)
                {
                    for(var x = min.x; x <= max.x; x++)
                    {
                        var key = new Vector2Int(x, y);
                        var previous = this.cells.TryGetValue(key, out var head) ? head : -1;
                        this.cells[key] = this.nodes.Count;
                        this.nodes.Add(new BucketEntry(index, rect, previous));
                    }
                }
            }

            internal List<BucketEntry> Query(Rect rect)
            {
                var min = this.Cell(rect.min);
                var max = this.Cell(rect.max);
                this.candidates.Clear();
                this.queryId++;
                for(var y = min.y; y <= max.y; y++)
                {
                    for(var x = min.x; x <= max.x; x++)
                    {
                        if(this.cells.TryGetValue(new Vector2Int(x, y), out var head) == false)
                        {
                            continue;
                        }

                        for(var i = head; i >= 0; i = this.nodes[i].Next)
                        {
                            var node = this.nodes[i];
                            if(this.seen[node.Index] != this.queryId)
                            {
                                this.seen[node.Index] = this.queryId;
                                this.candidates.Add(node);
                            }
                        }
                    }
                }

                return this.candidates;
            }

            private Vector2Int Cell(Vector2 point)
                => new Vector2Int(
                    Mathf.FloorToInt((Mathf.Clamp(point.x, this.bounds.xMin, this.bounds.xMax) - this.bounds.xMin) / CellSize),
                    Mathf.FloorToInt((Mathf.Clamp(point.y, this.bounds.yMin, this.bounds.yMax) - this.bounds.yMin) / CellSize));

            internal readonly struct BucketEntry
            {
                internal readonly int Index;
                internal readonly Rect Rect;
                internal readonly int Next;

                internal BucketEntry(int index, Rect rect, int next)
                {
                    this.Index = index;
                    this.Rect = rect;
                    this.Next = next;
                }
            }
        }
    }
}
