using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FileTree;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        string? output = args.Length == 1 ? Path.GetFullPath(args[0]) : null;
        if (output != null) Directory.CreateDirectory(output);
        var lifetime = new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().SetupWithLifetime(lifetime);
        var window = (MainWindow)lifetime.MainWindow!;
        window.ShowInTaskbar = false;
        window.Opened += async (_, _) =>
        {
            int code = 1;
            try
            {
                await ExerciseAsync(window, output);
                code = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { lifetime.Shutdown(code); }
        };
        return lifetime.Start([]);
    }

    private static async Task ExerciseAsync(MainWindow window, string? output)
    {
        var temp = Directory.CreateTempSubdirectory("filetree-ui-");
        try
        {
            string root = Path.Combine(temp.FullName, "Studio");
            void Add(string name, int kib)
            {
                var path = Path.Join(root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var file = File.Create(path);
                file.SetLength(1024L * kib);
            }

            Add("Footage/Coastline.mov", 25880);
            Add("Footage/Old town.mov", 16440);
            Add("Footage/Exports/Evening.mp4", 8610);
            Add("Footage/Exports/Title sequence.mp4", 6630);
            Add("Footage/Exports/Preview.mp4", 3140);
            Add("Footage/Harbour.mov", 12260);
            Add("Footage/City lights.mov", 7530);
            Add("Recordings/Nocturne.wav", 20130);
            Add("Recordings/Recital.wav", 16100);
            Add("Recordings/Room tone.wav", 8680);
            Add("Photographs/Portraits/Session 01.dng", 10902);
            Add("Photographs/Landscapes/November.dng", 13120);
            Add("Photographs/Landscapes/First snow.dng", 6980);
            Add("Sketches.zip", 18500);
            Add("Illustrations/Cover.psd", 9640);
            Add("Illustrations/Poster.psd", 5340);
            Add("Mixes/Concert.flac", 11225);
            Add("Scores/Concerto.pdf", 5460);
            Add("Scores/Prelude.pdf", 2150);
            Add("Catalogue.pdf", 4930);
            Add("Notes/Production.pdf", 717);
            Add("Notes/Set list.txt", 1);
            for (int i = 1; i <= 105; i++) Add($"Scores/Parts/Part {i:D3}.pdf", 14 + i);

            IEnumerable<T> All<T>() where T : Control => window.GetVisualDescendants().OfType<T>();
            void Click(string caption) => All<Button>().Single(b => b.Content?.ToString() == caption)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            bool Has(string caption) => All<TextBlock>().Any(x => x.Text == caption && x.IsEffectivelyVisible);
            async Task WaitFor(Func<bool> ready, string assertion)
            {
                for (int i = 0; i < 150 && !ready(); i++) await Task.Delay(50);
                if (!ready()) throw new Exception($"Timed out: {assertion}");
                Console.WriteLine($"PASS {assertion}");
            }

            async Task Capture(string filename)
            {
                if (output == null) return;
                await Task.Delay(150);
                var view = (Control)window.Content!;
                var size = new PixelSize((int)view.Bounds.Width, (int)view.Bounds.Height);
                using var image = new RenderTargetBitmap(size, new Vector(96, 96));
                image.Render(view);
                image.Save(Path.Join(output, filename), PngBitmapEncoderOptions.Default);
            }

            await Capture("welcome.png");
            await window.ScanAsync(root);
            var map = All<StorageMap>().Single();
            var list = All<ListBox>().Single();
            await WaitFor(() => map.TileCount == 9 && list.ItemCount == 9, "scan and treemap");
            list.SelectedIndex = 0;
            list.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Right });
            await WaitFor(() => list.ItemCount == 14, "expand folder");
            await Capture("overview.png");
            list.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Left });
            await WaitFor(() => list.ItemCount == 9, "collapse folder");
            map.Activate(new Point(18, 18));
            await WaitFor(() => Has("Studio   /   Footage") && list.ItemCount == 5, "treemap navigation");
            await Capture("folder.png");
            Click("Up");
            await WaitFor(() => Has("Studio"), "parent navigation");
            Click("Largest files");
            await WaitFor(() => list.ItemCount == 100, "largest files and limit");
            list.SelectedIndex = 0;
            await Capture("largest.png");
            var type = All<TextBox>().Single(x => x.PlaceholderText?.StartsWith("Type,") == true);
            type.Text = "mov, mp4";
            await WaitFor(() => list.ItemCount == 7 && map.TileCount == 1, "extension filter updates both views");
            Click("Clear");
            await WaitFor(() => list.ItemCount == 100 && map.TileCount == 9, "clear filter");
            Click("Largest folders");
            await WaitFor(() => list.ItemCount == 11, "recursive folders");
            Click("Name");
            await WaitFor(() => All<Button>().Any(b => b.Content?.ToString() == "Name ↑"), "sort by name");
            var retry = window.ScanAsync(root);
            Click("Cancel scan");
            await retry;
            await WaitFor(() => Has("Scan cancelled. Showing the previous scan.") && list.ItemCount == 11,
                "cancel rescan without losing the index");
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await Capture("compact.png");
            await window.ScanAsync(Path.Join(root, "Missing"));
            await WaitFor(() => All<Button>().Any(x => x.Content?.ToString() == "Back to results" &&
                x.IsEffectivelyVisible), "missing root preserves previous results");
            Click("Back to results");
            await WaitFor(() => Has("Studio"), "recover previous scan");
        }
        finally { temp.Delete(true); }
    }
}
