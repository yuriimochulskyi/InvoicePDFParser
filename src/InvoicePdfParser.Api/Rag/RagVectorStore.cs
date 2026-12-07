namespace InvoicePdfParser.Api.Rag;

public enum RagVectorStore
{
    /// <summary>A list in process memory with brute-force cosine search; rebuilt on every start.</summary>
    InMemory,

    /// <summary>An Azure AI Search index with hybrid (keyword + vector) search.</summary>
    AzureAiSearch,
}
