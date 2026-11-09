namespace FastBuddy.Core.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
    TimeZoneInfo LocalZone { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    public TimeZoneInfo LocalZone => TimeZoneInfo.Local;
}
