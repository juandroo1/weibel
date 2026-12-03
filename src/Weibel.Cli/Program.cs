using Weibel.Cli;
using Weibel.Core.Configuration;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

return await WeibelCli.RunAsync(
    args, Console.Out, Console.Error, WeibelConfiguration.FromEnvironment(), CliServices.Default, cancellation.Token);
