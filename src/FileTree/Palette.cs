using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using System.Globalization;
using FileTree.Core;

namespace FileTree;

internal static class Palette
{
    public static readonly FontFamily Ink = new("avares://FileTree/Assets#Cormorant Garamond Light");
    public static readonly FontFamily Sans = new("avares://Avalonia.Fonts.Inter/Assets#Inter");
    public static readonly SolidColorBrush Background = Brush("#151619");
    public static readonly SolidColorBrush Surface = Brush("#201F1E");
    public static readonly SolidColorBrush Field = Brush("#141517");
    public static readonly SolidColorBrush Cream = Brush("#F6E8C9");
    public static readonly SolidColorBrush Gold = Brush("#E4BF79");
    public static readonly SolidColorBrush Muted = Brush("#C0B49F");
    public static readonly SolidColorBrush Line = Brush("#504332");
    public static readonly SolidColorBrush Hint = Brush("#A79E8F");
    public static readonly SolidColorBrush Copper = Brush("#D38B64");
    public static readonly SolidColorBrush Wine = Brush("#49261F");
    public static readonly SolidColorBrush Selected = Brush("#473829");
    public static readonly SolidColorBrush Hover = Brush("#2F2B26");
    public static readonly SolidColorBrush DarkText = Brush("#211912");
    public static readonly SolidColorBrush Primary = Brush("#DFB46B");
    public static readonly SolidColorBrush BorderColor = Brush("#6F5D43");

    public static SolidColorBrush Brush(string hex) => new(Color.Parse(hex));

    public static void Apply(Application app)
    {
        app.Resources["TextControlPlaceholderOpacity"] = 1d;
        foreach (var (key, color) in new (string, IBrush)[]
        {
            ("TextControlBackgroundPointerOver", Surface), ("TextControlBackgroundFocused", Field),
            ("TextControlForegroundFocused", Cream), ("TextControlBorderBrushFocused", Gold),
            ("TextControlBorderBrushPointerOver", Gold), ("TextControlForeground", Cream),
            ("ButtonBackgroundPointerOver", Hover), ("ButtonForegroundPointerOver", Cream),
            ("ButtonBackgroundPressed", Wine), ("ButtonBorderBrushPointerOver", Gold),
            ("ListBoxItemBackgroundPointerOver", Hover), ("ListBoxItemBackgroundSelected", Selected),
            ("ListBoxItemBackgroundSelectedPointerOver", Selected)
        }) app.Resources[key] = color;

        app.Styles.Add(new Style(s => s.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(TemplatedControl.PaddingProperty, new Thickness(0)),
                new Setter(Layoutable.MarginProperty, new Thickness(0)),
                new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0))
            }
        });
        foreach (var state in new[] { ":pointerover", ":selected", ":pressed" })
            app.Styles.Add(new Style(s => s.OfType<ListBoxItem>().Class(state).Template()
                .OfType<ContentPresenter>())
            {
                Setters = { new Setter(ContentPresenter.BackgroundProperty, state == ":pointerover" ? Hover : Selected) }
            });
        foreach (var state in new[] { ":pointerover", ":pressed" })
            app.Styles.Add(new Style(s => s.OfType<Button>().Class("primary").Class(state).Template()
                .OfType<ContentPresenter>())
            {
                Setters =
                {
                    new Setter(ContentPresenter.ForegroundProperty, DarkText),
                    new Setter(ContentPresenter.BackgroundProperty, state == ":pressed" ? Copper : Gold)
                }
            });
    }

    public static TextBlock Text(string text, double size = 13, IBrush? color = null, bool serif = false) => new()
    {
        Text = text, Foreground = color ?? Cream, FontSize = size, FontFamily = serif ? Ink : Sans,
        FontWeight = serif ? FontWeight.Medium : FontWeight.Normal,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };

    public static TextBlock Label(string text)
    {
        var label = Text(text, 10.5, Gold);
        label.LetterSpacing = 1.65;
        label.FontWeight = FontWeight.SemiBold;
        return label;
    }

    public static Button ActionButton(string caption, Action action, bool primary = false, string? tip = null)
    {
        var button = new Button
        {
            Content = caption, Background = primary ? Primary : Surface, Foreground = primary ? DarkText : Cream,
            BorderBrush = primary ? Primary : BorderColor, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2), Padding = new Thickness(14, 0), Height = 36,
            FontSize = 13, HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            FontWeight = primary ? FontWeight.SemiBold : FontWeight.Normal
        };
        if (primary) button.Classes.Add("primary");
        if (tip != null) ToolTip.SetTip(button, tip);
        button.Click += (_, _) => action();
        return button;
    }

    public static TextBox Input(string placeholder, string? description = null)
    {
        var box = new TextBox
        {
            PlaceholderText = placeholder, PlaceholderForeground = Hint, FontSize = 13,
            Foreground = Cream, Background = Field, BorderBrush = BorderColor, BorderThickness = new Thickness(1),
            Height = 36, CornerRadius = new CornerRadius(2), Padding = new Thickness(10, 0),
            VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(box, placeholder);
        if (description != null) ToolTip.SetTip(box, description);
        return box;
    }

    public static Grid Columns(string widths, params Control[] children)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(widths) };
        for (int i = 0; i < children.Length; i++)
        {
            Grid.SetColumn(children[i], i);
            grid.Children.Add(children[i]);
        }
        return grid;
    }

    public static Grid Rows(string heights, params Control[] children)
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions(heights) };
        for (int i = 0; i < children.Length; i++)
        {
            Grid.SetRow(children[i], i);
            grid.Children.Add(children[i]);
        }
        return grid;
    }

    public static Border Rule() => new() { Height = 1, Background = Line };

    public static void DrawText(DrawingContext dc, string name, double x, double y, double width,
        double size, IBrush color, bool right = false, bool serif = false, bool bold = false)
    {
        if (width < 5) return;
        var font = new Typeface(serif ? Ink : Sans, FontStyle.Normal,
            bold ? FontWeight.SemiBold : serif ? FontWeight.Medium : FontWeight.Normal);
        var text = new FormattedText(Clean(name), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            font, size, color)
        {
            MaxTextWidth = width, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = right ? TextAlignment.Right : TextAlignment.Left
        };
        dc.DrawText(text, new Point(x, y));
    }

    public static string Clean(string name) => name.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');

    public static void Glyph(DrawingContext dc, Point p, bool folder, IBrush color)
    {
        var pen = new Pen(color, 1.35);
        if (folder)
        {
            dc.DrawRectangle(null, pen, new Rect(p.X, p.Y + 3, 15, 10), 1, 1);
            dc.DrawLine(pen, p, new Point(p.X + 6, p.Y));
            dc.DrawLine(pen, p, new Point(p.X, p.Y + 4));
            dc.DrawLine(pen, new Point(p.X + 6, p.Y), new Point(p.X + 9, p.Y + 3));
        }
        else
        {
            dc.DrawRectangle(null, pen, new Rect(p.X + 2, p.Y, 11, 14), 1, 1);
            dc.DrawLine(pen, new Point(p.X + 4.5, p.Y + 6), new Point(p.X + 10, p.Y + 6));
            dc.DrawLine(pen, new Point(p.X + 4.5, p.Y + 9), new Point(p.X + 9, p.Y + 9));
        }
    }
}
