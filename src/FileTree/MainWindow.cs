using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using FileTree.Core;
using static FileTree.Palette;

namespace FileTree;

public sealed partial class MainWindow
{
    private readonly HashSet<Folder> expanded = [];
    private readonly DispatcherTimer debounce = new() { Interval = TimeSpan.FromMilliseconds(225) };
    private ScanResult? scan;
    private Results? results;
    private Folder? current;
    private Folder? mapRoot;
    private Entry[] mapOrder = [];
    private ViewMode mode;
    private Sort sort = new(Column.Size, true);
    private CancellationTokenSource? scanSource;
    private CancellationTokenSource? querySource;
    private bool editing;

    private void WireEvents()
    {
        Opened += (_, _) => _ = LoadDrivesAsync();
        Closed += (_, _) =>
        {
            debounce.Stop();
            scanSource?.Cancel();
            querySource?.Cancel();
        };
        KeyDown += (_, e) =>
        {
            bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            if (e.Key == Key.Escape && scanSource != null) StopScan();
            else if (e.Key == Key.O && ctrl) _ = BrowseAsync();
            else if (e.Key == Key.Escape && chooser.IsVisible && scan != null) ShowPage(workspace);
            else if (!workspace.IsVisible) return;
            else if (e.Key == Key.F && ctrl) { name.Focus(); name.SelectAll(); }
            else if (e.Key == Key.F5) _ = ScanAsync(scan!.Root.Name);
            else if (e.Key == Key.Up && e.KeyModifiers.HasFlag(KeyModifiers.Alt)) Navigate(current?.Parent);
            else if (e.Key == Key.Enter && ctrl) _ = RevealAsync();
            else if (e.Key == Key.Escape) ClearFilters();
            else return;
            e.Handled = true;
        };
        path.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) _ = ScanAsync(path.Text ?? "");
        };
        foreach (var box in new[] { name, types, minimum, maximum })
            box.PropertyChanged += (_, e) =>
            {
                if (e.Property != TextBox.TextProperty || editing || !workspace.IsVisible) return;
                debounce.Stop();
                debounce.Start();
            };
        debounce.Tick += (_, _) =>
        {
            debounce.Stop();
            _ = RefreshAsync();
        };
        table.Sorted += column =>
        {
            sort = new Sort(column, column == sort.Column ? !sort.Descending : column != Column.Name);
            _ = RefreshAsync(table.Selection);
        };
        table.Toggle += folder =>
        {
            if (!expanded.Remove(folder)) expanded.Add(folder);
            _ = RefreshAsync(folder);
        };
        table.Activated += item =>
        {
            if (item is Folder folder) Navigate(folder);
            else _ = RevealAsync(item);
        };
        table.Selected += item =>
        {
            map.Select(item);
            UpdateDetail(item);
        };
        map.Activated += item =>
        {
            if (item is Folder folder) Navigate(folder);
            else if (!table.Select(item)) SwitchMode(ViewMode.Tree, item);
        };
        map.Hovered += item => UpdateDetail(item ?? table.Selection);
        map.PageChanged += hasPrevious =>
        {
            more.IsVisible = hasPrevious;
            mapLabel.Text = hasPrevious ? "Smaller items" : "Storage map";
        };
    }

    internal async Task ScanAsync(string target)
    {
        if (scanSource != null) return;
        debounce.Stop();
        querySource?.Cancel();
        using var source = new CancellationTokenSource();
        scanSource = source;
        cancel.IsEnabled = true;
        cancel.Content = "Cancel scan";
        progressPath.Text = Clean(target);
        progressStats.Text = "Reading folder…";
        ShowPage(scanning);
        var progress = new Progress<ScanProgress>(p =>
        {
            if (scanSource != source || source.IsCancellationRequested) return;
            progressStats.Text = $"{Display.Size(p.Bytes)}    ·    {p.Files:N0} files    ·    {p.Folders:N0} folders    ·    {p.Elapsed.TotalSeconds:N1} s";
            progressPath.Text = Clean(p.Path);
        });
        try
        {
            var next = await Scanner.ScanAsync(target, progress, source.Token);
            source.Token.ThrowIfCancellationRequested();
            progressPath.Text = "Preparing the storage map…";
            await RefreshAsync(incoming: next);
            int warnings = next.Progress.Errors + next.Progress.SkippedLinks;
            issues.IsVisible = warnings != 0;
            issues.Content = $"{next.Progress.Errors:N0} errors  ·  {next.Progress.SkippedLinks:N0} skipped links";
            ShowPage(workspace);
        }
        catch (OperationCanceledException)
        {
            ShowPage(scan == null ? chooser : workspace);
            if (scan == null) message.Text = "Scan cancelled.";
            else detail.Text = "Scan cancelled. Showing the previous scan.";
        }
        catch (Exception ex) { Fail(ex.Message); }
        finally { scanSource = null; }
    }

    private void StopScan()
    {
        cancel.Content = "Cancelling…";
        cancel.IsEnabled = false;
        scanSource?.Cancel();
    }

    private void ResetInputs()
    {
        editing = true;
        name.Text = types.Text = minimum.Text = maximum.Text = "";
        editing = false;
    }

    private void ClearFilters()
    {
        ResetInputs();
        debounce.Stop();
        _ = RefreshAsync();
    }

    private void SwitchMode(ViewMode next, Entry? selected = null)
    {
        mode = next;
        sort = new Sort(Column.Size, true);
        _ = RefreshAsync(selected);
    }

    private void Navigate(Folder? folder)
    {
        if (folder == null || folder == current) return;
        current = folder;
        mode = ViewMode.Tree;
        expanded.Clear();
        _ = RefreshAsync();
    }

    private async Task RefreshAsync(Entry? select = null, ScanResult? incoming = null)
    {
        if (incoming == null && (scan == null || current == null || scanSource != null)) return;
        querySource?.Cancel();
        using var source = incoming == null ? new CancellationTokenSource() :
            CancellationTokenSource.CreateLinkedTokenSource(scanSource!.Token);
        querySource = source;
        var token = source.Token;
        try
        {
            bool validMin = Display.TrySize(incoming == null ? minimum.Text : null, 0, out long min);
            bool validMax = Display.TrySize(incoming == null ? maximum.Text : null, long.MaxValue, out long max);
            minimum.BorderBrush = validMin && min <= max ? BorderColor : Copper;
            maximum.BorderBrush = validMax && min <= max ? BorderColor : Copper;
            if (!validMin || !validMax || min > max)
            {
                activity.Text = min > max ? "Min exceeds max" : "Invalid size. Try 1 GiB";
                return;
            }

            var filter = incoming == null
                ? new Filter(name.Text?.Trim() ?? "", types.Text?.Trim() ?? "", min, max) : new Filter();
            var active = incoming?.Root ?? current!;
            var order = incoming == null ? sort : new Sort(Column.Size, true);
            var open = incoming == null ? new HashSet<Folder>(expanded) : [];
            var nextMode = incoming == null ? mode : ViewMode.Tree;
            var snapshot = incoming ?? scan!;
            var root = snapshot.Root;
            var previous = incoming == null ? results : null;
            var existing = mapRoot == active ? mapOrder : null;
            activity.Text = "Updating…";
            var data = await Task.Run(() =>
            {
                var view = previous?.Filter == filter ? previous : new Results(root, filter, token);
                var rows = view.Rows(active, nextMode, order, open, token);
                var entries = view == previous && existing != null ? existing :
                    nextMode == ViewMode.Tree && order == new Sort(Column.Size, true) && open.Count == 0
                        ? rows.Select(x => x.Item).ToArray()
                        : view.Sorted(active, new Sort(Column.Size, true), token);
                return (view, rows, entries);
            }, token);
            token.ThrowIfCancellationRequested();
            if (incoming != null)
            {
                scan = incoming;
                current = active;
                expanded.Clear();
                mode = nextMode;
                sort = order;
                path.Text = root.Name;
                ResetInputs();
            }
            results = data.view;
            mapRoot = active;
            mapOrder = data.entries;
            var count = results.Count(active);
            map.Show(results, mapOrder);
            table.SetRows(results, data.rows, open, count.Bytes, order, nextMode == ViewMode.Tree);
            if (select != null) table.Select(select);
            for (int i = 0; i < tabs.Length; i++)
            {
                bool on = (int)nextMode == i;
                tabs[i].Foreground = on ? Gold : Muted;
                tabs[i].BorderBrush = on ? Gold : Brushes.Transparent;
                tabs[i].BorderThickness = new Thickness(0, 0, 0, 2);
            }
            top.IsVisible = up.IsVisible = active != root;
            var crumbs = new Stack<string>();
            for (Folder? f = active; f != null; f = f.Parent)
                crumbs.Push(f.Parent == null ? new DirectoryInfo(f.Name).Name : f.Name);
            location.Text = string.Join("   /   ", crumbs.Select(Clean));
            ToolTip.SetTip(location, Clean(active.FullPath));
            summary.Text = $"{Display.Size(count.Bytes)}   ·   {count.Files:N0} files";
            activity.Text = filter.Active ? "Filtered" : "";
            string rank = nextMode == ViewMode.Tree ? "" : $"   ·   Top {data.rows.Count:N0} {nextMode.ToString().ToLowerInvariant()}";
            var elapsed = snapshot.Progress.Elapsed;
            string duration = elapsed.TotalSeconds < 1 ? $"{Math.Max(1, (int)elapsed.TotalMilliseconds)} ms" :
                $"{elapsed.TotalSeconds:N2} s";
            stats.Text = $"Scanned {Display.Size(root.Bytes)} in {root.Files:N0} files and {snapshot.Progress.Folders:N0} folders   ·   {duration}{rank}";
            UpdateDetail(table.Selection);
        }
        catch (OperationCanceledException) when (incoming == null) { }
        catch (Exception ex) when (incoming == null) { activity.Text = ex.Message; }
        finally { if (querySource == source) querySource = null; }
    }

    private void UpdateDetail(Entry? item)
    {
        if (item == null || results == null || current == null)
        {
            detail.Text = "Click a folder on the map or double-click it in the tree to browse.";
            return;
        }
        var counts = results.Count(item);
        var relative = Path.GetRelativePath(current.FullPath, item.FullPath);
        detail.Text = $"{Clean(relative)}   ·   {Display.Size(counts.Bytes)}   ·   {Display.Share(counts.Bytes, results.Count(current).Bytes)}";
    }

    private async Task RevealAsync(Entry? entry = null)
    {
        var item = entry ?? table.Selection ?? current;
        if (item == null) return;
        try { await Task.Run(() => FileManager.RevealAsync(item)); }
        catch (Exception ex) { detail.Text = ex.Message; }
    }
}
