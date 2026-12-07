using System.Text.RegularExpressions;
using InvoicePdfParser.Api.Configuration;
using InvoicePdfParser.Api.Rag;
using Microsoft.Extensions.DependencyInjection;

namespace InvoicePdfParser.Tests;

/// <summary>Which implementations the switches select, and the document keys of the search index. No network calls.</summary>
public sealed partial class ChunkStoreRegistrationTests
{
    private static AiOptions Azure() => new()
    {
        AzureOpenAI = { Endpoint = "https://resource.services.ai.azure.com/", ApiKey = "test-key" },
        AzureAiSearch = { Endpoint = "https://search.search.windows.net", ApiKey = "test-key", IndexName = "repo-docs" },
    };

    private static ServiceProvider Build(RagOptions rag, AiOptions ai)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddKnowledgeBase(rag, ai, contentRootPath: Path.GetTempPath());
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData(RagVectorStore.InMemory, RagEmbeddings.Ollama, typeof(InMemoryChunkStore))]
    [InlineData(RagVectorStore.InMemory, RagEmbeddings.AzureOpenAI, typeof(InMemoryChunkStore))]
    [InlineData(RagVectorStore.AzureAiSearch, RagEmbeddings.Ollama, typeof(AzureAiSearchChunkStore))]
    [InlineData(RagVectorStore.AzureAiSearch, RagEmbeddings.AzureOpenAI, typeof(AzureAiSearchChunkStore))]
    public void Switches_select_the_store_and_the_embeddings(RagVectorStore store, RagEmbeddings embeddings, Type expectedStore)
    {
        using var sp = Build(new RagOptions { VectorStore = store, Embeddings = embeddings }, Azure());

        Assert.IsType(expectedStore, sp.GetRequiredService<IChunkStore>());
        var embedder = sp.GetRequiredService<RagEmbedder>();
        Assert.Equal(embeddings, embedder.Provider);
        Assert.Equal(embeddings == RagEmbeddings.Ollama ? "nomic-embed-text" : "text-embedding-3-small", embedder.Model);
    }

    [Fact]
    public void Invalid_configuration_fails_at_registration_with_the_setting_named()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            Build(new RagOptions { VectorStore = RagVectorStore.AzureAiSearch }, new AiOptions()));

        Assert.Contains("Ai:AzureAiSearch:Endpoint", ex.Message);
    }

    [Fact]
    public void Chunk_id_is_stable_and_a_valid_document_key()
    {
        var id = AzureAiSearchChunkStore.ChunkId("docs/validation.md", 3);

        Assert.Equal(id, AzureAiSearchChunkStore.ChunkId("docs/validation.md", 3));
        Assert.Equal(43, id.Length);                     // SHA-256 in Base64Url without padding
        Assert.Matches(DocumentKey(), id);
    }

    [Fact]
    public void Chunk_id_differs_by_file_and_by_position()
    {
        var ids = new[]
        {
            AzureAiSearchChunkStore.ChunkId("docs/validation.md", 0),
            AzureAiSearchChunkStore.ChunkId("docs/validation.md", 1),
            AzureAiSearchChunkStore.ChunkId("docs/evals.md", 0),
            // Without a separator "a1"+2 and "a"+12 would hash the same text.
            AzureAiSearchChunkStore.ChunkId("a1", 2),
            AzureAiSearchChunkStore.ChunkId("a", 12),
        };

        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    /// <summary>Characters Azure AI Search allows in a document key.</summary>
    [GeneratedRegex("^[A-Za-z0-9_\\-=]+$")]
    private static partial Regex DocumentKey();
}
