using System.ComponentModel;
using System.Diagnostics;
using FileTree.Core;

namespace FileTree;

internal static class FileManager
{
    public static async Task RevealAsync(Entry item)
    {
        string path = item.FullPath;
        if (!Path.Exists(path)) throw new IOException("This item has moved. Rescan the folder to refresh the list.");
        if (OperatingSystem.IsWindows())
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "explorer.exe")) { UseShellExecute = false };
            if (item is Folder) info.ArgumentList.Add(path);
            else info.Arguments = $"/select,\"{path}\"";
            using var explorer = Process.Start(info);
            return;
        }

        if (item is not Folder)
        {
            try
            {
                string uri = new Uri(path).AbsoluteUri.Replace("'", "%27");
                if (await RunAsync("gdbus", "call", "--session", "--dest", "org.freedesktop.FileManager1",
                    "--object-path", "/org/freedesktop/FileManager1", "--method",
                    "org.freedesktop.FileManager1.ShowItems", $"['{uri}']", "")) return;
            }
            catch (Win32Exception) { }
            path = Path.GetDirectoryName(path)!;
        }
        if (!await RunAsync("xdg-open", path))
            throw new IOException("No file manager responded. Check the desktop file manager settings.");
    }

    private static async Task<bool> RunAsync(string command, params string[] arguments)
    {
        var info = new ProcessStartInfo(command) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new IOException($"Could not start {command}.");
        await process.WaitForExitAsync();
        return process.ExitCode == 0;
    }
}
