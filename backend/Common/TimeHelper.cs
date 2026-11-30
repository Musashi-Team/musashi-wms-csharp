namespace MusashiWms.Api.Common;

public static class TimeHelper
{
    private static readonly TimeZoneInfo JakartaTz = ResolveJakartaTimeZone();

    private static TimeZoneInfo ResolveJakartaTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Jakarta"); }
        catch
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); }
            catch { return TimeZoneInfo.Local; }
        }
    }

    public static DateTime LocalNow() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, JakartaTz);

    public static DateOnly LocalDate() => DateOnly.FromDateTime(LocalNow());

    public static DateTime ToLocal(DateTime utc)
    {
        var dt = utc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(utc, DateTimeKind.Utc) : utc.ToUniversalTime();
        return TimeZoneInfo.ConvertTimeFromUtc(dt, JakartaTz);
    }
}
