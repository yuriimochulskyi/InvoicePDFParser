using System.Text.RegularExpressions;

namespace InvoicePdfParser.Api.Rag;

/// <summary>Fixed-size word windows with overlap. Headings are not used; see the README for what a better chunker would do.</summary>
public static partial class MarkdownChunker
{
    /// <summary>
    /// Removes regions marked <c>&lt;!-- rag:skip --&gt;</c> … <c>&lt;!-- /rag:skip --&gt;</c>. Content about the
    /// knowledge base itself, such as a table of its own demo answers, would otherwise be retrieved as the
    /// answer to those very questions. An unclosed marker skips to the end of the file.
    /// </summary>
    public static string RemoveSkippedRegions(string markdown) => SkippedRegion().Replace(markdown, " ");

    public static IReadOnlyList<string> Split(string text, int chunkWords, int overlapWords)
    {
        if (chunkWords <= 0 || overlapWords < 0 || overlapWords >= chunkWords)
            throw new ArgumentOutOfRangeException(nameof(overlapWords), "0 <= overlap < chunk size");

        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var chunks = new List<string>();
        var step = chunkWords - overlapWords;
        for (var start = 0; start < words.Length; start += step)
        {
            var count = Math.Min(chunkWords, words.Length - start);
            chunks.Add(string.Join(' ', words, start, count));
            if (start + count >= words.Length)
                break;
        }
        return chunks;
    }

    [GeneratedRegex(@"<!--\s*rag:skip\s*-->.*?(?:<!--\s*/rag:skip\s*-->|\z)", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex SkippedRegion();
}
