namespace FileTree.Core;

public readonly record struct Area(double X, double Y, double Width, double Height)
{
    public bool Contains(double x, double y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
}

public readonly record struct Tile(int Index, Area Bounds);

public static class Treemap
{
    // Squarify one descending sequence. We pack a strip along the shorter side
    // while adding the next entry improves its worst aspect ratio.
    public static List<Tile> Layout(IReadOnlyList<long> weights, Area bounds)
    {
        var tiles = new List<Tile>();
        if (bounds.Width <= 0 || bounds.Height <= 0) return tiles;

        double sum = 0;
        var order = new List<int>(weights.Count);
        for (int i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0) continue;
            sum += weights[i];
            order.Add(i);
        }
        if (sum == 0) return tiles;
        order.Sort((a, b) => weights[b] == weights[a] ? a.CompareTo(b) : weights[b].CompareTo(weights[a]));

        double scale = bounds.Width * bounds.Height / sum;
        var (x, y, width, height) = bounds;
        int start = 0;
        while (start < order.Count && width > 0 && height > 0)
        {
            bool vertical = width >= height;
            double side = vertical ? height : width;
            double largest = weights[order[start]] * scale;
            double area = largest;
            int end = start + 1;
            double worst = Aspect(side, area, largest, largest);
            while (end < order.Count)
            {
                double next = weights[order[end]] * scale;
                double ratio = Aspect(side, area + next, largest, next);
                if (ratio > worst) break;
                worst = ratio;
                area += next;
                end++;
            }

            double length = vertical ? width : height;
            double thickness = end == order.Count ? length : Math.Min(area / side, length);
            double offset = 0;
            for (int i = start; i < end; i++)
            {
                int index = order[i];
                double run = i == end - 1 ? side - offset : weights[index] * scale / thickness;
                var rect = vertical
                    ? new Area(x, y + offset, thickness, run)
                    : new Area(x + offset, y, run, thickness);
                tiles.Add(new Tile(index, rect));
                offset += run;
            }
            if (vertical) { x += thickness; width -= thickness; }
            else { y += thickness; height -= thickness; }
            start = end;
        }
        return tiles;
    }

    private static double Aspect(double side, double area, double largest, double smallest)
    {
        double square = area * area / (side * side);
        return Math.Max(largest / square, square / smallest);
    }
}
