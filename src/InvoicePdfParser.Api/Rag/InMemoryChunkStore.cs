namespace InvoicePdfParser.Api.Rag;

/// <summary>In-memory vector store: a list of chunks and a brute-force cosine search. Rebuilt on every start.</summary>
public sealed class InMemoryChunkStore : IChunkStore
{
    private volatile IReadOnlyList<DocumentChunk> _chunks = [];
    private volatile bool _ready;

    public bool IsReady => _ready;

    public Task ReplaceAllAsync(IReadOnlyList<DocumentChunk> chunks, CancellationToken ct)
    {
        _chunks = chunks;
        _ready = true;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ChunkHit>> SearchAsync(string query, ReadOnlyMemory<float> queryEmbedding, int topK, CancellationToken ct)
    {
        IReadOnlyList<ChunkHit> hits = _chunks
            .Select(c => new ChunkHit(c.Source, c.ChunkIndex, c.Content, Cosine(queryEmbedding.Span, c.Embedding.Span)))
            .OrderByDescending(h => h.Score)
            .Take(topK)
            .ToList();
        return Task.FromResult(hits);
    }

    public static double Cosine(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != b.Length)
            throw new ArgumentException($"Vector sizes differ: {a.Length} vs {b.Length}.");

        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += (double)a[i] * b[i];
            normA += (double)a[i] * a[i];
            normB += (double)b[i] * b[i];
        }
        return normA == 0 || normB == 0 ? 0 : dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }
}
