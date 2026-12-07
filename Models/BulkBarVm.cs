namespace CollegeMS.ViewModels;

/// <summary>Settings for the "N selected - Delete selected" bar shown on list screens (Ctrl+click multi-select).</summary>
public sealed class BulkBarVm
{
    public string Area { get; set; } = "";
    public string Controller { get; set; } = "";
    public string Action { get; set; } = "BulkDelete";
    public string Noun { get; set; } = "records";
    public bool IsRecycleBin { get; set; }
    public bool ShowPermanentDelete { get; set; }
    public Dictionary<string, string> Hidden { get; set; } = new();
}
