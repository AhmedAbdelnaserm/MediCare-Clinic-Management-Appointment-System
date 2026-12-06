namespace MediCare.Common.Helper;

/// <summary>
/// Every clinic runs on one wall clock, whatever timezone the hosting server is
/// set to. Slots and appointments store that wall-clock time, so "now", "today"
/// and "is this in the past" have to be worked out on the same clock; on a UTC
/// server the local 17:00 visit otherwise stays "upcoming" for two hours after
/// it started. The zone comes from CLINIC_TIMEZONE, Africa/Cairo by default.
/// </summary>
public static class ClinicClock
{
    private static readonly TimeZoneInfo Zone = ResolveZone();

    /// <summary>Current clinic wall-clock time.</summary>
    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

    /// <summary>Today on the clinic clock.</summary>
    public static DateTime Today => Now.Date;

    /// <summary>Turns a value stored as UTC (CreationTime and friends) into clinic time.</summary>
    public static DateTime FromUtc(DateTime value) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value, DateTimeKind.Utc), Zone);

    private static TimeZoneInfo ResolveZone()
    {
        var id = Environment.GetEnvironmentVariable("CLINIC_TIMEZONE");

        if (string.IsNullOrWhiteSpace(id))
            id = "Africa/Cairo";

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
