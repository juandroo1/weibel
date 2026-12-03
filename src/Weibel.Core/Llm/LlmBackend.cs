namespace Weibel.Core.Llm;

/// <summary>How Weibel reaches Claude (WEIBEL_LLM_BACKEND, AK-8.4).</summary>
public enum LlmBackend
{
    /// <summary>The Claude subscription through the local Claude Code CLI; only for own, local development.</summary>
    ClaudeCode,

    /// <summary>The Anthropic API with ANTHROPIC_API_KEY, e.g. for a demo or in the container.</summary>
    Api,
}
