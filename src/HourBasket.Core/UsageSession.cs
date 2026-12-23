namespace HourBasket.Core;

/// <summary>An unbroken stretch of active use of one application, in UTC.</summary>
public sealed record UsageSession(Guid Id, AppIdentity App, DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End - Start;
}

/// <summary>
/// Time on one website. It always lies inside the browser's <see cref="UsageSession"/>, so it is a
/// breakdown of that session and never extra time.
/// </summary>
public sealed record WebsiteSession(
    Guid Id, Guid UsageSessionId, string Domain, DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End - Start;
}

/// <summary>A stretch when the computer was on and unlocked but nobody was using it.</summary>
public sealed record IdleSession(Guid Id, DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End - Start;
}

public sealed record SessionBatch(
    IReadOnlyCollection<UsageSession> Usage,
    IReadOnlyCollection<WebsiteSession> Websites,
    IReadOnlyCollection<IdleSession> Idle)
{
    public bool IsEmpty => Usage.Count == 0 && Websites.Count == 0 && Idle.Count == 0;
}
