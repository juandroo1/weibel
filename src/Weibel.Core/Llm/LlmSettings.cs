namespace Weibel.Core.Llm;

/// <summary>How Weibel reaches Claude.</summary>
public enum LlmBackend
{
    /// <summary>The Claude subscription through the local Claude Code CLI; only for own, local development.</summary>
    ClaudeCode,

    /// <summary>The Anthropic API with ANTHROPIC_API_KEY, e.g. for a demo or in the container.</summary>
    Api,
}

/// <summary>
/// Backend for all LLM calls (plan.md, section 7). Default is the subscription, so the API key in .env is
/// only used when WEIBEL_LLM_BACKEND=api is set explicitly.
/// </summary>
public sealed record LlmSettings(LlmBackend Backend, string? ApiKey, string ClaudeExecutable)
{
    public const string BackendVariable = "WEIBEL_LLM_BACKEND";
    public const string ApiKeyVariable = "ANTHROPIC_API_KEY";
    public const string ClaudeExecutableVariable = "WEIBEL_CLAUDE_EXECUTABLE";
    public const string DefaultClaudeExecutable = "claude";

    /// <exception cref="WeibelConfigurationException">Unknown backend, or the API backend without a key.</exception>
    public static LlmSettings FromEnvironment(Func<string, string?> getVariable)
    {
        ArgumentNullException.ThrowIfNull(getVariable);

        var backend = getVariable(BackendVariable)?.Trim() switch
        {
            null or "" or "claude-code" => LlmBackend.ClaudeCode,
            "api" => LlmBackend.Api,
            var other => throw new WeibelConfigurationException($"{BackendVariable} muss claude-code oder api sein, nicht '{other}'."),
        };

        var apiKey = getVariable(ApiKeyVariable)?.Trim();
        if (backend == LlmBackend.Api && string.IsNullOrEmpty(apiKey))
        {
            throw new WeibelConfigurationException($"{BackendVariable}=api braucht {ApiKeyVariable}.");
        }

        var executable = getVariable(ClaudeExecutableVariable)?.Trim();

        return new LlmSettings(
            backend,
            backend == LlmBackend.Api ? apiKey : null,
            string.IsNullOrEmpty(executable) ? DefaultClaudeExecutable : executable);
    }
}
