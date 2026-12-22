using System.Globalization;

namespace TimeTrace.Tracker;

/// <summary>Records errors in a small local file. It never contains app or website names.</summary>
internal sealed class Log(string path)
{
    private const long MaxLength = 256 * 1024;

    public void Error(string message, Exception? exception = null)
    {
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length > MaxLength)
            {
                File.Delete(path);
            }

            var time = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
            File.AppendAllText(path, $"{time} {message} {exception}{Environment.NewLine}");
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // Tracking matters more than the log.
        }
    }
}
