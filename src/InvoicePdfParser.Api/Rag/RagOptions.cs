using System.Text.RegularExpressions;
using InvoicePdfParser.Api.Configuration;

namespace InvoicePdfParser.Api.Rag;

/// <summary>
/// Switches and chunking of the knowledge base. Endpoints, keys and model names live in the
/// <c>Ai</c> section next to the chat settings, so one resource is configured once.
/// </summary>
public sealed partial class RagOptions
{
    public const string Section = "Rag";

    /// <summary>Folder with the markdown knowledge base, relative to the content root. Its parent's README.md is indexed too.</summary>
    public string DocsPath { get; set; } = "docs";

    public RagVectorStore VectorStore { get; set; } = RagVectorStore.InMemory;

    public RagEmbeddings Embeddings { get; set; } = RagEmbeddings.Ollama;

    public int ChunkWords { get; set; } = 300;

    public int OverlapWords { get; set; } = 50;

    public int TopK { get; set; } = 5;

    /// <summary>Configuration problems, checked once at startup like <see cref="AiOptions.Validate"/>.</summary>
    public IReadOnlyList<string> Validate(AiOptions ai)
    {
        var errors = new List<string>();
        if (ChunkWords is < 50 or > 2000)
            errors.Add($"Rag:ChunkWords must be between 50 and 2000 (was {ChunkWords}).");
        if (OverlapWords < 0 || OverlapWords >= ChunkWords)
            errors.Add($"Rag:OverlapWords must be at least 0 and less than Rag:ChunkWords (was {OverlapWords}).");
        if (TopK is < 1 or > 20)
            errors.Add($"Rag:TopK must be between 1 and 20 (was {TopK}).");

        if (Embeddings == RagEmbeddings.Ollama)
        {
            if (!Uri.TryCreate(ai.Ollama.Endpoint, UriKind.Absolute, out _))
                errors.Add("Rag:Embeddings is Ollama, so Ai:Ollama:Endpoint must be an absolute URL.");
            if (string.IsNullOrWhiteSpace(ai.Ollama.EmbeddingModel))
                errors.Add("Rag:Embeddings is Ollama, so Ai:Ollama:EmbeddingModel must be set, e.g. nomic-embed-text.");
        }
        else
        {
            // Checked here, not by AiOptions: the chat may stay on Ollama while embeddings come from Azure.
            if (!Uri.TryCreate(ai.AzureOpenAI.Endpoint, UriKind.Absolute, out _) || string.IsNullOrWhiteSpace(ai.AzureOpenAI.ApiKey))
                errors.Add("Rag:Embeddings is AzureOpenAI, so Ai:AzureOpenAI:Endpoint and Ai:AzureOpenAI:ApiKey must be set (dotnet user-secrets).");
            if (string.IsNullOrWhiteSpace(ai.AzureOpenAI.EmbeddingDeployment))
                errors.Add("Rag:Embeddings is AzureOpenAI, so Ai:AzureOpenAI:EmbeddingDeployment must be set, e.g. text-embedding-3-small.");
        }

        if (VectorStore == RagVectorStore.AzureAiSearch)
        {
            var search = ai.AzureAiSearch;
            if (!Uri.TryCreate(search.Endpoint, UriKind.Absolute, out _) || string.IsNullOrWhiteSpace(search.ApiKey))
                errors.Add("Rag:VectorStore is AzureAiSearch, so Ai:AzureAiSearch:Endpoint and Ai:AzureAiSearch:ApiKey must be set (dotnet user-secrets).");
            if (!IndexName().IsMatch(search.IndexName ?? ""))
                errors.Add($"Ai:AzureAiSearch:IndexName '{search.IndexName}' must be lowercase letters, digits and dashes, 2-128 characters, starting with a letter or digit.");
        }
        return errors;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,127}$")]
    private static partial Regex IndexName();
}
