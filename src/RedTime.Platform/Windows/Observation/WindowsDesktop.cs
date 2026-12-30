using RedTime.Core.Tracking;

namespace RedTime.Platform.Observation;

public sealed class WindowsDesktop : IDesktop
{
    public IProcessSource Processes { get; } = new WindowsProcessSource();

    public uint GetForegroundProcessId(out bool isLoading) => UserActivity.GetForegroundProcessId(out isLoading);

    public TimeSpan GetIdleTime() => UserActivity.GetIdleTime();

    public bool IsDisplayRequired() => UserActivity.IsDisplayRequired();

    public bool IsSessionLocked() => UserActivity.IsSessionLocked();

    public ClockReading ReadClock() => new(DateTimeOffset.UtcNow, Environment.TickCount64);
}
