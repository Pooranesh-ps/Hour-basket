namespace HourBasket.Core;

/// <summary>
/// Remembers what each connected browser last reported. A browser can have several connections,
/// one for each profile.
/// </summary>
public sealed class BrowserTabs
{
    private readonly Dictionary<int, Connection> _connections = [];
    private long _updates;

    /// <summary>Process names of the browsers whose extension is connected.</summary>
    public IReadOnlyList<string> ConnectedBrowsers =>
        [.. _connections.Values.Select(c => c.ProcessName).Distinct(StringComparer.OrdinalIgnoreCase).Order()];

    public void Connect(int connectionId, string processName) =>
        _connections[connectionId] = new Connection(processName);

    public void Disconnect(int connectionId) => _connections.Remove(connectionId);

    /// <summary>
    /// Records the active tab of the focused window, or null when no window is focused or the tab
    /// is not a website. Repeated and out-of-order messages are ignored.
    /// </summary>
    /// <returns>Whether anything changed.</returns>
    public bool Update(int connectionId, long sequence, string? domain)
    {
        if (!_connections.TryGetValue(connectionId, out var connection) || sequence <= connection.Sequence)
        {
            return false;
        }

        connection.Sequence = sequence;
        connection.UpdateOrder = ++_updates;
        var changed = connection.Domain != domain;
        connection.Domain = domain;
        return changed;
    }

    public bool IsConnected(string processName) =>
        _connections.Values.Any(c => string.Equals(c.ProcessName, processName, StringComparison.OrdinalIgnoreCase));

    /// <summary>The website in front, given that this browser is the foreground app.</summary>
    public string? GetDomain(string processName) =>
        _connections.Values
            .Where(c => c.Domain is not null
                && string.Equals(c.ProcessName, processName, StringComparison.OrdinalIgnoreCase))
            .MaxBy(c => c.UpdateOrder)?.Domain;

    private sealed class Connection(string processName)
    {
        public string ProcessName { get; } = processName;

        public long Sequence { get; set; } = -1;

        public long UpdateOrder { get; set; }

        public string? Domain { get; set; }
    }
}
