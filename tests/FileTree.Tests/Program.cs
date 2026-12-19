using FileTree.Core;

var directory = Directory.CreateTempSubdirectory("filetree-tests-");
try
{
    var root = directory.FullName;
    void Write(string name, int length)
    {
        string path = Path.Combine(root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        stream.SetLength(length);
    }

    Write("Art/print.PNG", 3072);
    Write("Art/archive/design.psd", 2048);
    Write("Art/archive/draft.png", 1024);
    Write(".hidden", 99);
    Write("read me", 0);
    Write("music/ÅÄÖ.mp3", 4096);
    Directory.CreateDirectory(Path.Join(root, "empty"));
    var updates = new List<ScanProgress>();
    var scan = await Scanner.ScanAsync(root, new Sink(updates.Add));
    Check(scan.Root.Bytes == 10339 && scan.Root.Files == 6, "logical size including hidden and empty files");
    Check(updates.Count >= 2 && updates[^1].Files == 6 && updates[^1].Folders == 4, "progress");
    var art = scan.Root.Children.OfType<Folder>().Single(x => x.Name == "Art");
    var archive = art.Children.OfType<Folder>().Single();
    Check(art.Bytes == 6144 && art.Files == 3 && archive.Bytes == 3072, "folder totals");
    Check(archive.FullPath == Path.Combine(root, "Art", "archive") && archive.IsWithin(scan.Root), "paths");

    var view = new Results(scan.Root, new Filter());
    var size = new Sort(Column.Size, true);
    var tree = view.Rows(scan.Root, ViewMode.Tree, size, new HashSet<Folder> { art, archive });
    Check(tree.Count == 9 && tree[0].Item == art && tree.Count(x => x.Depth == 2) == 2, "tree expansion");
    var byName = view.Sorted(art, new Sort(Column.Name, false), default);
    Check(byName[0] == archive, "case-insensitive name sort");
    Check(view.Sorted(scan.Root, new Sort(Column.Files, true), default)[0] == art, "file count sort");
    var files = view.Rows(scan.Root, ViewMode.Files, size, new HashSet<Folder>(), limit: 2);
    Check(files.Count == 2 && files[0].Item.Name == "ÅÄÖ.mp3" && files[1].Item.Bytes == 3072, "top files");
    var folders = view.Rows(scan.Root, ViewMode.Folders, size, new HashSet<Folder>());
    Check(folders.Count == 4 && folders[2].Item == archive, "nested largest folders");

    var images = new Results(scan.Root, new Filter(Extensions: "*.png, jpg"));
    Check(images.Count(scan.Root) == new Totals(4096, 2) && images.Children(scan.Root).Single() == art,
        "filter preserves hierarchy and recalculates totals");
    Check(new Results(scan.Root, new Filter("ARCHIVE", "png", 1024, 1024)).Count(scan.Root)
        == new Totals(1024, 1), "combined folder, type and inclusive size filters");
    Check(new Results(scan.Root, new Filter("åäö")).Count(scan.Root).Files == 1, "Unicode name search");
    Check(new Results(scan.Root, new Filter(Extensions: "-", Max: 0)).Count(scan.Root).Files == 1,
        "extensionless and zero-byte files");
    Check(new Results(scan.Root, new Filter("no-match")).Children(scan.Root).Count == 0, "empty result");
    Check(Display.TrySize("1,5 MiB", 0, out var value) && value == 1572864 &&
        Display.TrySize("2 GB", 0, out value) && value == 2000000000, "binary and decimal units");
    Check(!Display.TrySize("999999999 EiB", 0, out _) && !Display.TrySize("-1", 0, out _) &&
        !Display.TrySize("1XB", 0, out _), "invalid size limits");
    Check(Display.Share(0, 0) == "0%" && Display.Share(1, 20000) == "<0.1%", "percentages");
    Check(Display.Size(1073741824) == "1 GiB", "size formatting");

    using var cancel = new CancellationTokenSource();
    await Throws<OperationCanceledException>(() =>
        Scanner.ScanAsync(root, new Sink(_ => cancel.Cancel()), cancel.Token), "cancel during scanning");
    await Throws<OperationCanceledException>(() => Scanner.ScanAsync(root, token: cancel.Token), "cancel before scan");
    await Throws<IOException>(() => Scanner.ScanAsync(Path.Join(root, "read me")), "reject file root");
    await Throws<IOException>(() => Scanner.ScanAsync(Path.Join(root, "missing")), "missing root");

    if (!OperatingSystem.IsWindows())
    {
        var link = Path.Join(root, "loop");
        Directory.CreateSymbolicLink(link, root);
        File.CreateSymbolicLink(Path.Join(root, "missing-link"), Path.Join(root, "nothing"));
        var result = await Scanner.ScanAsync(root);
        Check(result.Progress.SkippedLinks == 2 && result.Root.Files == 6, "skip loop and dangling link");
        await Throws<IOException>(() => Scanner.ScanAsync(link), "reject symlink root");
        var blocked = Directory.CreateDirectory(Path.Join(root, "blocked")).FullName;
        var mode = File.GetUnixFileMode(blocked);
        try
        {
            File.SetUnixFileMode(blocked, UnixFileMode.None);
            if (Environment.UserName != "root")
            {
                result = await Scanner.ScanAsync(root);
                Check(result.Progress.Errors == 1 && result.Root.Incomplete && result.Root.Files == 6,
                    "inaccessible folder is reported without losing siblings");
            }
        }
        finally { File.SetUnixFileMode(blocked, mode); }
    }

    var random = new Random(42);
    for (int run = 0; run < 120; run++)
    {
        var weights = Enumerable.Range(0, run + 1).Select(_ => random.NextInt64(1, 1000000)).ToArray();
        var area = new Area(5, 6, random.Next(5, 2000), random.Next(5, 2000));
        var tiles = Treemap.Layout(weights, area);
        long total = weights.Sum();
        if (tiles.Count != weights.Length) throw new Exception("Missing tile");
        foreach (var tile in tiles)
        {
            var b = tile.Bounds;
            double share = b.Width * b.Height / (area.Width * area.Height);
            if (Math.Abs(share - (double)weights[tile.Index] / total) > 1e-9 ||
                b.X < area.X || b.Y < area.Y || b.X + b.Width > area.X + area.Width + 1e-6 ||
                b.Y + b.Height > area.Y + area.Height + 1e-6 ||
                tiles.Count(x => x.Bounds.Contains(b.X + b.Width / 2, b.Y + b.Height / 2)) != 1)
                throw new Exception("Invalid tile geometry");
        }
    }
    Check(Treemap.Layout([0, 0], new Area(0, 0, 100, 100)).Count == 0, "zero-byte map");
    Console.WriteLine("PASS 120 randomized treemaps");

    var large = new Folder("large", null);
    for (int i = 0; i < 250000; i++) large.Add(new Entry($"{i}.dat", large, 100000L * i));
    var ranked = new Results(large, new Filter(Min: 20000000000));
    var biggest = ranked.Rows(large, ViewMode.Files, size, new HashSet<Folder>());
    Check(ranked.Count(large).Files == 50000 && biggest.Count == 100 &&
        biggest[0].Item.Bytes == 24999900000 && biggest[^1].Item.Bytes == 24990000000,
        "250,000 entries, 64-bit totals and bounded top 100");
}
finally { directory.Delete(recursive: true); }

static void Check(bool success, string name)
{
    if (!success) throw new Exception(name);
    Console.WriteLine($"PASS {name}");
}

static async Task Throws<T>(Func<Task> run, string name) where T : Exception
{
    try { await run(); }
    catch (T) { Check(true, name); return; }
    throw new Exception(name);
}

sealed class Sink(Action<ScanProgress> receive) : IProgress<ScanProgress>
{
    public void Report(ScanProgress value) => receive(value);
}
