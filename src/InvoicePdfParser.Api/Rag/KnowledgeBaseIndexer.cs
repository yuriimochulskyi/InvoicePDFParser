using System.ClientModel;
using System.Diagnostics;

namespace InvoicePdfParser.Api.Rag;

/// <summary>
/// Reads every markdown file of the knowledge base at startup, chunks and embeds it, and
/// replaces the contents of the <see cref="IChunkStore"/>. Runs in the background so the
/// invoice API is up even when the embedding model is missing; /ask reports 503 until the
/// store is ready.
/// </summary>
public sealed class KnowledgeBaseIndexer(
    RagOptions options, string contentRootPath, RagEmbedder embedder, IChunkStore store,
    ILogger<KnowledgeBaseIndexer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var files = FindFiles(out var root);
            var pieces = new List<(string Source, int Index, string Content)>();
            foreach (var path in files)
            {
                var source = Path.GetRelativePath(root, path).Replace('\\', '/');
                var text = await File.ReadAllTextAsync(path, stoppingToken);
                var chunks = MarkdownChunker.Split(MarkdownChunker.RemoveSkippedRegions(text), options.ChunkWords, options.OverlapWords);
                for (var i = 0; i < chunks.Count; i++)
                    pieces.Add((source, i, chunks[i]));
            }

            var vectors = await embedder.EmbedDocumentsAsync(pieces.Select(p => p.Content).ToList(), stoppingToken);
            var embedded = sw.ElapsedMilliseconds;
            await store.ReplaceAllAsync(pieces.Select((p, i) => new DocumentChunk(p.Source, p.Index, p.Content, vectors[i])).ToList(), stoppingToken);

            logger.LogInformation(
                "Knowledge base indexed: {Files} files, {Chunks} chunks, {Dimensions} dimensions, embeddings {Provider}/{Model}, store {Store}, embedded in {Embedded} ms, total {Elapsed} ms",
                files.Count, pieces.Count, vectors.Count > 0 ? vectors[0].Length : 0, embedder.Provider, embedder.Model, store.GetType().Name,
                embedded, sw.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (ClientResultException ex) when (ex.Status == 404)
        {
            if (embedder.Provider == RagEmbeddings.Ollama)
                logger.LogError(ex, "Embedding model {Model} is not in Ollama. Run: ollama pull {Model}. POST /api/ask will answer 503",
                    embedder.Model, embedder.Model);
            else
                logger.LogError(ex, "Embedding deployment {Model} was not found on the Azure resource (Ai:AzureOpenAI:EmbeddingDeployment). POST /api/ask will answer 503",
                    embedder.Model);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Knowledge base indexing failed after {Elapsed} ms; POST /api/ask will answer 503", sw.ElapsedMilliseconds);
        }
    }

    /// <summary>All *.md under the docs folder plus the README.md next to it; <paramref name="root"/> is the folder names are relative to.</summary>
    private List<string> FindFiles(out string root)
    {
        var docs = Path.GetFullPath(Path.Combine(contentRootPath, options.DocsPath));
        root = Path.GetDirectoryName(docs.TrimEnd(Path.DirectorySeparatorChar)) ?? docs;

        var files = new List<string>();
        if (Directory.Exists(docs))
            files.AddRange(Directory.EnumerateFiles(docs, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
        else
            logger.LogWarning("Knowledge base folder {Docs} does not exist (Rag:DocsPath)", docs);

        var readme = Path.Combine(root, "README.md");
        if (File.Exists(readme))
            files.Add(readme);
        return files;
    }
}
