namespace InvoicePdfParser.Api.Rag;

/// <summary>
/// Where the knowledge base chunks live and how they are searched. The in-memory store is
/// pure vector search; a search service may combine it with keyword search, so scores are
/// only comparable within one store.
/// </summary>
public interface IChunkStore
{
    /// <summary>True once the last <see cref="ReplaceAllAsync"/> finished.</summary>
    bool IsReady { get; }

    /// <summary>Makes the store hold exactly these chunks: new and changed ones are written, chunks of removed or shortened files are deleted.</summary>
    Task ReplaceAllAsync(IReadOnlyList<DocumentChunk> chunks, CancellationToken ct);

    /// <summary>The <paramref name="topK"/> best chunks for a question, given as text and as its embedding.</summary>
    Task<IReadOnlyList<ChunkHit>> SearchAsync(string query, ReadOnlyMemory<float> queryEmbedding, int topK, CancellationToken ct);
}
