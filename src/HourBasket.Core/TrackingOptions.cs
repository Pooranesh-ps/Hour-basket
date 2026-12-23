namespace HourBasket.Core;

public sealed record TrackingOptions
{
    /// <summary>How long without input before the user counts as away.</summary>
    public TimeSpan IdleThreshold { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Whether watching a video counts as activity when there is no input.</summary>
    public bool CountVideoAsActive { get; init; } = true;

    /// <summary>
    /// How long a video can count without any input. Some tools keep the display on forever,
    /// and that must not fill a whole night.
    /// </summary>
    public TimeSpan MaxVideoWithoutInput { get; init; } = TimeSpan.FromHours(3);

    /// <summary>A longer silence between samples means the computer was asleep or the app was frozen.</summary>
    public TimeSpan MaxSampleGap { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>How often sessions are written to disk. A crash loses at most this much.</summary>
    public TimeSpan SaveInterval { get; init; } = TimeSpan.FromSeconds(30);

    public bool IsPaused { get; init; }

    public IReadOnlySet<string> ExcludedProcesses { get; init; } = new HashSet<string>();

    public IReadOnlySet<string> ExcludedDomains { get; init; } = new HashSet<string>();

    public IReadOnlyList<DailyLimit> DailyLimits { get; init; } = [];
}
