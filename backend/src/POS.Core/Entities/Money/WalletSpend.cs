using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Money;

/// <summary>
/// A personal spend: Google Wallet capture or a manual expense.
/// </summary>
public class WalletSpend : DayAnchoredEntity
{
    [BsonElement("merchant")]
    public string Merchant { get; set; } = string.Empty;

    [BsonElement("amount")]
    public decimal Amount { get; set; }

    [BsonElement("currency")]
    public string Currency { get; set; } = "EUR";

    [BsonElement("sourceNotificationId")]
    public string SourceNotificationId { get; set; } = string.Empty;

    [BsonElement("packageName")]
    public string PackageName { get; set; } = string.Empty;

    [BsonElement("rawText")]
    public string? RawText { get; set; }

    [BsonElement("categoryId")]
    public string? CategoryId { get; set; }

    /// <summary>wallet or manual</summary>
    [BsonElement("source")]
    public string Source { get; set; } = "wallet";

    [BsonElement("note")]
    public string? Note { get; set; }
}
