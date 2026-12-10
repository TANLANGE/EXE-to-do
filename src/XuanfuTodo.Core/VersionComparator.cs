using System.Globalization;

namespace XuanfuTodo.Core;

public static class VersionComparator
{
    public static bool IsNewer(string? latest, string? current)
    {
        if (!TryParse(latest, out var left) || !TryParse(current, out var right))
            return false;
        return Compare(left, right) > 0;
    }

    public static bool TryParse(string? text, out ParsedVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        var value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V'))
            value = value[1..];
        if (value.Length == 0)
            return false;

        string? pre = null;
        var dash = value.IndexOf('-');
        if (dash >= 0)
        {
            pre = value[(dash + 1)..];
            value = value[..dash];
            if (pre.Length == 0)
                pre = null;
        }

        var bits = value.Split('.');
        if (bits.Length == 0 || bits.Length > 4)
            return false;
        var numbers = new int[bits.Length];
        for (var i = 0; i < bits.Length; i++)
        {
            if (!int.TryParse(bits[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]) || numbers[i] < 0)
                return false;
        }

        version = new ParsedVersion(numbers, pre);
        return true;
    }

    public static int Compare(ParsedVersion left, ParsedVersion right)
    {
        var count = Math.Max(left.Numbers.Length, right.Numbers.Length);
        for (var i = 0; i < count; i++)
        {
            var a = i < left.Numbers.Length ? left.Numbers[i] : 0;
            var b = i < right.Numbers.Length ? right.Numbers[i] : 0;
            var cmp = a.CompareTo(b);
            if (cmp != 0)
                return cmp;
        }

        if (left.PreRelease == null && right.PreRelease == null)
            return 0;
        if (left.PreRelease == null)
            return 1;
        if (right.PreRelease == null)
            return -1;
        return ComparePre(left.PreRelease, right.PreRelease);
    }

    static int ComparePre(string left, string right)
    {
        var a = left.Split('.');
        var b = right.Split('.');
        var count = Math.Max(a.Length, b.Length);
        for (var i = 0; i < count; i++)
        {
            if (i >= a.Length)
                return -1;
            if (i >= b.Length)
                return 1;
            var aNum = int.TryParse(a[i], NumberStyles.None, CultureInfo.InvariantCulture, out var ai);
            var bNum = int.TryParse(b[i], NumberStyles.None, CultureInfo.InvariantCulture, out var bi);
            if (aNum && bNum)
            {
                var cmp = ai.CompareTo(bi);
                if (cmp != 0)
                    return cmp;
            }
            else if (aNum)
            {
                return -1;
            }
            else if (bNum)
            {
                return 1;
            }
            else
            {
                var cmp = string.CompareOrdinal(a[i], b[i]);
                if (cmp != 0)
                    return cmp;
            }
        }

        return 0;
    }
}

public readonly record struct ParsedVersion(int[] Numbers, string? PreRelease);
