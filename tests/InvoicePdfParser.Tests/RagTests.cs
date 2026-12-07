using InvoicePdfParser.Api.Rag;

namespace InvoicePdfParser.Tests;

public sealed class RagTests
{
    [Fact]
    public void Chunker_overlaps_windows_and_keeps_every_word()
    {
        var text = string.Join(' ', Enumerable.Range(1, 700).Select(i => $"w{i}"));

        var chunks = MarkdownChunker.Split(text, chunkWords: 300, overlapWords: 50);

        Assert.Equal(3, chunks.Count);                       // 0-299, 250-549, 500-699
        Assert.StartsWith("w1 ", chunks[0]);
        Assert.StartsWith("w251 ", chunks[1]);
        Assert.EndsWith(" w700", chunks[2]);
        Assert.Equal(300, chunks[0].Split(' ').Length);
        Assert.Equal(200, chunks[2].Split(' ').Length);
    }

    [Fact]
    public void Chunker_returns_one_chunk_for_a_short_text()
    {
        var chunks = MarkdownChunker.Split("# Title\n\nA few words.", 300, 50);

        Assert.Single(chunks);
        Assert.Equal("# Title A few words.", chunks[0]);
    }

    [Fact]
    public void Skipped_regions_are_removed_before_chunking()
    {
        const string text = "Intro.\n<!-- rag:skip -->\n| What is the weather? | I don't know |\n<!-- /rag:skip -->\nOutro.";

        Assert.Equal("Intro. Outro.", string.Join(' ', MarkdownChunker.Split(MarkdownChunker.RemoveSkippedRegions(text), 300, 50)));
    }

    [Fact]
    public void Several_skipped_regions_and_an_unclosed_marker_are_handled()
    {
        const string text = "a <!--rag:skip--> b <!-- /rag:skip --> c <!-- RAG:SKIP --> d <!-- /rag:skip --> e <!-- rag:skip --> f";

        Assert.Equal("a c e", string.Join(' ', MarkdownChunker.Split(MarkdownChunker.RemoveSkippedRegions(text), 300, 50)));
    }

    [Fact]
    public void Cosine_is_one_for_parallel_and_zero_for_orthogonal_vectors()
    {
        Assert.Equal(1.0, InMemoryChunkStore.Cosine([1, 2, 3], [2, 4, 6]), precision: 9);
        Assert.Equal(0.0, InMemoryChunkStore.Cosine([1, 0], [0, 1]), precision: 9);
        Assert.Equal(-1.0, InMemoryChunkStore.Cosine([1, 0], [-1, 0]), precision: 9);
    }

    [Fact]
    public async Task In_memory_search_ranks_by_similarity_and_honours_top_k()
    {
        var store = new InMemoryChunkStore();
        Assert.False(store.IsReady);
        await store.ReplaceAllAsync(
        [
            new DocumentChunk("a.md", 0, "far", new float[] { 0, 1 }),
            new DocumentChunk("b.md", 0, "near", new float[] { 1, 0.1f }),
            new DocumentChunk("c.md", 0, "exact", new float[] { 1, 0 }),
        ], CancellationToken.None);

        var hits = await store.SearchAsync("question", new float[] { 1, 0 }, topK: 2, CancellationToken.None);

        Assert.True(store.IsReady);
        Assert.Equal(["c.md", "b.md"], hits.Select(h => h.Source));
        Assert.True(hits[0].Score > hits[1].Score);
    }
}
