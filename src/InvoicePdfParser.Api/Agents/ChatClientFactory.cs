using InvoicePdfParser.Api.Configuration;
using Microsoft.Extensions.AI;

namespace InvoicePdfParser.Api.Agents;

/// <summary>
/// Both providers speak the OpenAI Chat Completions protocol, so one client type
/// covers them (see <see cref="OpenAIClients"/>). The result is exposed as
/// <see cref="IChatClient"/>, the Microsoft.Extensions.AI abstraction the agent depends
/// on, so tests can substitute a scripted client.
/// </summary>
public static class ChatClientFactory
{
    public sealed record ModelInfo(string Provider, string Model);

    public static (IChatClient Client, ModelInfo Info) Create(AiOptions options)
    {
        // One network timeout for the whole run: a per-call timeout would surface as a
        // TaskCanceledException that no caller can tell apart from the run timeout.
        var timeout = TimeSpan.FromSeconds(options.RunTimeoutSeconds);

        return options.Provider switch
        {
            AiProvider.Ollama => (OpenAIClients.Ollama(options, timeout).GetChatClient(options.Ollama.Model).AsIChatClient(),
                new(nameof(AiProvider.Ollama), options.Ollama.Model)),
            AiProvider.AzureOpenAI => (OpenAIClients.AzureOpenAI(options, timeout).GetChatClient(options.AzureOpenAI.Deployment).AsIChatClient(),
                new(nameof(AiProvider.AzureOpenAI), options.AzureOpenAI.Deployment)),
            _ => throw new InvalidOperationException($"Unknown Ai:Provider '{options.Provider}'."),
        };
    }
}
