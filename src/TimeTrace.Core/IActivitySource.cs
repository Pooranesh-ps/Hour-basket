namespace TimeTrace.Core;

/// <summary>Reads the current foreground app and idle time from the operating system.</summary>
public interface IActivitySource
{
    AppIdentity? GetForegroundApp();

    TimeSpan GetTimeSinceLastInput();
}
