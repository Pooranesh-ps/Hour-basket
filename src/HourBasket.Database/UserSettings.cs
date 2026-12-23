using System.Globalization;
using HourBasket.Core;

namespace HourBasket.Database;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>Everything the user can change that is not an exclusion.</summary>
public sealed record UserSettings
{
    public static readonly TimeSpan MinIdleThreshold = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan MaxIdleThreshold = TimeSpan.FromHours(1);

    public TimeSpan IdleThreshold { get; init; } = TimeSpan.FromSeconds(60);

    public bool CountVideoAsActive { get; init; } = true;

    public bool IsPaused { get; init; }

    public AppTheme Theme { get; init; } = AppTheme.System;

    /// <summary>Whether the welcome was shown.</summary>
    public bool IsIntroduced { get; init; }
}

public sealed partial class UsageDatabase
{
    public UserSettings LoadSettings()
    {
        var values = new Dictionary<string, string>();
        using (var command = CreateCommand("SELECT key, value FROM settings"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                values[reader.GetString(0)] = reader.GetString(1);
            }
        }

        // A value that can't be read falls back to its default instead of stopping the app.
        var defaults = new UserSettings();
        return new UserSettings
        {
            IdleThreshold = values.TryGetValue("idle_threshold_seconds", out var seconds)
                && int.TryParse(seconds, CultureInfo.InvariantCulture, out var idle)
                    ? TimeSpan.FromSeconds(Math.Clamp(
                        idle,
                        UserSettings.MinIdleThreshold.TotalSeconds,
                        UserSettings.MaxIdleThreshold.TotalSeconds))
                    : defaults.IdleThreshold,
            CountVideoAsActive = ReadBool(values, "count_video_as_active", defaults.CountVideoAsActive),
            IsPaused = ReadBool(values, "is_paused", defaults.IsPaused),
            Theme = values.TryGetValue("theme", out var theme) && Enum.TryParse<AppTheme>(theme, out var parsed)
                ? parsed
                : defaults.Theme,
            IsIntroduced = ReadBool(values, "is_introduced", defaults.IsIntroduced),
        };
    }

    public void SaveSettings(UserSettings settings)
    {
        using var transaction = _connection.BeginTransaction();
        using var command = CreateCommand(
            "INSERT INTO settings (key, value) VALUES ($key, $value) ON CONFLICT (key) DO UPDATE SET value = excluded.value",
            transaction);

        Write("idle_threshold_seconds", ((int)settings.IdleThreshold.TotalSeconds).ToString(CultureInfo.InvariantCulture));
        Write("count_video_as_active", settings.CountVideoAsActive.ToString());
        Write("is_paused", settings.IsPaused.ToString());
        Write("theme", settings.Theme.ToString());
        Write("is_introduced", settings.IsIntroduced.ToString());
        transaction.Commit();

        void Write(string key, string value)
        {
            Set(command, "$key", key);
            Set(command, "$value", value);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>The settings and exclusions the tracker needs.</summary>
    public TrackingOptions LoadTrackingOptions()
    {
        var settings = LoadSettings();
        return new TrackingOptions
        {
            IdleThreshold = settings.IdleThreshold,
            CountVideoAsActive = settings.CountVideoAsActive,
            IsPaused = settings.IsPaused,
            ExcludedProcesses = GetExcludedApps()
                .Select(app => app.ProcessName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase),
            ExcludedDomains = GetExcludedDomains().ToHashSet(StringComparer.Ordinal),
            DailyLimits = GetDailyLimits(),
        };
    }

    public IReadOnlyList<AppIdentity> GetExcludedApps() =>
        ReadApps("SELECT process_name, display_name, executable_path FROM applications WHERE is_excluded = 1 ORDER BY display_name");

    /// <summary>Every app seen so far, including excluded ones.</summary>
    public IReadOnlyList<AppIdentity> GetKnownApps() =>
        ReadApps("SELECT process_name, display_name, executable_path FROM applications ORDER BY display_name");

    public IReadOnlyList<string> GetExcludedDomains()
    {
        using var command = CreateCommand("SELECT domain FROM websites WHERE is_excluded = 1 ORDER BY domain");
        using var reader = command.ExecuteReader();
        var domains = new List<string>();
        while (reader.Read())
        {
            domains.Add(reader.GetString(0));
        }

        return domains;
    }

    /// <summary>Stops or resumes recording an app. Its past usage is kept.</summary>
    public void SetAppExcluded(string processName, bool isExcluded)
    {
        using var command = CreateCommand(
            "UPDATE applications SET is_excluded = $excluded WHERE process_name = $process");
        Set(command, "$excluded", isExcluded);
        Set(command, "$process", processName);
        command.ExecuteNonQuery();
    }

    /// <summary>Stops or resumes recording a website. Its past usage is kept.</summary>
    /// <param name="domain">A domain from <see cref="Domains.Normalize"/>. It need not have been visited yet.</param>
    public void SetDomainExcluded(string domain, bool isExcluded)
    {
        using var command = CreateCommand(
            """
            INSERT INTO websites (domain, is_excluded) VALUES ($domain, $excluded)
            ON CONFLICT (domain) DO UPDATE SET is_excluded = excluded.is_excluded
            """);
        Set(command, "$excluded", isExcluded);
        Set(command, "$domain", domain);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<DailyLimit> GetDailyLimits()
    {
        using var command = CreateCommand(
            """
            SELECT display_name AS name, process_name, NULL, daily_limit_minutes FROM applications WHERE daily_limit_minutes IS NOT NULL
            UNION ALL
            SELECT domain, NULL, domain, daily_limit_minutes FROM websites WHERE daily_limit_minutes IS NOT NULL
            ORDER BY name COLLATE NOCASE
            """);
        using var reader = command.ExecuteReader();
        var limits = new List<DailyLimit>();
        while (reader.Read())
        {
            limits.Add(new DailyLimit(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                TimeSpan.FromMinutes(reader.GetInt64(3))));
        }

        return limits;
    }

    /// <param name="time">Whole minutes, or null for no limit.</param>
    public void SetAppDailyLimit(string processName, TimeSpan? time)
    {
        using var command = CreateCommand(
            "UPDATE applications SET daily_limit_minutes = $minutes WHERE process_name = $process");
        Set(command, "$minutes", (long?)time?.TotalMinutes);
        Set(command, "$process", processName);
        command.ExecuteNonQuery();
    }

    /// <param name="domain">A domain from <see cref="Domains.Normalize"/>. It need not have been visited yet.</param>
    /// <param name="time">Whole minutes, or null for no limit.</param>
    public void SetDomainDailyLimit(string domain, TimeSpan? time)
    {
        using var command = CreateCommand(
            """
            INSERT INTO websites (domain, daily_limit_minutes) VALUES ($domain, $minutes)
            ON CONFLICT (domain) DO UPDATE SET daily_limit_minutes = excluded.daily_limit_minutes
            """);
        Set(command, "$minutes", (long?)time?.TotalMinutes);
        Set(command, "$domain", domain);
        command.ExecuteNonQuery();
    }

    private static bool ReadBool(Dictionary<string, string> values, string key, bool fallback) =>
        values.TryGetValue(key, out var text) && bool.TryParse(text, out var value) ? value : fallback;

    private List<AppIdentity> ReadApps(string sql)
    {
        using var command = CreateCommand(sql);
        using var reader = command.ExecuteReader();
        var apps = new List<AppIdentity>();
        while (reader.Read())
        {
            apps.Add(new AppIdentity(
                reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2)));
        }

        return apps;
    }
}
