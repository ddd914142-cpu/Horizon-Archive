namespace HorizonArchive;

internal static class CatalogUpdateSchedule
{
    internal static bool IsValid(string? value) => value is "off" or "startup" or "daily" or "weekly";
    internal static bool IsDue(string? mode, DateTimeOffset? lastSuccess, DateTimeOffset now)
    {
        if (!IsValid(mode)) throw new ArgumentException("Invalid catalogue update schedule.", nameof(mode));
        if (mode == "off") return false;
        if (mode == "startup" || lastSuccess is null) return true;
        if (lastSuccess.Value > now) return false;
        return now - lastSuccess.Value >= (mode == "daily" ? TimeSpan.FromDays(1) : TimeSpan.FromDays(7));
    }
}
