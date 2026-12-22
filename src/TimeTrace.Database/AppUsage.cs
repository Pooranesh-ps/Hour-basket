namespace TimeTrace.Database;

public sealed record AppUsage(string ProcessName, string DisplayName, TimeSpan Duration);
