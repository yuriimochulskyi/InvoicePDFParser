namespace InvoicePdfParser.Api.Rag;

/// <summary>A search result. <see cref="Score"/> is store-specific: cosine similarity in memory, a fused rank score in a hybrid search.</summary>
public sealed record ChunkHit(string Source, int ChunkIndex, string Content, double Score);
