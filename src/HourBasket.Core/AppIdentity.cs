namespace HourBasket.Core;

/// <summary>A Windows application, identified by its process name.</summary>
/// <remarks>
/// The process name is the key rather than the path, because Microsoft Store apps
/// move to a new folder with every update.
/// </remarks>
public sealed record AppIdentity(string ProcessName, string DisplayName, string? ExecutablePath)
{
    public bool IsSameApp(AppIdentity other) =>
        string.Equals(ProcessName, other.ProcessName, StringComparison.OrdinalIgnoreCase);
}
