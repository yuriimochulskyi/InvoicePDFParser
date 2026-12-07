using InvoicePdfParser.Api.Configuration;
using InvoicePdfParser.Api.Rag;

namespace InvoicePdfParser.Tests;

public sealed class RagOptionsTests
{
    private static AiOptions Azure() => new()
    {
        AzureOpenAI = { Endpoint = "https://resource.services.ai.azure.com/", ApiKey = "test-key" },
        AzureAiSearch = { Endpoint = "https://search.search.windows.net", ApiKey = "test-key", IndexName = "repo-docs" },
    };

    [Fact]
    public void Defaults_are_valid_without_any_cloud_setting()
    {
        Assert.Empty(new RagOptions().Validate(new AiOptions()));
    }

    [Fact]
    public void Azure_embeddings_need_the_azure_resource_even_when_chat_stays_on_ollama()
    {
        var errors = new RagOptions { Embeddings = RagEmbeddings.AzureOpenAI }.Validate(new AiOptions { Provider = AiProvider.Ollama });

        Assert.Contains(errors, e => e.Contains("Ai:AzureOpenAI:Endpoint"));
    }

    [Fact]
    public void Azure_ai_search_needs_endpoint_and_key()
    {
        var errors = new RagOptions { VectorStore = RagVectorStore.AzureAiSearch }.Validate(new AiOptions());

        Assert.Contains(errors, e => e.Contains("Ai:AzureAiSearch:Endpoint"));
    }

    [Theory]
    [InlineData("Repo-Docs")]
    [InlineData("-docs")]
    [InlineData("repo_docs")]
    [InlineData("r")]
    public void Index_name_must_follow_the_service_rules(string name)
    {
        var ai = Azure();
        ai.AzureAiSearch.IndexName = name;

        var errors = new RagOptions { VectorStore = RagVectorStore.AzureAiSearch, Embeddings = RagEmbeddings.AzureOpenAI }.Validate(ai);

        Assert.Contains(errors, e => e.Contains("IndexName"));
    }

    [Fact]
    public void Full_azure_configuration_is_valid()
    {
        Assert.Empty(new RagOptions { VectorStore = RagVectorStore.AzureAiSearch, Embeddings = RagEmbeddings.AzureOpenAI }.Validate(Azure()));
    }

    [Theory]
    [InlineData(300, 300, 5)]
    [InlineData(300, -1, 5)]
    [InlineData(300, 50, 0)]
    [InlineData(10, 5, 5)]
    public void Chunking_and_top_k_are_range_checked(int chunkWords, int overlapWords, int topK)
    {
        var options = new RagOptions { ChunkWords = chunkWords, OverlapWords = overlapWords, TopK = topK };

        Assert.NotEmpty(options.Validate(new AiOptions()));
    }
}
