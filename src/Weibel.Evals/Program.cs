using Weibel.Core.Configuration;
using Weibel.Evals;
using Weibel.Evals.Running;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

return await EvalCommand.RunAsync(args, Console.Out, Console.Error, WeibelConfiguration.FromEnvironment(), EvalServices.Default, cancellation.Token);
