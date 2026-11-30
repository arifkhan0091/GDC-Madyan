namespace CollegeMS.Services;

/// <summary>Model for the shared searchable (typeable) dropdown partial.</summary>
public class SearchSelectVm
{
    public string Name { get; set; } = "";
    public string Id { get; set; } = "";
    public string AllLabel { get; set; } = "All";
    public string Placeholder { get; set; } = "Type to search...";
    public string? Selected { get; set; }
    public List<(string Value, string Text)> Options { get; set; } = new();
    /// <summary>Optional extra field names to blank before submit (dependent filters).</summary>
    public string[] ClearOnChange { get; set; } = Array.Empty<string>();
}
