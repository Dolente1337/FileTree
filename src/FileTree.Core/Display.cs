using System.Globalization;
using System.Text.RegularExpressions;

namespace FileTree.Core;

public static partial class Display
{
    private static readonly string[] Units = ["B", "KiB", "MiB", "GiB", "TiB", "PiB", "EiB"];

    public static string Size(long bytes)
    {
        double value = bytes;
        int index = 0;
        while (value >= 1024 && index < Units.Length - 1)
        {
            value /= 1024;
            index++;
        }
        return value.ToString(index == 0 || value >= 100 ? "0" : "0.##",
            CultureInfo.InvariantCulture) + " " + Units[index];
    }

    public static string Share(long bytes, long total)
    {
        if (total == 0 || bytes == 0) return "0%";
        double percent = 100d * bytes / total;
        return percent < 0.1 ? "<0.1%" : percent.ToString("0.#", CultureInfo.InvariantCulture) + "%";
    }

    [GeneratedRegex(@"^(\d+(?:[.,]\d+)?)\s*([kmgtpe]?)(i?b)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SizeExpression();

    public static bool TrySize(string? input, long fallback, out long bytes)
    {
        bytes = fallback;
        if (string.IsNullOrWhiteSpace(input)) return true;
        var match = SizeExpression().Match(input.Trim());
        if (!match.Success || !decimal.TryParse(match.Groups[1].Value.Replace(',', '.'),
            NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)) return false;
        int power = " KMGTPE".IndexOf(match.Groups[2].Value.ToUpperInvariant(), StringComparison.Ordinal);
        bool binary = match.Groups[3].Value.Length != 1;
        if (power == 0 && match.Groups[3].Value.Length == 2) return false;
        for (int i = 0; i < power && value <= long.MaxValue; i++)
            value *= binary ? 1024 : 1000;
        if (value > long.MaxValue) return false;
        bytes = (long)decimal.Ceiling(value);
        return true;
    }
}
