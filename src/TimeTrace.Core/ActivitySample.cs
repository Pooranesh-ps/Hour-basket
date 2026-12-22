namespace TimeTrace.Core;

/// <summary>What the computer was doing at one moment.</summary>
/// <param name="ForegroundApp">The app in front, or null when there is none, such as on the lock screen.</param>
/// <param name="TimeSinceLastInput">Time since the last keyboard or mouse input.</param>
public sealed record ActivitySample(
    DateTimeOffset Time,
    AppIdentity? ForegroundApp,
    TimeSpan TimeSinceLastInput);
