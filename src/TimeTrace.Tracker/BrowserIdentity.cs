using TimeTrace.Tracking;

namespace TimeTrace.Tracker;

/// <summary>
/// Finds which browser started a browser host. Windows is asked instead of the extension, so an
/// extension can't claim to be another browser.
/// </summary>
internal static class BrowserIdentity
{
    private const string HostProcess = "TimeTrace.BrowserHost";

    /// <returns>The browser's process name, or null if the client is not a browser host.</returns>
    public static string? Find(uint clientProcessId)
    {
        if (ProcessResolver.Resolve(clientProcessId)?.ProcessName is not { } client
            || !client.Equals(HostProcess, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var parent = ProcessResolver.Resolve(ProcessResolver.GetParentProcessId(clientProcessId));

        // Chromium browsers can start the host through a command prompt.
        if (parent is not null && parent.ProcessName.Equals("cmd", StringComparison.OrdinalIgnoreCase))
        {
            var shell = ProcessResolver.GetParentProcessId(clientProcessId);
            parent = ProcessResolver.Resolve(ProcessResolver.GetParentProcessId(shell));
        }

        return parent?.ProcessName;
    }
}
