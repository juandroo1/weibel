using Microsoft.Extensions.AI;

using Weibel.Core.Llm;
using Weibel.Core.Llm.ClaudeCode;

namespace Weibel.Core.Tests.Llm;

public class LlmSettingsTests
{
    private static LlmSettings Read(params (string Name, string? Value)[] variables)
    {
        var values = variables.ToDictionary(variable => variable.Name, variable => variable.Value, StringComparer.Ordinal);
        return LlmSettings.FromEnvironment(name => values.GetValueOrDefault(name));
    }

    [Fact]
    public void Default_is_the_subscription_even_with_an_api_key()
    {
        var settings = Read(("ANTHROPIC_API_KEY", "sk-ant-x"));

        Assert.Equal(LlmBackend.ClaudeCode, settings.Backend);
        Assert.Null(settings.ApiKey);
        Assert.Equal("claude", settings.ClaudeExecutable);
    }

    [Fact]
    public void Api_backend_takes_the_key()
    {
        var settings = Read(("WEIBEL_LLM_BACKEND", "api"), ("ANTHROPIC_API_KEY", " sk-ant-x "));

        Assert.Equal(LlmBackend.Api, settings.Backend);
        Assert.Equal("sk-ant-x", settings.ApiKey);
    }

    [Theory]
    [InlineData("api", null, "WEIBEL_LLM_BACKEND=api braucht ANTHROPIC_API_KEY.")]
    [InlineData("openai", null, "WEIBEL_LLM_BACKEND muss claude-code oder api sein, nicht 'openai'.")]
    public void Invalid_settings_are_rejected(string backend, string? key, string message)
    {
        var exception = Assert.Throws<WeibelConfigurationException>(() => Read(("WEIBEL_LLM_BACKEND", backend), ("ANTHROPIC_API_KEY", key)));

        Assert.Equal(message, exception.Message);
    }

    [Fact]
    public void Factory_creates_the_client_of_the_backend()
    {
        using var subscription = ChatClientFactory.Create(Read(("WEIBEL_CLAUDE_EXECUTABLE", "claude.exe")), "claude-sonnet-5-5");
        using var api = ChatClientFactory.Create(Read(("WEIBEL_LLM_BACKEND", "api"), ("ANTHROPIC_API_KEY", "sk-ant-x")), "claude-sonnet-5-5");

        var claudeCode = Assert.IsType<ClaudeCodeChatClient>(subscription);
        Assert.Equal("claude.exe", claudeCode.Options.Executable);
        Assert.Equal("claude-sonnet-5-5", claudeCode.Options.Model);
        Assert.Equal("claude-sonnet-5-5", api.GetService<ChatClientMetadata>()?.DefaultModelId);
    }
}
