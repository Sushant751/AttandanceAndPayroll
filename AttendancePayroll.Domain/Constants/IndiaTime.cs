namespace AttendancePayroll.Domain.Constants;

/// <summary>
/// Centralized Indian Standard Time (IST = UTC+05:30) helper used for all attendance shift windows,
/// business dates, late/early calculations, and Indian UI time formatting.
/// </summary>
public static class IndiaTime
{
    public static TimeZoneInfo Zone { get; } = ResolveZone();

    private static TimeZoneInfo ResolveZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }
        catch
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            }
            catch
            {
                return TimeZoneInfo.CreateCustomTimeZone(
                    "India Standard Time",
                    TimeSpan.FromHours(5.5),
                    "(UTC+05:30) Chennai, Kolkata, Mumbai, New Delhi",
                    "IST");
            }
        }
    }

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

    public static DateTime Today => Now.Date;

    public static DateTime FromUtc(DateTime utc)
    {
        var normalized = utc.Kind == DateTimeKind.Local
            ? utc.ToUniversalTime()
            : DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(normalized, Zone);
    }

    public static DateTime ToUtc(DateTime istDateTime)
    {
        var unspecified = DateTime.SpecifyKind(istDateTime, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, Zone);
    }
}
