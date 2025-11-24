namespace EGFlow.Shared.Models.DocumentGenerator;

/// <summary>
/// Request to generate PDF from template
/// </summary>
public class PdfFromTemplateRequest
{
    public TemplateCommand TemplateCommand { get; set; } = new();
    public FileNameSettings? FileNameSettings { get; set; }
    public PdfGenerateSettings? Settings { get; set; }
}

/// <summary>
/// Template command with template and data
/// </summary>
public class TemplateCommand
{
    public TemplateDocument Template { get; set; } = new();
    public object Data { get; set; } = new();
}

/// <summary>
/// File name settings for response
/// </summary>
public class FileNameSettings
{
    public string FileName { get; set; } = "document.pdf";
    public string ContentType { get; set; } = "application/pdf";
}

/// <summary>
/// Request to generate HTML from template
/// </summary>
public class OutputFromTemplateRequest
{
    public TemplateDocument Template { get; set; } = new();
    public object Data { get; set; } = new();
}

/// <summary>
/// Request to generate string from template
/// </summary>
public class StringFromTemplateRequest
{
    public string Template { get; set; } = string.Empty;
    public object Data { get; set; } = new();
}

/// <summary>
/// Response from template generation
/// </summary>
public class TemplateGenerateResponse
{
    public string Body { get; set; } = string.Empty;
    public string? Header { get; set; }
    public string? Footer { get; set; }
    public string? FileName { get; set; }
}

/// <summary>
/// Response from string template generation
/// </summary>
public class StringGenerateResponse
{
    public string Output { get; set; } = string.Empty;
}
