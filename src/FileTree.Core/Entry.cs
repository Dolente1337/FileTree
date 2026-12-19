namespace FileTree.Core;

public class Entry
{
    public Entry(string name, Folder? parent, long bytes)
    {
        Name = name;
        Parent = parent;
        Bytes = bytes;
    }

    public string Name { get; }
    public Folder? Parent { get; }
    public long Bytes { get; protected set; }
    public virtual long Files => 1;

    // Keep only the basename in the index, even for very deep paths.
    public string FullPath
    {
        get
        {
            if (Parent == null) return Name;
            var parts = new Stack<string>();
            for (Entry? item = this; item != null; item = item.Parent)
                parts.Push(item.Name);
            return Path.Combine(parts.ToArray());
        }
    }

    public bool IsWithin(Folder ancestor)
    {
        for (var item = Parent; item != null; item = item.Parent)
            if (item == ancestor) return true;
        return false;
    }
}

public sealed class Folder(string name, Folder? parent) : Entry(name, parent, 0)
{
    private readonly List<Entry> children = [];
    private long files;

    public override long Files => files;
    public IReadOnlyList<Entry> Children => children;
    public bool Incomplete { get; internal set; }

    internal void Add(Entry child)
    {
        children.Add(child);
        if (child is not Folder)
        {
            Bytes += child.Bytes;
            files++;
        }
    }

    internal void Finish()
    {
        if (Parent == null) return;
        Parent.Bytes += Bytes;
        Parent.files += files;
        Parent.Incomplete |= Incomplete;
    }
}
