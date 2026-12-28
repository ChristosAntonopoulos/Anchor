using POS.Core.Exceptions;

namespace POS.Application.Services.LockScreen;

/// <summary>
/// Shared validation and timeout clamp for lock-screen quotes.
/// </summary>
public static class LockScreenQuoteRules
{
    public const int DefaultTimeoutSeconds = 18;
    public const int MinTimeoutSeconds = 10;
    public const int MaxTimeoutSeconds = 60;
    public const int MaxTextLength = 400;
    public const int MaxAuthorLength = 80;

    public static string NormalizeText(string? text)
    {
        var value = (text ?? string.Empty).Trim();
        if (value.Length == 0)
            throw new ValidationException("text", "Quote text cannot be empty.");
        if (value.Length > MaxTextLength)
            throw new ValidationException("text", $"Quote text must be {MaxTextLength} characters or fewer.");
        return value;
    }

    public static string NormalizeAuthor(string? author)
    {
        var value = (author ?? string.Empty).Trim();
        if (value.Length == 0)
            throw new ValidationException("author", "Author cannot be empty.");
        if (value.Length > MaxAuthorLength)
            throw new ValidationException("author", $"Author must be {MaxAuthorLength} characters or fewer.");
        return value;
    }

    public static int ClampTimeout(int? seconds)
    {
        var value = seconds ?? DefaultTimeoutSeconds;
        if (value < MinTimeoutSeconds) return MinTimeoutSeconds;
        if (value > MaxTimeoutSeconds) return MaxTimeoutSeconds;
        return value;
    }
}
