using System.Runtime.InteropServices;

namespace HourBasket.Core;

/// <summary>Whether this program runs from a Windows package, such as one from the Microsoft Store.</summary>
public static unsafe partial class PackageIdentity
{
    /// <summary>The package's lasting name, or null when HourBasket was installed in the usual way.</summary>
    public static string? FamilyName { get; } = OperatingSystem.IsWindows() ? Read() : null;

    private static string? Read()
    {
        const int MaxLength = 256;
        var name = stackalloc char[MaxLength];
        uint length = MaxLength;
        return GetCurrentPackageFamilyName(ref length, name) == 0 ? new string(name) : null;
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentPackageFamilyName(ref uint length, char* name);
}
