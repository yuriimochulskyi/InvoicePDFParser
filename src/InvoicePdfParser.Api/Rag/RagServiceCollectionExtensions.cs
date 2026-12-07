using Azure;
using Azure.Search.Documents.Indexes;
using InvoicePdfParser.Api.Configuration;
using Microsoft.Extensions.AI;

namespace InvoicePdfParser.Api.Rag;

public static class RagServiceCollectionExtensions
{
    /// <summary>
    /// Registers the knowledge base over the markdown docs: the embeddings and the store chosen by
    /// <see cref="RagOptions.Embeddings"/> and <see cref="RagOptions.VectorStore"/>. The chat client
    /// comes from the invoice pipeline.
    /// </summary>
    public static IServiceCollection AddKnowledgeBase(this IServiceCollection services, RagOptions options, AiOptions ai, string contentRootPath)
    {
        var errors = options.Validate(ai);
        if (errors.Count > 0)
            throw new InvalidOperationException("Invalid RAG configuration: " + string.Join(" ", errors));

        services.AddSingleton(options);
        services.AddSingleton(_ => CreateEmbedder(options, ai));
        services.AddSingleton<IChunkStore>(sp => options.VectorStore switch
        {
            RagVectorStore.InMemory => new InMemoryChunkStore(),
            RagVectorStore.AzureAiSearch => new AzureAiSearchChunkStore(
                new SearchIndexClient(new Uri(ai.AzureAiSearch.Endpoint), new AzureKeyCredential(ai.AzureAiSearch.ApiKey)),
                ai.AzureAiSearch.IndexName, sp.GetRequiredService<ILogger<AzureAiSearchChunkStore>>()),
            _ => throw new InvalidOperationException($"Unknown Rag:VectorStore '{options.VectorStore}'."),
        });
        services.AddHostedService(sp => new KnowledgeBaseIndexer(options, contentRootPath,
            sp.GetRequiredService<RagEmbedder>(), sp.GetRequiredService<IChunkStore>(),
            sp.GetRequiredService<ILogger<KnowledgeBaseIndexer>>()));
        services.AddScoped<AskService>();
        return services;
    }

    public static RagEmbedder CreateEmbedder(RagOptions options, AiOptions ai)
    {
        switch (options.Embeddings)
        {
            case RagEmbeddings.Ollama:
                var model = ai.Ollama.EmbeddingModel;
                var generator = OpenAIClients.Ollama(ai).GetEmbeddingClient(model).AsIEmbeddingGenerator();
                // nomic-embed-text is trained with task prefixes; without them its scores drop noticeably.
                return model.StartsWith("nomic-embed", StringComparison.OrdinalIgnoreCase)
                    ? new RagEmbedder(generator, RagEmbeddings.Ollama, model, "search_document: ", "search_query: ")
                    : new RagEmbedder(generator, RagEmbeddings.Ollama, model);

            case RagEmbeddings.AzureOpenAI:
                var deployment = ai.AzureOpenAI.EmbeddingDeployment;
                return new RagEmbedder(OpenAIClients.AzureOpenAI(ai).GetEmbeddingClient(deployment).AsIEmbeddingGenerator(),
                    RagEmbeddings.AzureOpenAI, deployment);

            default:
                throw new InvalidOperationException($"Unknown Rag:Embeddings '{options.Embeddings}'.");
        }
    }
}
