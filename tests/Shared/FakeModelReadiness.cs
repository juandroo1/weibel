using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Llm.ClaudeCode;

namespace Weibel.Tests.Shared;

/// <summary>Stands in for <c>claude --version</c>: answers each call with the given function and records it.</summary>
internal sealed class FakeVersionRunner(Func<ProcessSpec, CancellationToken, Task<ProcessResult>> answer) : IProcessRunner
{
    public List<ProcessSpec> Calls { get; } = [];

    public static FakeVersionRunner Answering(ProcessResult result) => new((_, _) => Task.FromResult(result));

    public static FakeVersionRunner Missing() =>
        new((spec, _) => Task.FromException<ProcessResult>(new FileNotFoundException("nicht gefunden", spec.FileName)));

    public Task<ProcessResult> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        Calls.Add(spec);
        return answer(spec, cancellationToken);
    }
}

/// <summary>Readiness of the language model for tests: never the real CLI (no cost, same result on every machine).</summary>
internal static class FakeModelReadiness
{
    public const string Version = "2.1.339 (Claude Code)";

    public static LlmReadiness Ready() =>
        new(new LlmOptions(), inContainer: false, FakeVersionRunner.Answering(new ProcessResult(0, Version + "\n", "")));

    /// <summary>The CLI is missing, as in the container image.</summary>
    public static LlmReadiness MissingInContainer() => new(new LlmOptions(), inContainer: true, FakeVersionRunner.Missing());
}
