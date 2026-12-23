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

    private static unsafe string? GetExecutablePath(uint processId)
    {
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
            if (NativeMethods.QueryFullProcessImageName(process, 0, usual, ref size))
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
                return NativeMethods.QueryFullProcessImageName(process, 0, path, ref size)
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
