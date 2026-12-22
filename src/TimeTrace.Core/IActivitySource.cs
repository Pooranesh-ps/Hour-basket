namespace TimeTrace.Core;

/// <summary>Reads the current activity from the operating system.</summary>
public interface IActivitySource
{
    AppIdentity? GetForegroundApp();

    TimeSpan GetTimeSinceLastInput();

    bool IsVideoPlaying();
}
