using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using FileTree.Core;
using static FileTree.Palette;

namespace FileTree;

internal sealed class StorageMap : Control
{
    private static readonly IBrush[] Colors =
    [
        Brush("#885037"), Brush("#495C58"), Brush("#755E37"), Brush("#554858"),
        Brush("#77423D"), Brush("#3F5163"), Brush("#615D40"), Brush("#634537"),
        Brush("#425457"), Brush("#745D4E"), Brush("#4D4C5B"), Brush("#694543")
    ];
    private static readonly IBrush Light = Brush("#FFF4DC");
    private static readonly IBrush Soft = Brush("#ECDCC5");
    private static readonly IBrush Wash = Brush("#22FFF0CC");
    private const int PageSize = 160;
    private readonly List<long> weights = [];
    private List<Tile> tiles = [];
    private Entry[] items = [];
    private Results? results;
    private int start;
    private int end;
    private int hovered = -1;
    private Entry? selected;
    private long total;

    public event Action<Entry>? Activated;
    public event Action<Entry?>? Hovered;
    public event Action<bool>? PageChanged;
    public bool HasPrevious => start > 0;
    public int TileCount => tiles.Count;

    public StorageMap()
    {
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Hand);
        SizeChanged += (_, _) => ArrangeTiles();
        PointerExited += (_, _) => Hover(-1);
        PointerMoved += (_, e) => Hover(Hit(e.GetPosition(this)));
        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) Activate(e.GetPosition(this));
        };
    }

    public void Show(Results view, Entry[] entries)
    {
        if (items == entries && results == view) return;
        results = view;
        items = entries;
        prefix.Clear();
        start = 0;
        SetPage();
    }

    public void Select(Entry? item)
    {
        selected = item;
        InvalidateVisual();
    }

    public void PreviousPage()
    {
        if (start == 0) return;
        prefix.Pop();
        start = Math.Max(0, start - PageSize);
        SetPage();
    }

    private void SetPage()
    {
        Hover(-1);
        weights.Clear();
        total = 0;
        end = Math.Min(items.Length, start + PageSize);
        for (int i = start; i < end; i++)
        {
            long bytes = results!.Count(items[i]).Bytes;
            weights.Add(bytes);
            total += bytes;
        }
        if (end < items.Length)
        {
            long rest = results!.Count(items[0].Parent!).Bytes - total - precedingBytes;
            if (rest > 0)
            {
                weights.Add(rest);
                total += rest;
            }
        }
        ArrangeTiles();
        PageChanged?.Invoke(HasPrevious);
    }

    private long precedingBytes => start == 0 ? 0 : prefix.Peek();
    private readonly Stack<long> prefix = new();

    private void ArrangeTiles()
    {
        tiles = Treemap.Layout(weights, new Area(0, 0, Bounds.Width, Bounds.Height));
        InvalidateVisual();
    }

    private int Hit(Point point)
    {
        foreach (var t in tiles)
            if (t.Bounds.Contains(point.X, point.Y)) return t.Index;
        return -1;
    }

    internal void Activate(Point point)
    {
        int index = Hit(point);
        if (index < 0) return;
        if (index + start < end) Activated?.Invoke(items[index + start]);
        else
        {
            prefix.Push(precedingBytes + total - weights[^1]);
            start = end;
            SetPage();
        }
    }

    private void Hover(int index)
    {
        if (hovered == index) return;
        hovered = index;
        var item = index >= 0 && start + index < end ? items[start + index] : null;
        Hovered?.Invoke(item);
        ToolTip.SetTip(this, index < 0 ? null : item == null ? $"Show {items.Length - end:N0} smaller entries" :
            $"{Clean(item.Name)}   ·   {Display.Size(weights[index])}   ·   {Display.Share(weights[index], total)}");
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        base.Render(dc);
        dc.DrawRectangle(Field, null, new Rect(Bounds.Size));
        if (tiles.Count == 0)
        {
            DrawText(dc, "No data to map", 20, 20, Bounds.Width - 40, 16, Muted);
            return;
        }
        foreach (var tile in tiles)
        {
            var (index, bounds) = tile;
            var (x, y, w, h) = bounds;
            if (w < 1 || h < 1) continue;
            var item = index + start < end ? items[index + start] : null;
            bool active = item != null && (item == selected || (item is Folder f && selected?.IsWithin(f) == true));
            var rect = new Rect(x + 1, y + 1, Math.Max(0, w - 2), Math.Max(0, h - 2));
            dc.DrawRectangle(item == null ? Surface : Colors[index % Colors.Length], null, rect);
            if (hovered == index || active)
                dc.DrawRectangle(hovered == index ? Wash : null, new Pen(active ? Gold : Cream, 2), rect);
            if (w < 40 || h < 22) continue;
            using var clip = dc.PushClip(rect);
            var name = item?.Name ?? $"{items.Length - end:N0} smaller items";
            var size = Display.Size(weights[index]);
            var share = Display.Share(weights[index], total);
            bool big = w >= 151 && h >= 110;
            double pad = big ? 15 : w > 95 && h > 53 ? 10 : 6;
            double width = w - pad * 2;
            if (big)
            {
                Glyph(dc, new Point(x + pad, y + pad + 2), item is Folder, Soft);
                DrawText(dc, share, x + pad, y + pad, width, 13, Light, right: true);
                double em = Math.Clamp(Math.Min(w / 6.7, h / 4.5), 22, 34);
                DrawText(dc, name, x + pad, y + h - pad - em * 1.28 - 21, width,
                    em, Light, serif: true);
                DrawText(dc, size, x + pad, y + h - pad - 16, width, 13, Soft);
            }
            else
            {
                DrawText(dc, name, x + pad, y + (h < 43 ? (h - 15) / 2 : pad), width, 12.5, Light, bold: true);
                if (h >= pad * 2 + 36 && w >= 78)
                    DrawText(dc, w > 155 ? $"{size}   ·   {share}" : size,
                        x + pad, y + pad + 19, width, 11.5, Soft);
            }
        }
    }
}
