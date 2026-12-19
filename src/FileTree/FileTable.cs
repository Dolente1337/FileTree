using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using FileTree.Core;
using static FileTree.Palette;

namespace FileTree;

internal sealed class FileTable
{
    private readonly Button[] headers = new Button[4];
    private readonly string[] labels = ["Name", "Size", "Share", "Files"];
    private readonly ListBox list = new()
    {
        Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0)
    };
    private readonly TextBlock empty = Text("This folder is empty.", 14, Muted);
    private Results? results;
    private ISet<Folder> expanded = new HashSet<Folder>();
    private List<Row> rows = [];
    private long total;
    private bool tree;
    private Sort sort = new(Column.Size, true);

    public Control View { get; }
    public event Action<Column>? Sorted;
    public event Action<Folder>? Toggle;
    public event Action<Entry>? Activated;
    public event Action<Entry?>? Selected;
    public Entry? Selection => (list.SelectedItem as Row?)?.Item;
    public int Count => rows.Count;

    public FileTable()
    {
        for (int i = 0; i < headers.Length; i++)
        {
            var col = (Column)i;
            var button = ActionButton(labels[i], () => Sorted?.Invoke(col));
            button.Background = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            button.Padding = new Thickness(6, 0);
            button.FontSize = 12;
            headers[i] = button;
        }
        var header = Columns("*,97,93,76", headers);
        header.Margin = new Thickness(2, 0, 10, 0);
        list.ItemTemplate = new FuncDataTemplate<Row>((_, _) => new ItemView(this), supportsRecycling: true);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        list.SelectionChanged += (_, _) => Selected?.Invoke(Selection);
        list.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (Selection is not { } item) return;
            if (e.KeyModifiers != KeyModifiers.None) return;
            if (e.Key == Key.Enter) Activated?.Invoke(item);
            else if (item is Folder folder && tree &&
                ((e.Key == Key.Left && expanded.Contains(folder)) ||
                 (e.Key == Key.Right && !expanded.Contains(folder)))) Toggle?.Invoke(folder);
            else return;
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        empty.HorizontalAlignment = HorizontalAlignment.Center;
        View = Rows("36,1,*", header, Rule(), new Panel { Children = { list, empty } });
    }

    public void SetRows(Results view, List<Row> items, ISet<Folder> open, long bytes, Sort by, bool isTree)
    {
        results = view;
        expanded = open;
        total = bytes;
        tree = isTree;
        sort = by;
        for (int i = 0; i < headers.Length; i++)
        {
            bool active = i == (int)sort.Column;
            headers[i].Content = labels[i] + (active ? sort.Descending ? " ↓" : " ↑" : "");
            headers[i].Foreground = active ? Gold : Muted;
        }
        rows = items;
        list.SelectedIndex = -1;
        list.ItemsSource = rows;
        empty.Text = view.Filter.Active ? "No matches. Try clearing the filters." :
            isTree ? "This folder is empty." : "No entries in this view.";
        empty.IsVisible = items.Count == 0;
    }

    public bool Select(Entry entry)
    {
        int index = rows.FindIndex(x => x.Item == entry);
        if (index == -1) return false;
        list.SelectedIndex = index;
        list.ScrollIntoView(index);
        return true;
    }

    private sealed class ItemView : Control
    {
        private readonly FileTable table;
        private double Indent => DataContext is Row row ? Math.Min(row.Depth * 17, Math.Max(0, Bounds.Width - 380)) : 0;

        public ItemView(FileTable table)
        {
            this.table = table;
            Height = 35;
            ClipToBounds = true;
            DataContextChanged += (_, _) =>
            {
                if (DataContext is not Row row) return;
                ToolTip.SetTip(this, Clean(row.Item.FullPath));
                var count = table.results!.Count(row.Item);
                AutomationProperties.SetName(this, $"{Clean(row.Item.Name)}, {Display.Size(count.Bytes)}, {count.Files} files");
                InvalidateVisual();
            };
            PointerPressed += (_, e) =>
            {
                if (DataContext is not Row row || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
                if (table.tree && row.Item is Folder folder && e.GetPosition(this).X <= Indent + 26)
                {
                    if (e.ClickCount == 1) table.Toggle?.Invoke(folder);
                    e.Handled = true;
                }
                else if (e.ClickCount == 2) table.Activated?.Invoke(row.Item);
            };
        }

        public override void Render(DrawingContext dc)
        {
            base.Render(dc);
            if (DataContext is not Row row || table.results == null) return;
            var item = row.Item;
            var data = table.results.Count(item);
            var folder = item as Folder;
            double width = Bounds.Width - 12;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
            double left = table.tree ? Indent + 7 : 6;
            if (table.tree && folder != null && table.results.Children(folder).Count != 0)
            {
                var pen = new Pen(Muted, 1.5);
                bool down = table.expanded.Contains(folder);
                var center = new Point(left + 6, 17);
                dc.DrawLine(pen, center + (down ? new Point(-4, -2) : new Point(-2, -4)),
                    center + (down ? new Point(0, 2) : new Point(2, 0)));
                dc.DrawLine(pen, center + (down ? new Point(0, 2) : new Point(2, 0)),
                    center + (down ? new Point(4, -2) : new Point(-2, 4)));
            }
            if (table.tree) left += 19;
            Glyph(dc, new Point(left, 10), folder != null, folder == null ? Hint : Gold);
            string label = folder?.Incomplete == true ? "⚠ " + item.Name : item.Name;
            DrawText(dc, label, left + 24, 9, width - 273 - left - 24, 13, folder == null ? Muted : Cream);
            DrawText(dc, Display.Size(data.Bytes), width - 264, 9, 91, 12.5, Cream, right: true);
            double fraction = table.total == 0 ? 0 : (double)data.Bytes / table.total;
            DrawText(dc, Display.Share(data.Bytes, table.total), width - 161, 6, 80, 12, Muted, right: true);
            dc.DrawRectangle(Line, null, new Rect(width - 144, 25, 63, 2));
            dc.DrawRectangle(Gold, null, new Rect(width - 144, 25, 63 * fraction, 2));
            DrawText(dc, data.Files.ToString("N0"), width - 77, 9, 72, 12.5, Muted, right: true);
        }
    }
}
