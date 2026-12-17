using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Notes;

/// <summary>
/// Free-form note, optionally linked to a task (e.g. nightly ritual, voice, manual).
/// </summary>
public class Note : EntityBase
{
    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty; // YYYY-MM-DD

    [BsonElement("text")]
    public string Text { get; set; } = string.Empty;

    [BsonElement("source")]
    public string Source { get; set; } = "manual"; // nightly-ritual|voice|manual|…

    [BsonElement("linkedTaskId")]
    public string? LinkedTaskId { get; set; }

    [BsonElement("tags")]
    public List<string> Tags { get; set; } = new();
}
