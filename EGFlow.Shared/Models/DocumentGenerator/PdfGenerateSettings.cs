namespace EGFlow.Shared.Models.DocumentGenerator;

/// <summary>
/// PDF generation settings for EG Document Generator API
/// </summary>
public class PdfGenerateSettings
{
    /// <summary>
    /// Page orientation (Portrait or Landscape)
    /// </summary>
    public string Orientation { get; set; } = "Portrait";

    /// <summary>
    /// Page size (A4, Letter, etc.)
    /// </summary>
    public string PageSize { get; set; } = "A4";

    /// <summary>
    /// Custom page height in mm (optional)
    /// </summary>
    public double? PageHeight { get; set; }

    /// <summary>
    /// Custom page width in mm (optional)
    /// </summary>
    public double? PageWidth { get; set; }

    /// <summary>
    /// Left margin in mm
    /// </summary>
    public double MarginLeft { get; set; } = 10;

    /// <summary>
    /// Right margin in mm
    /// </summary>
    public double MarginRight { get; set; } = 10;

    /// <summary>
    /// Top margin in mm
    /// </summary>
    public double MarginTop { get; set; } = 10;

    /// <summary>
    /// Bottom margin in mm
    /// </summary>
    public double MarginBottom { get; set; } = 10;

    /// <summary>
    /// Footer height in mm (optional)
    /// </summary>
    public double? FooterHeight { get; set; }

    /// <summary>
    /// Draw divider line for footer
    /// </summary>
    public bool FooterDrawDividerLine { get; set; } = false;

    /// <summary>
    /// Header height in mm (optional)
    /// </summary>
    public double? HeaderHeight { get; set; }

    /// <summary>
    /// Draw divider line for header
    /// </summary>
    public bool HeaderDrawDividerLine { get; set; } = false;

    /// <summary>
    /// Print HTML backgrounds
    /// </summary>
    public bool PrintHtmlBackgrounds { get; set; } = true;

    /// <summary>
    /// Apply margin to header and footer
    /// </summary>
    public bool ApplyMarginToHeaderAndFooter { get; set; } = false;
}
