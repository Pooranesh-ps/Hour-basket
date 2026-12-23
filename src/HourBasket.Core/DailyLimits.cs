namespace HourBasket.Core;

/// <summary>How long the user plans to spend in one app or on one website each day.</summary>
/// <param name="Name">What the user calls it: the app's name or the domain.</param>
/// <param name="ProcessName">The app, or null for a website.</param>
/// <param name="Domain">The website, which includes everything under it, or null for an app.</param>
public sealed record DailyLimit(string Name, string? ProcessName, string? Domain, TimeSpan Time);

/// <param name="Remaining">What is left when the limit is close, or zero when it is reached.</param>
public sealed record LimitReminder(DailyLimit Limit, TimeSpan Remaining);

/// <summary>
/// Decides when to mention a daily limit: once shortly before it and once when it is reached.
/// After that it stays quiet until the next day, unless the user asked for more time.
/// </summary>
public sealed class DailyLimits(Func<DailyLimit, DateOnly, TimeSpan> getUsed)
{
    private static readonly TimeSpan Notice = TimeSpan.FromMinutes(3);

    private readonly Dictionary<string, State> _states = [];
    private DateOnly _day;

    private enum Stage
    {
        Nothing,
        Warned,
        Reached,
    }

    /// <param name="app">The app in front.</param>
    /// <param name="domain">The website in front, if the app is a browser that reports one.</param>
    /// <returns>What to tell the user now, or null.</returns>
    public LimitReminder? Check(IReadOnlyList<DailyLimit> limits, AppIdentity? app, string? domain, DateOnly today)
    {
        if (today != _day)
        {
            _day = today;
            _states.Clear();
        }

        foreach (var limit in limits)
        {
            if (!IsInFront(limit, app, domain))
            {
                continue;
            }

            var state = _states.GetValueOrDefault(Key(limit));
            if (state.Stage == Stage.Reached)
            {
                continue;
            }

            var remaining = limit.Time + state.Extra - getUsed(limit, today);
            if (remaining <= TimeSpan.Zero)
            {
                _states[Key(limit)] = state with { Stage = Stage.Reached };
                return new LimitReminder(limit, TimeSpan.Zero);
            }

            if (remaining <= Notice && state.Stage == Stage.Nothing)
            {
                _states[Key(limit)] = state with { Stage = Stage.Warned };
                return new LimitReminder(limit, remaining);
            }
        }

        return null;
    }

    /// <summary>Reminds once more after this much more time, counted from now.</summary>
    public void Extend(DailyLimit limit, TimeSpan time) => _states[Key(limit)] =
        new State(Stage.Warned, getUsed(limit, _day) + time - limit.Time);

    private static bool IsInFront(DailyLimit limit, AppIdentity? app, string? domain) =>
        limit.Domain is null
            ? string.Equals(limit.ProcessName, app?.ProcessName, StringComparison.OrdinalIgnoreCase)
            : domain is not null && Domains.IsOrIsUnder(domain, limit.Domain);

    // Includes the time, so a changed limit starts afresh.
    private static string Key(DailyLimit limit) => $"{limit.ProcessName}|{limit.Domain}|{limit.Time}";

    private readonly record struct State(Stage Stage, TimeSpan Extra);
}
