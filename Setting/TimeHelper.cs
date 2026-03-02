public static class TimeHelper
{
    public static DateTime GetBangladeshNow()
    {
        TimeZoneInfo tzi = TimeZoneInfo.FindSystemTimeZoneById("Bangladesh Standard Time");
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tzi);
    }
}
