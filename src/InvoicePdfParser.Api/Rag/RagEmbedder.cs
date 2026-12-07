using Microsoft.Extensions.AI;

namespace InvoicePdfParser.Api.Rag;

/// <summary>
/// Embeds documents and questions through any <see cref="IEmbeddingGenerator{TInput,TEmbedding}"/>.
/// Some models are trained with task prefixes (nomic-embed-text: "search_document: " and
/// "search_query: "); others take the text as is, so the prefixes are per model.
/// </summary>
public sealed class RagEmbedder(
    IEmbeddingGenerator<string, Embedding<float>> generator, RagEmbeddings provider, string model,
    string documentPrefix = "", string queryPrefix = "")
{
    /// <summary>Inputs per request; well under the provider limits, and a failed batch is cheap to retry.</summary>
    private const int BatchSize = 64;

    public RagEmbeddings Provider { get; } = provider;

    public string Model { get; } = model;

    public async Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedDocumentsAsync(IReadOnlyList<string> texts, CancellationToken ct)
    {
        var vectors = new List<ReadOnlyMemory<float>>(texts.Count);
        foreach (var batch in texts.Chunk(BatchSize))
        {
            var embeddings = await generator.GenerateAsync(batch.Select(t => documentPrefix + t), cancellationToken: ct);
            vectors.AddRange(embeddings.Select(e => e.Vector));
        }
        return vectors;
    }

    public async Task<ReadOnlyMemory<float>> EmbedQueryAsync(string text, CancellationToken ct) =>
        await generator.GenerateVectorAsync(queryPrefix + text, cancellationToken: ct);
}
