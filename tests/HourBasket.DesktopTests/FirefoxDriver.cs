using System.Net.Http.Json;
using System.Text.Json;

namespace HourBasket.DesktopTests;

/// <summary>The few geckodriver commands the Firefox test needs.</summary>
internal sealed class FirefoxDriver : IDisposable
{
    public const string Port = "4545";

    private readonly HttpClient _client = new() { BaseAddress = new Uri($"http://127.0.0.1:{Port}/") };
    private string? _session;

    public async Task StartAsync(string program, string extension)
    {
        await Installation.WaitForAsync(IsReadyAsync, "geckodriver");
        var options = new Dictionary<string, object>
        {
            ["binary"] = program,
            ["prefs"] = new Dictionary<string, object> { ["network.dns.forceResolve"] = "127.0.0.1" },
        };
        var capabilities = new Dictionary<string, object>
        {
            ["browserName"] = "firefox",
            ["moz:firefoxOptions"] = options,
        };
        var request = new { capabilities = new { alwaysMatch = capabilities } };
        JsonElement created;
        try
        {
            created = await SendAsync("session", request);
        }
        catch (Xunit.Sdk.XunitException problem) when (problem.Message.Contains("closed with status 0", StringComparison.Ordinal))
        {
            // Firefox starts itself again after it finished an update of its own.
            Console.WriteLine($"Firefox closed at its start and is tried once more. {problem.Message}");
            await Task.Delay(5000);
            created = await SendAsync("session", request);
        }

        _session = created.GetProperty("sessionId").GetString();
        await SendAsync($"session/{_session}/moz/addon/install", new { path = extension, temporary = true });
    }

    public Task OpenAsync(string url) => SendAsync($"session/{_session}/url", new { url });

    public void Dispose()
    {
        if (_session is not null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, $"session/{_session}");
            _client.Send(request).Dispose();
        }

        _client.Dispose();
    }

    private async Task<string?> IsReadyAsync()
    {
        try
        {
            return await _client.GetStringAsync(new Uri("status", UriKind.Relative));
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    private async Task<JsonElement> SendAsync(string command, object body)
    {
        // Geckodriver needs the length in advance, which a string has.
        using var content = new StringContent(
            JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json");
        using var response = await _client.PostAsync(new Uri(command, UriKind.Relative), content);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.IsSuccessStatusCode, answer.ToString());
        return answer.GetProperty("value");
    }
}
