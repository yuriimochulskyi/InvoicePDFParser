using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;

namespace InvoicePdfParser.Api.Rag;

public static class RagServiceCollectionExtensions
{
    /// <summary>Registers the knowledge base over the markdown docs; the chat client comes from the invoice pipeline.</summary>
    public static IServiceCollection AddKnowledgeBase(this IServiceCollection services, RagOptions options, string contentRootPath)
    {
        services.AddSingleton(options);
        services.AddSingleton(_ => CreateEmbedder(options));
        services.AddSingleton<IChunkStore, InMemoryChunkStore>();
        services.AddHostedService(sp => new KnowledgeBaseIndexer(options, contentRootPath,
            sp.GetRequiredService<RagEmbedder>(), sp.GetRequiredService<IChunkStore>(),
            sp.GetRequiredService<ILogger<KnowledgeBaseIndexer>>()));
        services.AddScoped<AskService>();
        return services;
    }

    /// <summary>Ollama speaks the OpenAI embeddings protocol on /v1, like it does for chat.</summary>
    private static RagEmbedder CreateEmbedder(RagOptions options)
    {
        var client = new OpenAIClient(new ApiKeyCredential("ollama"),
            new OpenAIClientOptions { Endpoint = new Uri(options.EmbeddingEndpoint.TrimEnd('/') + "/v1") });
        return new RagEmbedder(client.GetEmbeddingClient(options.EmbeddingModel).AsIEmbeddingGenerator(), options.EmbeddingModel,
            documentPrefix: "search_document: ", queryPrefix: "search_query: ");
    }
}
