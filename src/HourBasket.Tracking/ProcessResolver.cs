using System.Diagnostics;
using System.Runtime.InteropServices;
using HourBasket.Core;

namespace HourBasket.Tracking;

/// <summary>Finds the application behind a process id.</summary>
public static class ProcessResolver
{
    private const int MaxPathLength = 32_768;

    public static AppIdentity? Resolve(uint processId)
    {
        if (GetExecutablePath(processId) is { } path)
        {
            path = GetPathBeforeRename(path, GetExecutablePath(processId, asStarted: true));
            var name = Path.GetFileNameWithoutExtension(path);
            return new AppIdentity(name, GetDisplayName(path) ?? name, path);
        }

        // Protected processes hide their path but still have a name.
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return new AppIdentity(process.ProcessName, process.ProcessName, null);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return null; // The process has already exited.
        }
    }

    /// <summary>The id of the process that started this one, or 0 when it can't be read.</summary>
    public static unsafe uint GetParentProcessId(uint processId)
    {
        var process = NativeMethods.OpenProcess(
            NativeMethods.ProcessQueryLimitedInformation, inheritHandle: false, processId);
        if (process == 0)
        {
            return 0;
        }

        try
        {
            NativeMethods.ProcessBasicInformation info;
            return NativeMethods.NtQueryInformationProcess(
                process, 0, &info, (uint)sizeof(NativeMethods.ProcessBasicInformation), out _) == 0
                    ? (uint)info.ParentProcessId
                    : 0;
        }
        finally
        {
            NativeMethods.CloseHandle(process);
        }
    }

    /// <summary>
    /// An app that updates itself while it runs moves its own file away under another name. Firefox
    /// becomes "moz" and random characters. The app is still the one that was started.
    /// </summary>
    /// <param name="path">Where the file is now.</param>
    /// <param name="startedAs">Where it was at the start, as \Device\HarddiskVolume3\folder\app.exe.</param>
    public static string GetPathBeforeRename(string path, string? startedAs)
    {
        const string Device = @"\Device\HarddiskVolume";
        if (startedAs is null
            || !startedAs.StartsWith(Device, StringComparison.OrdinalIgnoreCase)
            || path is not [_, ':', '\\', ..]
            || startedAs.Contains('~') // Perhaps only the short form of the same name.
            || GetFileName(startedAs).Equals(GetFileName(path), StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        // Renaming can't move a file to another drive, so the letter is still right.
        var folder = startedAs.IndexOf('\\', Device.Length);
        return folder < 0 ? path : string.Concat(path.AsSpan(0, 2), startedAs.AsSpan(folder));
    }

    private static ReadOnlySpan<char> GetFileName(string path) => path.AsSpan(path.LastIndexOf('\\') + 1);

    private static unsafe string? GetExecutablePath(uint processId, bool asStarted = false)
    {
        // PROCESS_NAME_NATIVE gives the name from the start, the usual form the name of today.
        var form = asStarted ? 1u : 0u;
        var process = NativeMethods.OpenProcess(
            NativeMethods.ProcessQueryLimitedInformation, inheritHandle: false, processId);
        if (process == 0)
        {
            return null;
        }

        try
        {
            // Nearly every path fits here. The longest that Windows allows takes 64 KB.
            const int UsualLength = 1024;
            var usual = stackalloc char[UsualLength];
            var size = (uint)UsualLength;
            if (NativeMethods.QueryFullProcessImageName(process, form, usual, ref size))
            {
                return new string(usual, 0, (int)size);
            }

            const int InsufficientBuffer = 122;
            if (Marshal.GetLastPInvokeError() != InsufficientBuffer)
            {
                return null;
            }

            size = MaxPathLength;
            fixed (char* path = new char[MaxPathLength])
            {
                return NativeMethods.QueryFullProcessImageName(process, form, path, ref size)
                    ? new string(path, 0, (int)size)
                    : null;
            }
        }
        finally
        {
            NativeMethods.CloseHandle(process);
        }
    }

    private static string? GetDisplayName(string path)
    {
        try
        {
            var description = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
            return string.IsNullOrEmpty(description) ? null : description;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
