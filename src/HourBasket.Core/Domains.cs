namespace HourBasket.Core;

/// <summary>Rules for website domains. Input can come from a browser extension, so it is not trusted.</summary>
public static class Domains
{
    private const int MaxLength = 253;

    /// <summary>Returns the domain in lower case without "www.", or null if it is not a valid host name.</summary>
    public static string? Normalize(string? value)
    {
        var domain = value?.Trim().TrimEnd('.').ToLowerInvariant();
        if (domain is null)
        {
            return null;
        }

        if (domain.StartsWith("www.", StringComparison.Ordinal) && domain.LastIndexOf('.') > 3)
        {
            domain = domain[4..];
        }

        return domain.Length is > 0 and <= MaxLength && domain.Split('.').All(IsValidLabel) ? domain : null;
    }

    /// <summary>Whether the domain, or a parent of it, is in the set. Excluding example.com covers m.example.com.</summary>
    public static bool IsExcluded(string domain, IReadOnlySet<string> excluded)
    {
        if (excluded.Count == 0)
        {
            return false;
        }

        while (true)
        {
            if (excluded.Contains(domain))
            {
                return true;
            }

            var dot = domain.IndexOf('.', StringComparison.Ordinal);
            if (dot < 0)
            {
                return false;
            }

            domain = domain[(dot + 1)..];
        }
    }

    /// <summary>Whether the domain is the parent or belongs to it, as m.example.com belongs to example.com.</summary>
    public static bool IsOrIsUnder(string domain, string parent) =>
        domain.EndsWith(parent, StringComparison.Ordinal)
        && (domain.Length == parent.Length || domain[domain.Length - parent.Length - 1] == '.');

    private static bool IsValidLabel(string label) =>
        label.Length is > 0 and <= 63
        && label.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
        && label[0] != '-'
        && label[^1] != '-';
}
