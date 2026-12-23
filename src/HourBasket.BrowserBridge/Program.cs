using HourBasket.BrowserBridge;
using HourBasket.Core;

using var input = Console.OpenStandardInput();
using var output = Console.OpenStandardOutput();
using var host = new BrowserHost(input, output, AppPaths.ForCurrentUser().PipeName);
await host.RunAsync();
