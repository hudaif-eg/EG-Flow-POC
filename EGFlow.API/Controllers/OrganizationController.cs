using Microsoft.AspNetCore.Mvc;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;
using EGFlow.API.Models;

namespace EGFlow.API.Controllers;

[ApiController]
[Route("api/organizations")]
public class OrganizationController : ControllerBase
{
    private readonly ILogger<OrganizationController> _logger;
    private readonly IBlobStorageService _blobService;

    public OrganizationController(
        ILogger<OrganizationController> logger,
        IBlobStorageService blobService)
    {
        _logger = logger;
        _blobService = blobService;
    }

    /// <summary>
    /// GET /api/organizations/{organizationId}
    /// Gets the information for a specific organization
    /// </summary>
    [HttpGet("{organizationId}")]
    public async Task<IActionResult> GetOrganization(string organizationId)
    {
        try
        {
            _logger.LogInformation("Getting organization info for {OrganizationId}", organizationId);

            // Download organization.json from blob
            var container = $"{organizationId}-data";
            var path = "organization.json";

            var organizationJson = await _blobService.DownloadAsStringAsync(container, path);

            if (string.IsNullOrEmpty(organizationJson))
            {
                _logger.LogWarning("Organization {OrganizationId} not found", organizationId);
                return NotFound(new
                {
                    success = false,
                    error = $"Organization '{organizationId}' not found"
                });
            }

            var options = new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
            var organization = System.Text.Json.JsonSerializer.Deserialize<OrganizationMetadata>(organizationJson, options);

            _logger.LogInformation("Retrieved organization info for {OrganizationId}", organizationId);

            return Ok(new
            {
                success = true,
                data = organization
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting organization {OrganizationId}", organizationId);
            return StatusCode(500, new
            {
                success = false,
                error = "Failed to retrieve organization information",
                details = ex.Message
            });
        }
    }

    /// <summary>
    /// POST /api/organizations
    /// Creates a new organization with auto-generated GUID
    /// Accepts multipart/form-data for template file uploads
    /// </summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(object), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateOrganization([FromForm] OrganizationCreateFormData formData)
    {
        try
        {
            // Validate required fields
            if (string.IsNullOrWhiteSpace(formData.OrganizationName))
            {
                return BadRequest(new
                {
                    success = false,
                    error = "OrganizationName is required"
                });
            }

            // Auto-generate GUID for organizationId
            var organizationId = Guid.NewGuid().ToString();
            
            _logger.LogInformation("Creating organization {OrganizationName} with ID {OrganizationId}", 
                formData.OrganizationName, organizationId);

            // Create containers
            var dataContainer = $"{organizationId}-data";
            await _blobService.CreateContainerIfNotExistsAsync(dataContainer);
            
            // Create metadata container for current year
            var currentYear = DateTime.UtcNow.Year;
            var metadataContainer = $"{organizationId}-metadata-{currentYear}";
            await _blobService.CreateContainerIfNotExistsAsync(metadataContainer);
            _logger.LogInformation("Created metadata container {Container}", metadataContainer);
            
            // Create documents-type container for current year
            var documentsTypeContainer = $"{organizationId}-documents-type-{currentYear}";
            await _blobService.CreateContainerIfNotExistsAsync(documentsTypeContainer);
            _logger.LogInformation("Created documents-type container {Container}", documentsTypeContainer);

            // Upload custom templates if provided
            var templateConfig = new TemplateConfig();
            
            if (formData.TemplateInvoice != null)
            {
                var invoicePath = $"templates/custom-invoice.html";
                using var stream = formData.TemplateInvoice.OpenReadStream();
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                await _blobService.UploadAsync(dataContainer, invoicePath, content);
                templateConfig.Invoice = $"{organizationId}-data/templates/custom-invoice.html";
                _logger.LogInformation("Uploaded custom invoice template for {OrgId}", organizationId);
            }
            else
            {
                templateConfig.Invoice = "templates/standard/invoice-SE.html";
            }

            if (formData.TemplateEmail != null)
            {
                var emailPath = $"templates/custom-email.html";
                using var stream = formData.TemplateEmail.OpenReadStream();
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                await _blobService.UploadAsync(dataContainer, emailPath, content);
                templateConfig.Email = $"{organizationId}-data/templates/custom-email.html";
                _logger.LogInformation("Uploaded custom email template for {OrgId}", organizationId);
            }
            else
            {
                templateConfig.Email = "templates/standard/email-template.html";
            }

            if (formData.TemplateLetter != null)
            {
                var letterPath = $"templates/custom-letter.html";
                using var stream = formData.TemplateLetter.OpenReadStream();
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                await _blobService.UploadAsync(dataContainer, letterPath, content);
                templateConfig.Letter = $"{organizationId}-data/templates/custom-letter.html";
                _logger.LogInformation("Uploaded custom letter template for {OrgId}", organizationId);
            }
            else
            {
                templateConfig.Letter = "templates/standard/letter-template.html";
            }

            if (formData.TemplateSms != null)
            {
                var smsPath = $"templates/custom-sms.txt";
                using var stream = formData.TemplateSms.OpenReadStream();
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                await _blobService.UploadAsync(dataContainer, smsPath, content);
                templateConfig.Sms = $"{organizationId}-data/templates/custom-sms.txt";
                _logger.LogInformation("Uploaded custom SMS template for {OrgId}", organizationId);
            }
            else
            {
                templateConfig.Sms = "templates/standard/sms-template.txt";
            }

            // Build contact info
            ContactInfo? contactInfo = null;
            if (!string.IsNullOrWhiteSpace(formData.ContactEmail) || !string.IsNullOrWhiteSpace(formData.ContactPhone))
            {
                contactInfo = new ContactInfo
                {
                    SupportEmail = formData.ContactEmail,
                    SupportPhone = formData.ContactPhone
                };

                if (!string.IsNullOrWhiteSpace(formData.Street) || !string.IsNullOrWhiteSpace(formData.City))
                {
                    contactInfo.PostalAddress = new PostalAddress
                    {
                        Street = formData.Street,
                        City = formData.City,
                        ZipCode = formData.PostalCode
                    };
                }
            }

            // Build branding info
            BrandingInfo? branding = null;
            if (!string.IsNullOrWhiteSpace(formData.PrimaryColor) || !string.IsNullOrWhiteSpace(formData.LogoUrl))
            {
                branding = new BrandingInfo
                {
                    PrimaryColor = formData.PrimaryColor,
                    SecondaryColor = formData.SecondaryColor,
                    Logo = formData.LogoUrl
                };
            }

            // Build dispatch config
            var dispatch = new DispatchConfig
            {
                Email = formData.EnableEmail ? new EmailConfig { Enabled = true } : null,
                Sms = formData.EnableSms ? new SmsConfig { Enabled = true } : null,
                Letter = formData.EnableLetter ? new LetterConfig { Enabled = true } : null
            };

            // Create organization metadata
            var now = DateTime.UtcNow;
            var organization = new OrganizationMetadata
            {
                OrganizationId = organizationId,
                OrganizationName = formData.OrganizationName,
                OrganizationNumber = formData.OrganizationNumber,
                Country = formData.Country,
                Status = "Active",
                XmlFormat = formData.XmlFormat,
                XmlEncoding = formData.XmlEncoding ?? "UTF-8", // Default to UTF-8
                CreatedAt = now,
                UpdatedAt = now,
                ContactInfo = contactInfo,
                Branding = branding,
                Templates = templateConfig,
                Dispatch = dispatch
            };

            // Serialize and upload organization.json
            var path = "organization.json";
            var serializeOptions = new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            };
            var organizationJson = System.Text.Json.JsonSerializer.Serialize(organization, serializeOptions);
            await _blobService.UploadAsync(dataContainer, path, organizationJson);

            _logger.LogInformation("Created organization {OrganizationId} - {OrganizationName}", 
                organizationId, formData.OrganizationName);

            return CreatedAtAction(
                nameof(GetOrganization),
                new { organizationId = organizationId },
                new
                {
                    success = true,
                    message = $"Organization '{formData.OrganizationName}' created successfully",
                    organizationId = organizationId,
                    data = organization
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating organization");
            return StatusCode(500, new
            {
                success = false,
                error = "Failed to create organization",
                details = ex.Message
            });
        }
    }

    /// <summary>
    /// PUT /api/organizations/{organizationId}/templates
    /// Updates custom templates for an existing organization
    /// </summary>
    [HttpPut("{organizationId}/templates")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTemplates(
        string organizationId,
        [FromForm] UpdateTemplatesFormData formData)
    {
        try
        {
            _logger.LogInformation("Updating templates for organization {OrganizationId}", organizationId);

            // Load existing organization
            var container = $"{organizationId}-data";
            var orgJson = await _blobService.DownloadAsStringAsync(container, "organization.json");
            
            if (string.IsNullOrEmpty(orgJson))
            {
                return NotFound(new { success = false, error = $"Organization '{organizationId}' not found" });
            }

            var options = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var organization = System.Text.Json.JsonSerializer.Deserialize<OrganizationMetadata>(orgJson, options);

            if (organization.Templates == null)
            {
                organization.Templates = new TemplateConfig();
            }

            var updatedCount = 0;

            // Upload and update template paths
            if (formData.TemplateInvoice != null)
            {
                var path = "templates/custom-invoice.html";
                using var stream = formData.TemplateInvoice.OpenReadStream();
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                await _blobService.UploadAsync(container, path, content);
                organization.Templates.Invoice = $"{organizationId}-data/templates/custom-invoice.html";
                updatedCount++;
                _logger.LogInformation("Updated invoice template for {OrgId}", organizationId);
            }

            if (formData.TemplateEmail != null)
            {
                var path = "templates/custom-email.html";
                using var stream = formData.TemplateEmail.OpenReadStream();
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                await _blobService.UploadAsync(container, path, content);
                organization.Templates.Email = $"{organizationId}-data/templates/custom-email.html";
                updatedCount++;
                _logger.LogInformation("Updated email template for {OrgId}", organizationId);
            }

            if (formData.TemplateLetter != null)
            {
                var path = "templates/custom-letter.html";
                using var stream = formData.TemplateLetter.OpenReadStream();
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                await _blobService.UploadAsync(container, path, content);
                organization.Templates.Letter = $"{organizationId}-data/templates/custom-letter.html";
                updatedCount++;
                _logger.LogInformation("Updated letter template for {OrgId}", organizationId);
            }

            if (formData.TemplateSms != null)
            {
                var path = "templates/custom-sms.txt";
                using var stream = formData.TemplateSms.OpenReadStream();
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                await _blobService.UploadAsync(container, path, content);
                organization.Templates.Sms = $"{organizationId}-data/templates/custom-sms.txt";
                updatedCount++;
                _logger.LogInformation("Updated SMS template for {OrgId}", organizationId);
            }

            if (updatedCount == 0)
            {
                return BadRequest(new { success = false, error = "No template files provided" });
            }

            // Update organization.json
            organization.UpdatedAt = DateTime.UtcNow;
            var serializeOptions = new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            };
            var updatedJson = System.Text.Json.JsonSerializer.Serialize(organization, serializeOptions);
            await _blobService.UploadAsync(container, "organization.json", updatedJson);

            _logger.LogInformation("Updated {Count} template(s) for {OrgId}", updatedCount, organizationId);

            return Ok(new
            {
                success = true,
                message = $"Updated {updatedCount} template(s) successfully",
                data = organization.Templates
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating templates for {OrganizationId}", organizationId);
            return StatusCode(500, new
            {
                success = false,
                error = "Failed to update templates",
                details = ex.Message
            });
        }
    }

    /// <summary>
    /// PUT /api/organizations/{organizationId}
    /// Updates fields on an existing organization (only specific fields are changeable)
    /// </summary>
    [HttpPut("{organizationId}")]
    public async Task<IActionResult> UpdateOrganization(
        string organizationId,
        [FromBody] OrganizationUpdateRequest updateRequest)
    {
        try
        {
            _logger.LogInformation("Updating organization {OrganizationId}", organizationId);

            // Download existing organization
            var container = $"{organizationId}-data";
            var path = "organization.json";

            var existingJson = await _blobService.DownloadAsStringAsync(container, path);
            if (string.IsNullOrEmpty(existingJson))
            {
                _logger.LogWarning("Organization {OrganizationId} not found", organizationId);
                return NotFound(new
                {
                    success = false,
                    error = $"Organization '{organizationId}' not found"
                });
            }

            var options = new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
            var organization = System.Text.Json.JsonSerializer.Deserialize<OrganizationMetadata>(existingJson, options);

            // Update only provided fields
            if (!string.IsNullOrWhiteSpace(updateRequest.OrganizationName))
                organization.OrganizationName = updateRequest.OrganizationName;

            if (!string.IsNullOrWhiteSpace(updateRequest.OrganizationNumber))
                organization.OrganizationNumber = updateRequest.OrganizationNumber;

            if (!string.IsNullOrWhiteSpace(updateRequest.Status))
                organization.Status = updateRequest.Status;

            if (!string.IsNullOrWhiteSpace(updateRequest.Country))
                organization.Country = updateRequest.Country;

            if (updateRequest.ContactInfo != null)
                organization.ContactInfo = updateRequest.ContactInfo;

            if (updateRequest.Branding != null)
                organization.Branding = updateRequest.Branding;

            if (updateRequest.Templates != null)
                organization.Templates = updateRequest.Templates;

            if (updateRequest.Dispatch != null)
                organization.Dispatch = updateRequest.Dispatch;

            if (!string.IsNullOrWhiteSpace(updateRequest.XmlFormat))
                organization.XmlFormat = updateRequest.XmlFormat;

            if (!string.IsNullOrWhiteSpace(updateRequest.XmlEncoding))
                organization.XmlEncoding = updateRequest.XmlEncoding;

            // Update timestamp
            organization.UpdatedAt = DateTime.UtcNow;

            // Save updated organization
            var serializeOptions = new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            };
            var updatedJson = System.Text.Json.JsonSerializer.Serialize(organization, serializeOptions);

            await _blobService.UploadAsync(container, path, updatedJson);

            _logger.LogInformation("Updated organization {OrganizationId}", organizationId);

            return Ok(new
            {
                success = true,
                message = $"Organization '{organizationId}' updated successfully",
                data = organization
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating organization {OrganizationId}", organizationId);
            return StatusCode(500, new
            {
                success = false,
                error = "Failed to update organization",
                details = ex.Message
            });
        }
    }

    /// <summary>
    /// GET /api/organizations
    /// Lists all organizations (optional: for admin dashboard)
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ListOrganizations()
    {
        try
        {
            _logger.LogInformation("Listing all organizations");

            // List all containers ending with "-data"
            var allContainers = await _blobService.ListContainersAsync();
            var dataContainers = allContainers
                .Where(c => c.EndsWith("-data"))
                .ToList();

            var organizations = new List<OrganizationMetadata>();

            var options = new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            foreach (var container in dataContainers)
            {
                try
                {
                    var orgJson = await _blobService.DownloadAsStringAsync(container, "organization.json");
                    if (!string.IsNullOrEmpty(orgJson))
                    {
                        var org = System.Text.Json.JsonSerializer.Deserialize<OrganizationMetadata>(orgJson, options);
                        if (org != null)
                        {
                            organizations.Add(org);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to load organization from {Container}", container);
                }
            }

            _logger.LogInformation("Found {Count} organizations", organizations.Count);

            return Ok(new
            {
                success = true,
                count = organizations.Count,
                data = organizations
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing organizations");
            return StatusCode(500, new
            {
                success = false,
                error = "Failed to list organizations",
                details = ex.Message
            });
        }
    }
}
