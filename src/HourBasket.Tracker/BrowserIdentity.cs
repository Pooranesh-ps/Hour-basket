using System.Buffers.Binary;
using System.Net;
using HourBasket.Tracking;

namespace HourBasket.Tracker;

/// <summary>
/// Finds which browser started a browser host. Windows is asked instead of the extension, so an
/// extension can't claim to be another browser.
/// </summary>
internal static class BrowserIdentity
{
    private const string HostProcess = "HourBasket.BrowserHost";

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

    /// <summary>Finds the process that owns the other end of a connection on this computer.</summary>
    public static unsafe string? Find(IPEndPoint client)
    {
        const int InternetworkFamily = 2;
        const int ConnectionsWithOwner = 4; // TCP_TABLE_OWNER_PID_CONNECTIONS
        var port = (uint)BinaryPrimitives.ReverseEndianness((ushort)client.Port);
        var size = 0u;
        _ = NativeMethods.GetExtendedTcpTable(null, ref size, false, InternetworkFamily, ConnectionsWithOwner, 0);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            // Connections can appear between the two calls, so there is some room to spare.
            size += 1024;
            var table = new byte[size];
            fixed (byte* start = table)
            {
                if (NativeMethods.GetExtendedTcpTable(start, ref size, false, InternetworkFamily, ConnectionsWithOwner, 0) != 0)
                {
                    continue;
                }

                var rows = new ReadOnlySpan<NativeMethods.TcpRow>(start + sizeof(uint), (int)*(uint*)start);
                foreach (var row in rows)
                {
                    if ((row.LocalPort & 0xFFFF) == port && row.LocalAddress == 0x0100007F)
                    {
                        return ProcessResolver.Resolve(row.ProcessId)?.ProcessName;
                    }
                }

                return null;
            }
        }

        return null;
    }
}
