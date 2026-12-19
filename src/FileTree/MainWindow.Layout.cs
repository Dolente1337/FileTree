using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using FileTree.Core;
using static FileTree.Palette;

namespace FileTree;

public sealed partial class MainWindow : Window
{
    private readonly TextBox path = Input("Enter a folder path or drive");
    private readonly TextBox name = Input("Search names", "Search files and folders   ·   Ctrl+F");
    private readonly TextBox types = Input("Type, e.g. jpg, png", "Comma-separated extensions. Use - for files without an extension.");
    private readonly TextBox minimum = Input("Min size", "Examples: 500 MB, 1 GiB or a byte count");
    private readonly TextBox maximum = Input("Max size", "Examples: 2 GB, 4 GiB or a byte count");
    private readonly TextBlock summary = Text("", 14, Muted);
    private readonly TextBlock detail = Text("", 12, Muted);
    private readonly TextBlock message = Text("", 13, Copper);
    private readonly TextBlock location = Text("", 14, Cream);
    private readonly TextBlock stats = Text("", 13, Muted);
    private readonly TextBlock progressPath = Text("", 13, Muted);
    private readonly TextBlock progressStats = Text("", 18);
    private readonly TextBlock mapLabel = Text("Storage map", 24, Cream, true);
    private readonly TextBlock activity = Text("", 12, Gold);
    private readonly WrapPanel drives = new() { Orientation = Orientation.Horizontal };
    private readonly FileTable table = new();
    private readonly StorageMap map = new();
    private readonly Button[] tabs = new Button[3];
    private readonly Button cancel;
    private readonly Button up;
    private readonly Button top;
    private readonly Button back;
    private readonly Button more;
    private readonly Button reveal;
    private readonly Button issues;
    private readonly Control chooser;
    private readonly Control scanning;
    private readonly Control workspace;

