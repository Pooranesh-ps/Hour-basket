namespace TimeTrace.Core;

/// <summary>An unbroken stretch of active use of one application, in UTC.</summary>
public sealed record UsageSession(Guid Id, AppIdentity App, DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End - Start;
}
