namespace Weibel.Core.Llm.ClaudeCode;

/// <param name="Model">Claude model, e.g. claude-sonnet-5-5.</param>
public sealed record ClaudeCodeOptions(string Model)
{
    public string Executable { get; init; } = LlmSettings.DefaultClaudeExecutable;

    /// <summary>Effort level (low, medium, high, xhigh, max); null keeps the default of the model.</summary>
    public string? Effort { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(5);
}

/// <summary>The Claude Code CLI failed, is missing or returned something unusable.</summary>
public sealed class ClaudeCodeException(string message, Exception? innerException = null) : Exception(message, innerException);
