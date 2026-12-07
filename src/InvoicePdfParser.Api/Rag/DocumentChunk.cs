namespace InvoicePdfParser.Api.Rag;

/// <summary>
/// One window of a markdown file with its embedding. <paramref name="Source"/> is the path relative
/// to the repository root; <paramref name="ChunkIndex"/> is the window's position within that file.
/// </summary>
public sealed record DocumentChunk(string Source, int ChunkIndex, string Content, ReadOnlyMemory<float> Embedding);
