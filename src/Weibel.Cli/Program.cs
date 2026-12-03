using Weibel.Cli;
using Weibel.Core.Mcp;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

return await WeibelCli.RunAsync(
    args, Console.Out, Console.Error, Environment.GetEnvironmentVariable, new McpServerCheck(), cancellation.Token);
