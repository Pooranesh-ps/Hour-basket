namespace HourBasket.Core;

/// <summary>What the computer was doing at one moment.</summary>
/// <param name="ForegroundApp">The app in front, or null when there is none that should be counted.</param>
/// <param name="Domain">The website open in that app, or null when it is not a browser or the site is unknown.</param>
/// <param name="TimeSinceLastInput">Time since the last keyboard or mouse input.</param>
/// <param name="IsVideoPlaying">Whether an app is keeping the display on, as video players do.</param>
public sealed record ActivitySample(
    DateTimeOffset Time,
    AppIdentity? ForegroundApp,
    string? Domain,
    TimeSpan TimeSinceLastInput,
    bool IsVideoPlaying);
