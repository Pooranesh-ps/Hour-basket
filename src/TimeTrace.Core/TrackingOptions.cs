namespace TimeTrace.Core;

public sealed record TrackingOptions
{
    /// <summary>How often the foreground app is checked.</summary>
    public TimeSpan SampleInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>How long without input before the user counts as away.</summary>
    public TimeSpan IdleThreshold { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>A longer silence between samples means the computer was asleep or the app was frozen.</summary>
    public TimeSpan MaxSampleGap { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>How often sessions are written to disk. A crash loses at most this much.</summary>
    public TimeSpan SaveInterval { get; init; } = TimeSpan.FromSeconds(30);
}
