using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace HourBasket.DesktopTests;

/// <summary>Chromium's debugging connection over two pipes. The browser closes when they do.</summary>
internal sealed class ChromiumPipe : IDisposable
{
    private readonly AnonymousPipeServerStream _commands = new(PipeDirection.Out, HandleInheritability.Inheritable);
    private readonly AnonymousPipeServerStream _answers = new(PipeDirection.In, HandleInheritability.Inheritable);

    public string[] Options =>
    [
        "--remote-debugging-pipe",
        $"--remote-debugging-io-pipes={_commands.GetClientHandleAsString()},{_answers.GetClientHandleAsString()}",
        "--enable-unsafe-extension-debugging",
    ];

    public async Task LoadExtensionAsync(string folder)
    {
        var command = new { id = 1, method = "Extensions.loadUnpacked", @params = new { path = folder } };
        await _commands.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(command) + "\0"));

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var answer = new List<byte>();
        var next = new byte[1];
        while (await _answers.ReadAsync(next, limit.Token) == 1 && next[0] != 0)
        {
            answer.Add(next[0]);
        }

        var text = Encoding.UTF8.GetString([.. answer]);
        Assert.Contains("\"result\"", text, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _commands.Dispose();
        _answers.Dispose();
    }
}