    public MainWindow()
    {
        Title = "FileTree";
        Width = 1280;
        Height = 780;
        MinWidth = 940;
        MinHeight = 570;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Sans;
        Foreground = Cream;
        using var icon = typeof(App).Assembly.GetManifestResourceStream("FileTree.Assets.FileTree.png")!;
        Icon = new WindowIcon(icon);
        Background = new RadialGradientBrush
        {
            Center = new RelativePoint(0.9, 0, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.9, 0, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.69, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.9, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#2B231F"), 0), new GradientStop(Palette.Background.Color, 1) }
        };

        up = ActionButton("Up", () => Navigate(current?.Parent), tip: "Parent folder   ·   Alt+Up");
        top = ActionButton("Root", () => Navigate(scan?.Root), tip: "Return to the scanned folder");
        back = ActionButton("Back to results", () => ShowPage(workspace));
        cancel = ActionButton("Cancel scan", StopScan, tip: "Esc");
        more = ActionButton("Previous group", map.PreviousPage);
        more.IsVisible = false;
        issues = ActionButton("", ShowIssues);
        reveal = ActionButton("Show in file manager", () => _ = RevealAsync(), tip: "Ctrl+Enter");
        chooser = MakeChooser();
        scanning = MakeProgress();
        workspace = MakeWorkspace();
        Content = new Panel { Background = Background, Children = { chooser, scanning, workspace } };
        ShowPage(chooser);
        WireEvents();
    }

    private static Control Wordmark(double size)
    {
        var title = Text("FileTree", size, Cream, true);
        title.LetterSpacing = -1;
        var mark = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("12,10"),
            RowDefinitions = new RowDefinitions("9,13"),
            ColumnSpacing = 2, RowSpacing = 2,
            VerticalAlignment = VerticalAlignment.Center
        };
        var first = new Border { Background = Gold };
        Grid.SetRowSpan(first, 2);
        var second = new Border { Background = Cream };
        Grid.SetColumn(second, 1);
        var third = new Border { Background = Copper };
        Grid.SetColumn(third, 1);
        Grid.SetRow(third, 1);
        mark.Children.AddRange([first, second, third]);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Children = { mark, title }
        };
    }

    private Control MakeChooser()
    {
        var browse = ActionButton("Choose folder…", () => _ = BrowseAsync(), true, "Ctrl+O");
        var scanPath = ActionButton("Scan path", () => _ = ScanAsync(path.Text ?? ""));
        var entry = Columns("*,Auto,Auto", path, scanPath, browse);
        entry.ColumnSpacing = 9;
        var actions = Columns("*,Auto", message, back);
        message.TextWrapping = TextWrapping.Wrap;
        var body = new StackPanel
        {
            Width = 665, Spacing = 18, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                Label("DOLENTE   /   DISK USAGE"), Wordmark(68),
                Text("Choose a drive or folder to see where its space goes.", 16, Muted),
                entry, Rule(), Label("LOCAL DRIVES"), drives, actions
            }
        };
        return new ScrollViewer { Content = body, Padding = new Thickness(28) };
    }

    private Control MakeProgress()
    {
        var bar = new ProgressBar { IsIndeterminate = true, Height = 3, Foreground = Gold, Background = Line };
        cancel.HorizontalAlignment = HorizontalAlignment.Left;
        return new StackPanel
        {
            Spacing = 20, Width = 620, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { Wordmark(42), Label("SCANNING"), progressStats, bar, progressPath, cancel }
        };
    }

    private Control MakeWorkspace()
    {
        var header = Columns("Auto,*,Auto,Auto,Auto", Wordmark(40), summary,
            ActionButton("Rescan", () => _ = ScanAsync(scan!.Root.Name), tip: "F5"),
            ActionButton("Drives", ChooseDrive), ActionButton("Scan folder…", () => _ = BrowseAsync(), true, "Ctrl+O"));
        header.ColumnSpacing = 10;
        summary.Margin = new Thickness(16, 0, 0, 0);

        var navigation = Columns("Auto,Auto,*,Auto", top, up, location, activity);
        navigation.ColumnSpacing = 8;
        location.Margin = new Thickness(8, 0, 0, 0);
        var filters = Columns("2.4*,1.45*,*,*,Auto", name, types, minimum, maximum, ActionButton("Clear", ClearFilters));
        filters.ColumnSpacing = 8;

        string[] labels = ["Tree", "Largest files", "Largest folders"];
        for (int i = 0; i < tabs.Length; i++)
        {
            var mode = (ViewMode)i;
            var tab = ActionButton(labels[i], () => SwitchMode(mode));
            tab.Background = Brushes.Transparent;
            tab.CornerRadius = new CornerRadius(0);
            tab.FontSize = 13;
            tab.Height = 40;
            tab.Padding = new Thickness(12, 0);
            tabs[i] = tab;
        }
        var tabBar = Columns("Auto,Auto,Auto,*", tabs);
        tabBar.VerticalAlignment = VerticalAlignment.Bottom;
        var mapHeader = Columns("*,Auto", mapLabel, more);
        var left = Rows("50,1,*", tabBar, Rule(), table.View);
        var right = Rows("50,1,10,*", mapHeader, Rule(), new Border(), map);
        var split = new GridSplitter
        {
            Background = Brushes.Transparent, Width = 15, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Stretch, ResizeDirection = GridResizeDirection.Columns,
            ResizeBehavior = GridResizeBehavior.PreviousAndNext
        };
        var panels = Columns("46*,25,54*", left, split, right);
        panels.ColumnDefinitions[0].MinWidth = 427;
        panels.ColumnDefinitions[2].MinWidth = 300;
        var footer = Columns("*,Auto,Auto", detail, issues, reveal);
        footer.ColumnSpacing = 10;
        var bottom = Columns("*,Auto", stats, Text("DOLENTE", 10.5, Hint));
        var layout = Rows("68,1,58,36,*,10,1,50,24", header, Rule(), navigation, filters,
            panels, new Border(), Rule(), footer, bottom);
        layout.Margin = new Thickness(24, 0, 24, 12);
        return layout;
    }

    private async Task LoadDrivesAsync()
    {
        var local = await Task.Run(() =>
        {
            var choices = new List<(string Path, string Caption)>();
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram)) continue;
                    if (OperatingSystem.IsLinux() && drive.Name.StartsWith("/snap/", StringComparison.Ordinal)) continue;
                    try
                    {
                        if (drive.IsReady && drive.TotalSize > 0)
                            choices.Add((drive.Name, $"{drive.Name}   ·   {Display.Size(drive.TotalSize)}"));
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return choices;
        });

        drives.Children.Clear();
        foreach (var choice in local)
        {
            var button = ActionButton(choice.Caption, () => _ = ScanAsync(choice.Path));
            button.Margin = new Thickness(0, 0, 9, 8);
            drives.Children.Add(button);
        }
        if (local.Count == 0) drives.Children.Add(Text("Enter a path above to scan a mounted drive.", 13, Muted));
    }

    private async Task BrowseAsync()
    {
        if (scanSource != null) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Choose a drive or folder", AllowMultiple = false
            });
            if (folders.Count == 0) return;
            if (folders[0].TryGetLocalPath() is not { } selected)
                throw new IOException("Select a folder mounted on this computer.");
            await ScanAsync(selected);
        }
        catch (Exception ex) { Fail(ex.Message); }
    }

    private void ShowPage(Control? page)
    {
        chooser.IsVisible = page == chooser;
        scanning.IsVisible = page == scanning;
        workspace.IsVisible = page == workspace;
        back.IsVisible = scan != null;
    }

    private void ChooseDrive()
    {
        message.Text = "";
        ShowPage(chooser);
        _ = LoadDrivesAsync();
        path.Focus();
    }

    private void Fail(string error)
    {
        ShowPage(chooser);
        message.Text = error;
    }

    private async void ShowIssues()
    {
        if (scan == null) return;
        var totals = scan.Progress;
        var note = $"{totals.SkippedLinks:N0} links or reparse points skipped. {totals.Errors:N0} read errors.";
        if (totals.Errors > 0) note += " Affected folders have partial totals. Showing the first 50 errors at most.";
        var box = new TextBox
        {
            IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            Text = string.Join(Environment.NewLine + Environment.NewLine, new[] { note }.Concat(scan.Warnings)),
            Foreground = Cream, Background = Field, BorderBrush = Line
        };
        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        var dialog = new Window
        {
            Title = "Scan details", Width = 590, Height = 350,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Palette.Background, Content = new Border { Padding = new Thickness(16), Child = box }
        };
        await dialog.ShowDialog(this);
    }
}
