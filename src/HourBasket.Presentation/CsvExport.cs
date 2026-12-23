using System.Globalization;
using System.Text;
using HourBasket.Database;

namespace HourBasket.Presentation;

/// <summary>Writes recorded activity as CSV files.</summary>
public static class CsvExport
{
    /// <summary>
    /// One line per app session or website visit. Website lines repeat time that is already in
    /// their browser's line, so the type column lets a spreadsheet keep the two apart.
    /// </summary>
    public static void WriteSessions(TextWriter writer, IEnumerable<TimelineEntry> timeline, TimeZoneInfo zone)
    {
        WriteLine(writer, "Type", "Application", "Website", "Start", "End", "Seconds");
        foreach (var entry in timeline)
        {
            Write("Application", entry.App.DisplayName, "", entry.Start, entry.End);
            foreach (var website in entry.Websites)
            {
                Write("Website", entry.App.DisplayName, website.Domain, website.Start, website.End);
            }
        }

        void Write(string type, string app, string website, DateTimeOffset start, DateTimeOffset end) => WriteLine(
            writer, type, app, website, LocalTime(start), LocalTime(end), Seconds(end - start));

        string LocalTime(DateTimeOffset time) =>
            TimeZoneInfo.ConvertTime(time, zone).ToString("yyyy-MM-dd HH:mm:sszzz", CultureInfo.InvariantCulture);
    }

    /// <summary>One line per app and website with its total for the period.</summary>
    public static void WriteReport(TextWriter writer, ReportData report)
    {
        WriteLine(writer, "Type", "Name", "Seconds", "Share");
        WriteLine(writer, "Total", "Active time", Seconds(report.Totals.Active), "");
        WriteLine(writer, "Total", "Idle time", Seconds(report.Totals.Idle), "");
        foreach (var app in report.Apps)
        {
            WriteLine(writer, "Application", app.Name, Seconds(app.Duration), Share(app.Share));
        }

        foreach (var website in report.Websites)
        {
            WriteLine(writer, "Website", website.Name, Seconds(website.Duration), Share(website.Share));
        }

        static string Share(double share) => share.ToString("0.0000", CultureInfo.InvariantCulture);
    }

    private static string Seconds(TimeSpan time) =>
        ((long)Math.Round(time.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

    private static void WriteLine(TextWriter writer, params ReadOnlySpan<string> fields)
    {
        var line = new StringBuilder();
        foreach (var field in fields)
        {
            if (line.Length > 0)
            {
                line.Append(',');
            }

            line.Append(Escape(field));
        }

        writer.Write(line.Append("\r\n"));
    }

    private static string Escape(string field)
    {
        // A name that starts like a formula would be run by a spreadsheet.
        if (field is ['=' or '+' or '-' or '@' or '\t' or '\r', ..])
        {
            field = "'" + field;
        }

        return field.AsSpan().ContainsAny(",\"\r\n")
            ? $"\"{field.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : field;
    }
}
