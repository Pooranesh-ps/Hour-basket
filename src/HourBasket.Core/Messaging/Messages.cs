using System.Text.Json;
using System.Text.Json.Serialization;

namespace HourBasket.Core.Messaging;

[JsonConverter(typeof(JsonStringEnumConverter<RequestType>))]
public enum RequestType
{
    /// <summary>From a browser: the active tab changed.</summary>
    [JsonStringEnumMemberName("tab")]
    Tab,

    /// <summary>Asks for the tracker's status.</summary>
    [JsonStringEnumMemberName("status")]
    Status,

    /// <summary>Writes running sessions to the database now, so the dashboard is up to date.</summary>
    [JsonStringEnumMemberName("save")]
    Save,

    /// <summary>Reads the settings again after the dashboard changed them.</summary>
    [JsonStringEnumMemberName("reload")]
    Reload,

    /// <summary>Deletes the history.</summary>
    [JsonStringEnumMemberName("clear")]
    Clear,

    /// <summary>Closes the tracker.</summary>
    [JsonStringEnumMemberName("quit")]
    Quit,
}

public sealed record TrackerRequest(RequestType Type, long Sequence = 0, string? Domain = null);

/// <param name="CurrentApp">Display name of the app being counted now, or null.</param>
/// <param name="ConnectedBrowsers">Process names of browsers whose extension is connected.</param>
public sealed record TrackerStatus(
    bool IsPaused, bool IsIdle, string? CurrentApp, IReadOnlyList<string> ConnectedBrowsers);

/// <summary>What the browser extension is told. It never learns which apps are in use.</summary>
public sealed record ExtensionStatus(bool IsConnected, bool IsPaused);

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    AllowDuplicateProperties = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(TrackerRequest))]
[JsonSerializable(typeof(TrackerStatus))]
[JsonSerializable(typeof(ExtensionStatus))]
public sealed partial class MessageJson : JsonSerializerContext
{
    /// <returns>The request, or null if it is not valid.</returns>
    public static TrackerRequest? ParseRequest(ReadOnlySpan<byte> json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, Default.TrackerRequest);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
