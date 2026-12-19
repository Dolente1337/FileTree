using System.Diagnostics;
using System.IO.Enumeration;

namespace FileTree.Core;

public sealed record ScanProgress(string Path, long Bytes, long Files, int Folders,
    int SkippedLinks, int Errors, TimeSpan Elapsed);

public sealed record ScanResult(Folder Root, ScanProgress Progress, IReadOnlyList<string> Warnings);

public static class Scanner
{
    public static Task<ScanResult> ScanAsync(string path, IProgress<ScanProgress>? progress = null,
        CancellationToken token = default) => Task.Run(() => Scan(path, progress, token), token);

    private static ScanResult Scan(string path, IProgress<ScanProgress>? progress, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var attributes = File.GetAttributes(fullPath);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Choose the original folder instead of a link or junction.");
        if (!attributes.HasFlag(FileAttributes.Directory))
            throw new IOException("Choose a folder or drive to scan.");

        var root = new Folder(fullPath, null);
        var clock = Stopwatch.StartNew();
        var lastUpdate = TimeSpan.Zero;
        var pending = new Stack<(Folder Folder, bool Finish)>();
        var warnings = new List<string>();
        long files = 0, bytes = 0;
        int folders = 0, skipped = 0, errors = 0;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = false,
            AttributesToSkip = 0,
            BufferSize = 64 * 1024
        };

        ScanProgress Snapshot(string current) =>
            new(current, bytes, files, folders, skipped, errors, clock.Elapsed);

        void Report(string current)
        {
            if (progress == null || clock.Elapsed - lastUpdate < TimeSpan.FromMilliseconds(100)) return;
            lastUpdate = clock.Elapsed;
            progress.Report(Snapshot(current));
        }

        void Warn(Folder folder, string location, Exception error)
        {
            folder.Incomplete = true;
            errors++;
            if (warnings.Count < 50) warnings.Add($"{location} — {error.Message}");
        }

        pending.Push((root, false));
        progress?.Report(Snapshot(fullPath));
        while (pending.TryPop(out var next))
        {
            token.ThrowIfCancellationRequested();
            var folder = next.Folder;
            if (next.Finish)
            {
                folder.Finish();
                continue;
            }

            var current = folder.FullPath;
            Report(current);
            pending.Push((folder, true));
            try
            {
                // Recheck queued directories. A junction can replace a folder during a scan.
                if (File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                {
                    folder.Incomplete = true;
                    skipped++;
                    continue;
                }

                Entry? Read(ref FileSystemEntry item)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                        {
                            skipped++;
                            return null;
                        }
                        var name = item.FileName.ToString();
                        if (item.IsDirectory)
                        {
                            if (OperatingSystem.IsLinux() && current == "/" && name is "proc" or "sys" or "dev")
                                return null;
                            return new Folder(name, folder);
                        }
                        return new Entry(name, folder, item.Length);
                    }
                    catch (Exception ex) when (IsFileError(ex))
                    {
                        Warn(folder, Path.Join(current, item.FileName), ex);
                        return null;
                    }
                }

                foreach (var item in new FileSystemEnumerable<Entry?>(current, Read, options))
                {
                    if (item == null) continue;
                    folder.Add(item);
                    if (item is Folder child)
                    {
                        folders++;
                        pending.Push((child, false));
                    }
                    else
                    {
                        files++;
                        bytes += item.Bytes;
                    }
                    if (((files + folders) & 255) == 0) Report(current);
                }
            }
            catch (Exception ex) when (IsFileError(ex) && folder != root)
            {
                Warn(folder, current, ex);
            }
        }

        token.ThrowIfCancellationRequested();
        var final = Snapshot(fullPath);
        progress?.Report(final);
        return new ScanResult(root, final, warnings);
    }

    private static bool IsFileError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or System.Security.SecurityException;
}
