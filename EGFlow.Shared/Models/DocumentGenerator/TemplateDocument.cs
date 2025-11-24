namespace EGFlow.Shared.Models.DocumentGenerator;

/// <summary>
/// Template document structure for EG Document Generator API
/// </summary>
public class TemplateDocument
{
    /// <summary>
    /// HTML template body (required)
    /// </summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// HTML template header (optional)
    /// </summary>
    public string? Header { get; set; }

    /// <summary>
    /// HTML template footer (optional)
    /// </summary>
    public string? Footer { get; set; }

    /// <summary>
    /// Output filename (optional, overrides FileNameSettings)
    /// </summary>
    public string? FileName { get; set; }

    /// <summary>
    /// Author information (optional)
    /// </summary>
    public AuthorInformation? AuthorInformation { get; set; }
}

public class AuthorInformation
{
    public string DocumentAuthor { get; set; } = string.Empty;
    public string DocumentAuthorCulture { get; set; } = "sv-SE";
}
