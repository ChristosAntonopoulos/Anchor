using System.Text.Json;
using System.Text.Json.Serialization;

namespace POS.Application.Services.LockScreen;

/// <summary>
/// Loads the curated 100-quote seed from the embedded JSON catalog.
/// </summary>
public static class LockScreenQuoteCatalog
{
    public const int ExpectedCount = 100;
    private const string ResourceName = "POS.Application.SeedAssets.lockscreen-quotes.json";

    public sealed record SeedQuote(string Text, string Author);

    public static IReadOnlyList<SeedQuote> Load()
    {
        var assembly = typeof(LockScreenQuoteCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded lock-screen quote catalog '{ResourceName}' is missing.");
        return Parse(stream);
    }

    public static IReadOnlyList<SeedQuote> Parse(Stream stream)
    {
        var items = JsonSerializer.Deserialize<List<SeedQuoteDto>>(stream, JsonOptions)
            ?? throw new InvalidOperationException("Lock-screen quote catalog JSON was empty.");
        var quotes = new List<SeedQuote>(items.Count);
        foreach (var item in items)
        {
            var text = (item.Text ?? string.Empty).Trim();
            var author = (item.Author ?? string.Empty).Trim();
            if (text.Length == 0 || author.Length == 0)
                throw new InvalidOperationException("Lock-screen quote catalog contains an empty text or author.");
            quotes.Add(new SeedQuote(text, author));
        }
        return quotes;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private sealed class SeedQuoteDto
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("author")]
        public string? Author { get; set; }
    }
}
