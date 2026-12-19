namespace FileTree.Core;

public enum ViewMode { Tree, Files, Folders }
public enum Column { Name, Size, Share, Files }
public readonly record struct Sort(Column Column, bool Descending);
public readonly record struct Row(Entry Item, int Depth);
public readonly record struct Totals(long Bytes, long Files);

public sealed record Filter(string Name = "", string Extensions = "", long Min = 0, long Max = long.MaxValue)
{
    public bool Active => Name.Length > 0 || Extensions.Length > 0 || Min > 0 || Max < long.MaxValue;

    internal string[] Suffixes() => Extensions.Split([',', ';', ' '],
        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(x => x == "-" ? "" : "." + x.TrimStart('*', '.')).ToArray();

    internal bool Accepts(Entry item, string[] suffixes, bool nameMatch)
    {
        if (!nameMatch || item.Bytes < Min || item.Bytes > Max) return false;
        if (suffixes.Length == 0) return true;
        foreach (var suffix in suffixes)
            if (suffix == "" ? !Path.HasExtension(item.Name) :
                item.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}

public sealed class Results
{
    private sealed class Branch
    {
        public List<Entry> Items { get; } = [];
        public long Bytes;
        public long Files;
    }

    private readonly Dictionary<Folder, Branch>? matches;
    public Folder Root { get; }
    public Filter Filter { get; }

    public Results(Folder root, Filter filter, CancellationToken token = default)
    {
        Root = root;
        Filter = filter;
        if (!filter.Active) return;

        matches = [];
        var suffixes = filter.Suffixes();
        var pending = new Stack<(Folder Folder, bool Matched, bool Finish)>();
        pending.Push((root, filter.Name.Length == 0, false));
        while (pending.TryPop(out var next))
        {
            token.ThrowIfCancellationRequested();
            var folder = next.Folder;
            if (next.Finish)
            {
                if (folder == root) continue;
                if (!matches.TryGetValue(folder, out var branch))
                {
                    if (!next.Matched || filter.Name.Length == 0 || suffixes.Length > 0 ||
                        filter.Min > 0 || filter.Max < long.MaxValue) continue;
                    branch = GetBranch(folder);
                }
                var parent = GetBranch(folder.Parent!);
                parent.Items.Add(folder);
                parent.Bytes += branch.Bytes;
                parent.Files += branch.Files;
                continue;
            }

            pending.Push((folder, next.Matched, true));
            foreach (var item in folder.Children)
            {
                token.ThrowIfCancellationRequested();
                bool nameMatch = next.Matched || item.Name.Contains(filter.Name, StringComparison.OrdinalIgnoreCase);
                if (item is Folder child) pending.Push((child, nameMatch, false));
                else if (filter.Accepts(item, suffixes, nameMatch))
                {
                    var branch = GetBranch(folder);
                    branch.Items.Add(item);
                    branch.Bytes += item.Bytes;
                    branch.Files++;
                }
            }
        }

        Branch GetBranch(Folder folder)
        {
            if (!matches.TryGetValue(folder, out var branch))
                matches[folder] = branch = new Branch();
            return branch;
        }
    }

    public Totals Count(Entry item)
    {
        if (matches == null || item is not Folder folder) return new Totals(item.Bytes, item.Files);
        return matches.TryGetValue(folder, out var branch) ? new Totals(branch.Bytes, branch.Files) : default;
    }

    public IReadOnlyList<Entry> Children(Folder folder)
    {
        if (matches == null) return folder.Children;
        return matches.TryGetValue(folder, out var branch) ? branch.Items : Array.Empty<Entry>();
    }

    public Entry[] Sorted(Folder folder, Sort sort, CancellationToken token)
    {
        var items = Children(folder).ToArray();
        SortItems(items, sort, token);
        return items;
    }

    private void SortItems(Entry[] items, Sort sort, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int comparisons = 0;
        try
        {
            Array.Sort(items, (a, b) =>
            {
                if ((++comparisons & 2047) == 0) token.ThrowIfCancellationRequested();
                int order = sort.Column switch
                {
                    Column.Name => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name),
                    Column.Files => Count(a).Files.CompareTo(Count(b).Files),
                    _ => Count(a).Bytes.CompareTo(Count(b).Bytes)
                };
                if (order != 0) return sort.Descending ? -order : order;
                return string.CompareOrdinal(a.Name, b.Name);
            });
        }
        catch (InvalidOperationException ex) when (ex.InnerException is OperationCanceledException)
        {
            throw new OperationCanceledException(token);
        }
    }

    public List<Row> Rows(Folder current, ViewMode mode, Sort sort, ISet<Folder> expanded,
        CancellationToken token = default, int limit = 100)
    {
        if (mode != ViewMode.Tree)
        {
            var top = Largest(current, mode == ViewMode.Folders, limit, token);
            SortItems(top, sort, token);
            return top.Select(x => new Row(x, 0)).ToList();
        }

        var rows = new List<Row>(Children(current).Count);
        var stack = new Stack<(Entry[] Items, int Index, int Depth)>();
        stack.Push((Sorted(current, sort, token), 0, 0));
        while (stack.TryPop(out var next))
        {
            for (int i = next.Index; i < next.Items.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                var item = next.Items[i];
                rows.Add(new Row(item, next.Depth));
                if (item is not Folder folder || !expanded.Contains(folder)) continue;
                stack.Push((next.Items, i + 1, next.Depth));
                stack.Push((Sorted(folder, sort, token), 0, next.Depth + 1));
                break;
            }
        }
        return rows;
    }

    private Entry[] Largest(Folder current, bool folders, int limit, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        var queue = new PriorityQueue<Entry, long>(limit);
        var pending = new Stack<Folder>();
        pending.Push(current);
        while (pending.TryPop(out var folder))
        {
            foreach (var item in Children(folder))
            {
                token.ThrowIfCancellationRequested();
                if (item is Folder child) pending.Push(child);
                if ((item is Folder) != folders) continue;
                long bytes = Count(item).Bytes;
                if (queue.Count < limit) queue.Enqueue(item, bytes);
                else if (queue.TryPeek(out _, out long min) && bytes > min)
                    queue.DequeueEnqueue(item, bytes);
            }
        }
        return queue.UnorderedItems.Select(x => x.Element).ToArray();
    }
}
