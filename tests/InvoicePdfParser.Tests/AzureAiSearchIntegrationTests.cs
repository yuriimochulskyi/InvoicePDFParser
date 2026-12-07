using Azure;
using Azure.Search.Documents.Indexes;
using InvoicePdfParser.Api.Rag;
using Microsoft.Extensions.Logging.Abstractions;

namespace InvoicePdfParser.Tests;

/// <summary>
/// The Azure AI Search store against the real service, in a throw-away index that is deleted
/// afterwards. Needs Ai:AzureAiSearch and Ai:AzureOpenAI in user secrets; runs only with
/// RAG_INTEGRATION=1, so CI and a plain "dotnet test" never touch Azure.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AzureAiSearchIntegrationTests
{
    [Fact]
    public async Task Hybrid_search_idempotent_upsert_stale_cleanup_and_dimension_guard()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("RAG_INTEGRATION") == "1",
            "Set RAG_INTEGRATION=1 to run against Azure AI Search (uses Ai:AzureAiSearch and Ai:AzureOpenAI from user secrets).");

        var ct = TestContext.Current.CancellationToken;
        var ai = TestConfiguration.LoadAiOptions();
        var errors = new RagOptions { VectorStore = RagVectorStore.AzureAiSearch, Embeddings = RagEmbeddings.AzureOpenAI }.Validate(ai);
        Assert.True(errors.Count == 0, string.Join(" ", errors));

        var embedder = RagServiceCollectionExtensions.CreateEmbedder(new RagOptions { Embeddings = RagEmbeddings.AzureOpenAI }, ai);
        var indexClient = new SearchIndexClient(new Uri(ai.AzureAiSearch.Endpoint), new AzureKeyCredential(ai.AzureAiSearch.ApiKey));
        var indexName = $"rag-it-{Guid.NewGuid():N}"[..20];
        var store = new AzureAiSearchChunkStore(indexClient, indexName, NullLogger<AzureAiSearchChunkStore>.Instance);

        string[] texts =
        [
            "The cheapest model that passes every gate is gpt-4.1-nano at $0.61 per 1,000 invoices.",
            "Amount grounding checks that every reported amount literally appears in the document text.",
            "The vector index uses HNSW with cosine similarity over 1536-dimension embeddings.",
        ];
        var vectors = await embedder.EmbedDocumentsAsync(texts, ct);
        var chunks = texts.Select((t, i) => new DocumentChunk("kb.md", i, t, vectors[i])).ToList();

        try
        {
            await store.ReplaceAllAsync(chunks, ct);
            Assert.True(store.IsReady);
            var hits = await SearchUntilAsync(store, embedder, "Which model costs $0.61 per 1,000 invoices?", h => h.Count == 3, ct);
            Assert.Equal(0, hits[0].ChunkIndex);
            Assert.All(hits, h => Assert.InRange(h.Score, 0, 1)); // RRF scores, not cosines

            // Same chunks again: same keys, so the index still holds three documents.
            await store.ReplaceAllAsync(chunks, ct);
            await SearchUntilAsync(store, embedder, "embeddings", h => h.Count == 3, ct);

            // The file got shorter: the third chunk must disappear from the index.
            await store.ReplaceAllAsync(chunks.Take(2).ToList(), ct);
            var remaining = await SearchUntilAsync(store, embedder, "HNSW cosine 1536", h => h.Count == 2, ct);
            Assert.DoesNotContain(remaining, h => h.ChunkIndex == 2);

            // Vectors of another size must not be written into this index.
            var foreign = new DocumentChunk("kb.md", 0, "x", new float[8]);
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReplaceAllAsync([foreign], ct));
            Assert.Contains("1536", ex.Message);
            Assert.False(store.IsReady);
        }
        finally
        {
            await indexClient.DeleteIndexAsync(indexName, CancellationToken.None);
        }
    }

    /// <summary>Indexing is near real time: a write becomes searchable after about a second.</summary>
    private static async Task<IReadOnlyList<ChunkHit>> SearchUntilAsync(
        IChunkStore store, RagEmbedder embedder, string query, Func<IReadOnlyList<ChunkHit>, bool> done, CancellationToken ct)
    {
        var vector = await embedder.EmbedQueryAsync(query, ct);
        IReadOnlyList<ChunkHit> hits = [];
        for (var attempt = 0; attempt < 20; attempt++)
        {
            hits = await store.SearchAsync(query, vector, topK: 10, ct);
            if (done(hits))
                return hits;
            await Task.Delay(500, ct);
        }
        Assert.Fail($"The index did not reach the expected state; last search returned {hits.Count} hits.");
        return hits;
    }
}
