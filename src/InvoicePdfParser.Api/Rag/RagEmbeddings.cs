namespace InvoicePdfParser.Api.Rag;

public enum RagEmbeddings
{
    /// <summary>Ai:Ollama:EmbeddingModel on the local Ollama, e.g. nomic-embed-text (768 dimensions).</summary>
    Ollama,

    /// <summary>Ai:AzureOpenAI:EmbeddingDeployment on the Foundry resource, e.g. text-embedding-3-small (1536 dimensions).</summary>
    AzureOpenAI,
}
