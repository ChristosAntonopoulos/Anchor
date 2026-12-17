namespace Anchor.Desktop.Launcher;

internal sealed class PinDto
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Kind { get; set; } = "exe";
    public string Target { get; set; } = "";
    public string? Args { get; set; }
    public string? WorkingDir { get; set; }
    public string? IconPath { get; set; }
    public int? IconIndex { get; set; }
    public int Order { get; set; }
    public string? Monitor { get; set; }
    public string AddedBy { get; set; } = "user";
    public bool Missing { get; set; }
}

internal sealed class PinSetDto
{
    public int SchemaVersion { get; set; } = 1;
    public int Revision { get; set; }
    public string UpdatedAt { get; set; } = "";
    public List<PinDto> Pins { get; set; } = new();
}
