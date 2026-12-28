using POS.Application.DTOs;

namespace POS.Application.DTOs.LockScreen;

public class LockScreenQuoteDto : ResponseDto
{
    public string Text { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public int Order { get; set; }
}

public class LockScreenQuoteCatalogDto
{
    public List<LockScreenQuoteDto> Items { get; set; } = new();
    public int Count { get; set; }
    public int TimeoutSeconds { get; set; }
}

public class LockScreenSettingsDto
{
    public int TimeoutSeconds { get; set; }
}

public class CreateLockScreenQuoteRequest
{
    public string Text { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
}

public class ReplaceLockScreenQuoteRequest
{
    public string Text { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
}

public class UpdateLockScreenSettingsRequest
{
    public int? TimeoutSeconds { get; set; }
}
