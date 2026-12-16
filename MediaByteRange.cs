using System.Globalization;

namespace HorizonArchive;

/// <summary>Parses one HTTP byte range for a local media response.</summary>
internal static class MediaByteRange
{
    internal enum Kind { Full, Partial, Unsatisfiable }
    internal readonly record struct Result(Kind Status, long Start, long Length);

    internal static Result Parse(string? header, long length)
    {
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        var full = new Result(Kind.Full, 0, length);
        if (string.IsNullOrWhiteSpace(header) || !header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return full;
        string value = header[6..].Trim();
        if (value.Contains(',')) return full; // Multiple ranges are not implemented; send a complete response.
        int dash = value.IndexOf('-');
        if (dash < 0 || dash != value.LastIndexOf('-')) return full;
        string left = value[..dash], right = value[(dash + 1)..];
        const NumberStyles style = NumberStyles.None;
        if (left.Length == 0)
        {
            if (!long.TryParse(right, style, CultureInfo.InvariantCulture, out long suffix)) return full;
            if (suffix == 0 || length == 0) return new(Kind.Unsatisfiable, 0, 0);
            long count = Math.Min(suffix, length);
            return new(Kind.Partial, length - count, count);
        }
        if (!long.TryParse(left, style, CultureInfo.InvariantCulture, out long start)) return full;
        long end;
        if (right.Length == 0) end = length - 1;
        else if (!long.TryParse(right, style, CultureInfo.InvariantCulture, out end)) return full;
        if (start >= length || end < start || length == 0) return new(Kind.Unsatisfiable, 0, 0);
        end = Math.Min(end, length - 1);
        return new(Kind.Partial, start, end - start + 1);
    }
}
