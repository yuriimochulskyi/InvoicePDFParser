using System.ClientModel;
using OpenAI;

namespace InvoicePdfParser.Api.Configuration;

/// <summary>
/// One OpenAI client type for every provider: Ollama on its /v1 endpoint, an Azure OpenAI or
/// Foundry resource on /openai/v1. Chat and embeddings are both taken from these clients, so the
/// endpoint rules live in one place.
/// </summary>
public static class OpenAIClients
{
    public static OpenAIClient Ollama(AiOptions options, TimeSpan? networkTimeout = null) =>
        // Ollama ignores the key, but the client requires one.
        new(new ApiKeyCredential("ollama"), Options(options.Ollama.Endpoint.TrimEnd('/') + "/v1/", networkTimeout));

    public static OpenAIClient AzureOpenAI(AiOptions options, TimeSpan? networkTimeout = null)
    {
        var endpoint = options.AzureOpenAI.Endpoint.TrimEnd('/');
        if (!endpoint.EndsWith("/openai/v1", StringComparison.OrdinalIgnoreCase))
            endpoint += "/openai/v1";
        return new(new ApiKeyCredential(options.AzureOpenAI.ApiKey), Options(endpoint + "/", networkTimeout));
    }

    private static OpenAIClientOptions Options(string endpoint, TimeSpan? networkTimeout)
    {
        var o = new OpenAIClientOptions { Endpoint = new Uri(endpoint) };
        if (networkTimeout is { } t)
            o.NetworkTimeout = t;
        return o;
    }
}
