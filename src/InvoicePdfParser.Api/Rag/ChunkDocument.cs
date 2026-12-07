using System.Text.Json.Serialization;

namespace InvoicePdfParser.Api.Rag;

/// <summary>The shape of one chunk in the Azure AI Search index; property names match the index fields.</summary>
public sealed class ChunkDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("content")]
    public string Content { get; set; } = "";

    [JsonPropertyName("source")]
    public string Source { get; set; } = "";

    [JsonPropertyName("chunkIndex")]
    public int ChunkIndex { get; set; }

    [JsonPropertyName("embedding")]
    public ReadOnlyMemory<float> Embedding { get; set; }
}
