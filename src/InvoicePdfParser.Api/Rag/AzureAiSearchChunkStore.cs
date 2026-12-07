using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Azure;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Azure.Search.Documents.Models;

namespace InvoicePdfParser.Api.Rag;

/// <summary>
/// Knowledge base chunks in an Azure AI Search index. Writes are idempotent (the document key is
/// derived from file and position), stale chunks are deleted, and a search is one hybrid request:
/// BM25 over <c>content</c> and HNSW over <c>embedding</c>, fused by Reciprocal Rank Fusion.
/// </summary>
public sealed class AzureAiSearchChunkStore(SearchIndexClient indexClient, string indexName, ILogger<AzureAiSearchChunkStore> logger)
    : IChunkStore
{
    private const string VectorProfile = "hnsw-cosine";
    private const string VectorAlgorithm = "hnsw";

    /// <summary>Documents per indexing request: a 1536-float vector is ~15 KB of JSON, so 100 stay far below the 16 MB request limit.</summary>
    private const int UploadBatchSize = 100;

    /// <summary>
    /// Nearest neighbours the vector leg returns into the fusion. More candidates than the final
    /// top-k let RRF promote a chunk that ranks well in both legs but first in neither.
    /// </summary>
    private const int VectorCandidates = 50;

    private readonly SearchClient _search = indexClient.GetSearchClient(indexName);
    private volatile bool _ready;

    public bool IsReady => _ready;

    public async Task ReplaceAllAsync(IReadOnlyList<DocumentChunk> chunks, CancellationToken ct)
    {
        _ready = false;
        if (chunks.Count == 0)
            throw new InvalidOperationException("No chunks to index; refusing to empty the search index.");

        await EnsureIndexAsync(chunks[0].Embedding.Length, ct);

        var documents = chunks.Select(c => new ChunkDocument
        {
            Id = ChunkId(c.Source, c.ChunkIndex),
            Content = c.Content,
            Source = c.Source,
            ChunkIndex = c.ChunkIndex,
            Embedding = c.Embedding,
        }).ToList();

        foreach (var batch in documents.Chunk(UploadBatchSize))
            await _search.MergeOrUploadDocumentsAsync(batch, new IndexDocumentsOptions { ThrowOnAnyError = true }, ct);

        // Chunks of files that were deleted or got shorter would otherwise stay searchable forever.
        var current = documents.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
        var stale = (await ListIdsAsync(ct)).Where(id => !current.Contains(id)).ToList();
        if (stale.Count > 0)
            await _search.DeleteDocumentsAsync("id", stale, new IndexDocumentsOptions { ThrowOnAnyError = true }, ct);

        logger.LogInformation("Azure AI Search index {Index}: {Upserted} chunks upserted, {Deleted} stale chunks deleted",
            indexName, documents.Count, stale.Count);
        _ready = true;
    }

    public async Task<IReadOnlyList<ChunkHit>> SearchAsync(string query, ReadOnlyMemory<float> queryEmbedding, int topK, CancellationToken ct)
    {
        var options = new SearchOptions
        {
            Size = topK,
            Select = { "source", "chunkIndex", "content" },
            VectorSearch = new VectorSearchOptions
            {
                Queries =
                {
                    new VectorizedQuery(queryEmbedding)
                    {
                        KNearestNeighborsCount = Math.Max(topK, VectorCandidates),
                        Fields = { "embedding" },
                    },
                },
            },
        };

        // Search text and vector query in one request is what makes it hybrid: the service runs
        // both and fuses the two rankings with RRF, so Score is a fused rank score, not a cosine.
        var response = await _search.SearchAsync<ChunkDocument>(query, options, ct);
        var hits = new List<ChunkHit>();
        await foreach (var result in response.Value.GetResultsAsync().WithCancellation(ct))
        {
            hits.Add(new ChunkHit(result.Document.Source, result.Document.ChunkIndex, result.Document.Content, result.Score ?? 0));
            if (hits.Count == topK)
                break;
        }
        return hits;
    }

    /// <summary>
    /// Stable document key: SHA-256 of "source#chunkIndex", Base64Url without padding (43 characters,
    /// letters, digits, '-' and '_', all allowed in a key). Re-indexing the same file overwrites its
    /// chunks instead of adding copies; the separator keeps "a1"+2 and "a"+12 apart.
    /// </summary>
    public static string ChunkId(string source, int chunkIndex) =>
        Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes($"{source}#{chunkIndex}")));

    /// <summary>Creates the index on first use; refuses an existing index whose vectors have another size.</summary>
    private async Task EnsureIndexAsync(int dimensions, CancellationToken ct)
    {
        try
        {
            var existing = (await indexClient.GetIndexAsync(indexName, ct)).Value;
            var vectorField = existing.Fields.FirstOrDefault(f => f.Name == "embedding");
            if (vectorField?.VectorSearchDimensions != dimensions)
                throw new InvalidOperationException(
                    $"Index '{indexName}' stores {vectorField?.VectorSearchDimensions?.ToString() ?? "no"} vector dimensions, " +
                    $"but the embedding model returns {dimensions}. Vectors of different models cannot be mixed: " +
                    "set another Ai:AzureAiSearch:IndexName or delete the index.");
            return;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
        }

        var index = new SearchIndex(indexName)
        {
            Fields =
            {
                new SimpleField("id", SearchFieldDataType.String) { IsKey = true, IsFilterable = true },
                new SearchableField("content"),
                new SimpleField("source", SearchFieldDataType.String) { IsFilterable = true, IsFacetable = true },
                new SimpleField("chunkIndex", SearchFieldDataType.Int32) { IsFilterable = true, IsSortable = true },
                new VectorSearchField("embedding", dimensions, VectorProfile),
            },
            VectorSearch = new VectorSearch
            {
                Algorithms = { new HnswAlgorithmConfiguration(VectorAlgorithm) { Parameters = new HnswParameters { Metric = VectorSearchAlgorithmMetric.Cosine } } },
                Profiles = { new VectorSearchProfile(VectorProfile, VectorAlgorithm) },
            },
        };
        await indexClient.CreateIndexAsync(index, ct);
        logger.LogInformation("Azure AI Search index {Index} created with {Dimensions}-dimension HNSW vectors", indexName, dimensions);
    }

    private async Task<List<string>> ListIdsAsync(CancellationToken ct)
    {
        // No Size: the service pages by 50 and the SDK follows every page, so all ids are listed.
        var options = new SearchOptions { Select = { "id" } };
        var response = await _search.SearchAsync<ChunkDocument>("*", options, ct);
        var ids = new List<string>();
        await foreach (var result in response.Value.GetResultsAsync().WithCancellation(ct))
            ids.Add(result.Document.Id);
        return ids;
    }
}
