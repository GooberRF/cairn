namespace Cairn.Automation.Writing;

/// <summary>The lines two texts have in common.</summary>
internal static class LineDiff
{
    // bounds the memory (16 MB) and time for texts that have next to nothing in common
    private const int MaxDifferences = 2000;

    /// <summary>
    /// For each new line the old line it is, counted from 0, or null when it is new; the old lines go up. As few lines as
    /// possible are new (Myers' algorithm), unless the texts differ by thousands: then all between the first and the last
    /// difference are.
    /// </summary>
    public static int?[] Match(IReadOnlyList<string> before, IReadOnlyList<string> after)
    {
        var match = new int?[after.Count];
        int head = 0;
        while (head < before.Count && head < after.Count && before[head] == after[head]) { match[head] = head; head++; }
        int oldEnd = before.Count, newEnd = after.Count;
        while (oldEnd > head && newEnd > head && before[oldEnd - 1] == after[newEnd - 1]) match[--newEnd] = --oldEnd;
        int n = oldEnd - head, m = newEnd - head;
        if (n == 0 || m == 0) return match;

        // furthest[k] is how far into the old lines a path on diagonal k (old minus new) gets with d differences
        int limit = Math.Min(n + m, MaxDifferences), middle = limit + 1;
        var furthest = new int[(2 * limit) + 3];
        var steps = new List<int[]>();
        for (int d = 0; d <= limit; d++)
        {
            steps.Add(furthest[(middle - d - 1)..(middle + d + 2)]);
            for (int k = -d; k <= d; k += 2)
            {
                int x = k == -d || (k != d && furthest[middle + k - 1] < furthest[middle + k + 1]) ? furthest[middle + k + 1] : furthest[middle + k - 1] + 1;
                while (x < n && x - k < m && x - k >= 0 && before[head + x] == after[head + x - k]) x++;
                furthest[middle + k] = x;
                if (x >= n && x - k >= m)
                {
                    Follow(steps, n, m, (o, a) => match[head + a] = head + o);
                    return match;
                }
            }
        }
        return match;
    }

    /// <summary>Goes the shortest path back from the end and reports the lines both texts have.</summary>
    private static void Follow(List<int[]> steps, int x, int y, Action<int, int> same)
    {
        for (int d = steps.Count - 1; d >= 0; d--)
        {
            int[] furthest = steps[d];
            int k = x - y, middle = d + 1;
            int from = k == -d || (k != d && furthest[middle + k - 1] < furthest[middle + k + 1]) ? k + 1 : k - 1;
            int startX = d == 0 ? 0 : furthest[middle + from], startY = d == 0 ? 0 : startX - from;
            while (x > startX && y > startY) same(--x, --y);
            (x, y) = (startX, startY);
        }
    }
}
