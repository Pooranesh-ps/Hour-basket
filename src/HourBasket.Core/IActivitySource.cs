namespace HourBasket.Core;

/// <summary>Reads the current activity from the operating system.</summary>
public interface IActivitySource
{
    AppIdentity? GetForegroundApp();

    ForegroundWindow GetForegroundWindow();

    TimeSpan GetTimeSinceLastInput();

    bool IsVideoPlaying();
}

/// <param name="Id">The window in front.</param>
/// <param name="OwnerId">The window it belongs to, or the same window when it stands alone.</param>
public readonly record struct ForegroundWindow(long Id, long OwnerId)
{
    /// <summary>Whether this is a prompt, menu or dialog of another window.</summary>
    public bool IsPrompt => Id != OwnerId;
}
