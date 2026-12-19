# FileTree

[![Build and test](https://github.com/Dolente1337/FileTree/actions/workflows/build.yml/badge.svg)](https://github.com/Dolente1337/FileTree/actions/workflows/build.yml)
[![MIT license](https://img.shields.io/badge/license-MIT-dfb46b)](LICENSE)

A desktop disk usage analyzer from [Dolente](https://dolente.se/). Scan a drive or folder, see what takes up space and jump to the files in your system file manager. FileTree runs locally on Windows and Linux.

![An expanded folder in FileTree, with its size highlighted on the treemap](website/filetree/overview.png)

## Install

Download the archive for your platform from [GitHub Releases](https://github.com/Dolente1337/FileTree/releases/latest). The x64 packages include .NET. Keep the extracted directory together.

| Platform | Download | Run |
| --- | --- | --- |
| Windows 10 or 11 x64 | [FileTree-1.0.0-win-x64.zip](https://github.com/Dolente1337/FileTree/releases/download/v1.0.0/FileTree-1.0.0-win-x64.zip) | Extract all, then open `FileTree.exe`. |
| Linux x64 | [FileTree-1.0.0-linux-x64.tar.gz](https://github.com/Dolente1337/FileTree/releases/download/v1.0.0/FileTree-1.0.0-linux-x64.tar.gz) | Use the commands below on a glibc desktop with X11 or XWayland. |

```sh
tar -xzf FileTree-1.0.0-linux-x64.tar.gz
./FileTree/FileTree
```

On Linux, use a desktop with fontconfig, X11 libraries and a file manager. FileTree requests file selection via `org.freedesktop.FileManager1` using `gdbus`, with `xdg-open` as a fallback for opening the containing directory.

Compare your archive with **SHA256SUMS** on the release page using `Get-FileHash .\FileTree-1.0.0-win-x64.zip` in PowerShell or `sha256sum FileTree-1.0.0-linux-x64.tar.gz` on Linux.

## Explore a scan

- Choose a local drive, browse to a folder, enter a path or supply a directory as the first command-line argument. Progress includes bytes, files, folders, elapsed time and the current path. Cancel a rescan to keep your previous results.
- Click a folder on the map or double-click it in the tree to browse. Use **Root** and **Up** to go back. Selecting a file on the map highlights its row. Hover for names that do not fit.
- Expand a folder with the disclosure arrow. Sort siblings by name, size, share or file count. Drag the divider to adjust the two panes.
- **Largest files** and **Largest folders** show up to 100 entries across the current subtree. The column headings sort that shortlist. Nested folders can overlap in these rankings.
- Select an item and choose **Show in file manager**. Double-clicking a file also reveals it. FileTree has no delete or cleanup commands.

![Browsing Footage with the map and tree updated to match the folder](website/filetree/folder.png)

### Filters

| Field | Example | Meaning |
| --- | --- | --- |
| Search names | `concert` | Case-insensitive substring in a file or folder name. A matching folder includes its descendants. |
| Type | `jpg, png` | Multiple extensions, including compound suffixes such as `tar.gz`. Use `-` for no extension. |
| Min size | `100 MB` | Include files of at least 100,000,000 bytes. |
| Max size | `1.5 GiB` | Include files of up to 1,610,612,736 bytes. |

Filters combine and update the map, counts and folder totals using the existing scan. Plain sizes are bytes. KB, MB and GB use powers of 1000. KiB, MiB, GiB and abbreviations such as 1G use powers of 1024.

### Keyboard

| Shortcut | Action |
| --- | --- |
| Ctrl+O / Ctrl+F | Choose a folder / focus search |
| Left / Right | Collapse / expand the selected folder |
| Enter / Ctrl+Enter | Browse or reveal / show in file manager |
| Alt+Up / F5 | Go up / rescan the original location |
| Esc | Cancel the scan, return from the drive picker or clear filters |

### Interpreting sizes

An entry's share is relative to the visible folder's filtered byte total. The map shows its immediate children, with area proportional to logical size. For folders with over 160 entries, a smaller-items tile groups the remainder. Click it to explore the next group at its own scale. Zero-byte files remain in the tree.

FileTree sums logical file lengths, including hidden files. Each hard-linked name counts separately. Sparse files, compression, reserved space and block allocation can make filesystem usage differ. A scan is a snapshot. Rescan after moving files.

Symbolic links and Windows reparse points, including junctions, are skipped. Select the original directory as a scan root. On a scan of Linux `/`, FileTree skips the virtual trees `/proc`, `/sys` and `/dev`. Other mounted directories may be included. If an entry cannot be read, affected folders are marked and scan details list up to 50 errors. An unreadable root returns to the picker.

## Privacy and implementation

FileTree reads directory metadata without opening file contents. The index lives in memory and is discarded on exit. There is no telemetry, online service, account, persistent scan history or automatic update check. Paths you select can themselves refer to network mounts managed by your OS.

The C# scanner walks directories iteratively on a worker thread. Files keep a basename and a parent reference. Filtering and sorting run off the UI thread, rows are virtualized and the largest-item views keep a bounded priority queue. The treemap is drawn with Avalonia and shares its layout geometry with hit testing.

## Build and test

Install the .NET 10 SDK. From the repository root, run

```sh
dotnet build FileTree.slnx -c Release
dotnet run --project tests/FileTree.Tests -c Release --no-build
dotnet run --project tests/FileTree.Smoke -c Release --no-build
dotnet run --project src/FileTree -c Release --no-build
```

The first test executable checks scanning, permissions, filters, large indexes, sorting and map geometry. The second runs the actual desktop window against a temporary set of files. On headless Linux prefix the UI test command with `xvfb-run -a`. To reproduce the screenshots, append `-- artifacts/screenshots` to the UI test command. Check any drive details in the welcome image before sharing it.

To create self-contained builds, run

```sh
dotnet publish src/FileTree -c Release -r win-x64 --self-contained true -o artifacts/win-x64
dotnet publish src/FileTree -c Release -r linux-x64 --self-contained true -o artifacts/linux-x64
```

GitHub Actions builds and tests both targets, launches the published executables and creates portable archives. The release job runs after both targets pass on a main-branch push with a release commit matching the project version.

## License

FileTree is available under the [MIT license](LICENSE). Cormorant Garamond and Inter are distributed under the SIL Open Font License. See [notices](notices/) for the fonts, .NET runtime, Avalonia and graphics libraries.
