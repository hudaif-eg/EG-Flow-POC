using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace EGFlow.API.Models;

/// <summary>
/// Request model for uploading XML batch files
/// </summary>
public class UploadBatchRequest
{
    /// <summary>
    /// XML file to upload (max 10MB, .xml extension required)
    /// </summary>
    [Required(ErrorMessage = "XML file is required")]
    public IFormFile File { get; set; } = null!;

    /// <summary>
    /// Organization identifier (GUID generated during organization registration)
    /// </summary>
    [Required(ErrorMessage = "Organization ID is required")]
    [FromHeader(Name = "X-Customer-Id")]
    public string OrganizationId { get; set; } = string.Empty;
}