using EGFlow.API.Models;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace EGFlow.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Tags("Batches")]
public class BatchesController : ControllerBase
{
    private readonly IBlobStorageService _blobService;
    private readonly IQueueService _queueService;
    private readonly IBatchMetadataService _metadataService;
    private readonly ILogger<BatchesController> _logger;

    public BatchesController(
        IBlobStorageService blobService,
        IQueueService queueService,
        IBatchMetadataService metadataService,
        ILogger<BatchesController> logger)
    {
        _blobService = blobService;
        _queueService = queueService;
        _metadataService = metadataService;
        _logger = logger;
    }

    /// <summary>
    /// Upload an XML file containing a batch of invoices for processing
    /// </summary>
    /// <param name="request">Upload request containing organization ID and XML file</param>
    /// <returns>Batch information with tracking ID</returns>
    [HttpPost("upload")]
    [SwaggerOperation(Summary = "Upload XML batch file", Description = "Upload an XML file containing invoice data for processing")]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(typeof(object), 400)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadBatch([FromForm] UploadBatchRequest request)
    {
        try
        {
            // Validate organization ID
            if (string.IsNullOrEmpty(request.OrganizationId))
            {
                return BadRequest(new { error = "X-Customer-Id header is required" });
            }

            // Validate file
            if (request.File == null || request.File.Length == 0)
            {
                return BadRequest(new { error = "XML file is required" });
            }

            // Validate file extension
            var fileExtension = Path.GetExtension(request.File.FileName).ToLowerInvariant();
            if (fileExtension != ".xml")
            {
                return BadRequest(new { error = "Only XML files are allowed" });
            }

            // Validate file size (e.g., max 10MB)
            const long maxFileSize = 10 * 1024 * 1024; // 10MB
            if (request.File.Length > maxFileSize)
            {
                return BadRequest(new { error = $"File size exceeds maximum allowed size of {maxFileSize / 1024 / 1024}MB" });
            }

            _logger.LogInformation("Uploading file {FileName} ({Size} bytes) for organization {OrganizationId}",
                request.File.FileName, request.File.Length, request.OrganizationId);

            // Read XML content from uploaded file
            string xmlContent;
            using (var stream = request.File.OpenReadStream())
            using (var reader = new StreamReader(stream))
            {
                xmlContent = await reader.ReadToEndAsync();
            }

            if (string.IsNullOrEmpty(xmlContent))
            {
                return BadRequest(new { error = "XML file is empty" });
            }

            // Basic XML validation
            try
            {
                System.Xml.Linq.XDocument.Parse(xmlContent);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = "Invalid XML format", details = ex.Message });
            }

            var batchId = Guid.NewGuid().ToString();
            var year = DateTime.UtcNow.Year;

            _logger.LogInformation("Processing batch {BatchId} for organization {OrganizationId} (year: {Year})",
                batchId, request.OrganizationId, year);

            // Store original XML in blob
            // Container: {organizationId}-batches-{year}
            // Path: incoming/{batchId}-original.xml
            var batchesContainer = ContainerHelper.GetBatchesContainer(request.OrganizationId, year);
            var xmlPath = ContainerHelper.Paths.OriginalXml(batchId);
            
            await _blobService.UploadAsync(
                batchesContainer,
                xmlPath,
                xmlContent);

            _logger.LogInformation("Original XML saved to {Container}/{Path}", batchesContainer, xmlPath);

            // Create batch metadata in metadata container
            await _metadataService.CreateAsync(
                batchId, 
                request.OrganizationId, 
                request.File.FileName, 
                xmlPath, 
                year);

            _logger.LogInformation("Batch metadata created in {OrgId}-metadata-{Year}", request.OrganizationId, year);

            // Queue for processing
            await _queueService.SendMessageAsync(QueueNames.MapperQueue, new MapperQueueMessage
            {
                BatchId = batchId,
                CustomerId = request.OrganizationId,
                OriginalXmlPath = xmlPath,
                Year = year
            });

            _logger.LogInformation("Batch {BatchId} uploaded and queued for processing", batchId);

            return Ok(new
            {
                batchId,
                organizationId = request.OrganizationId,
                fileName = request.File.FileName,
                fileSize = request.File.Length,
                status = "Uploaded",
                uploadedAt = DateTime.UtcNow,
                message = "Batch uploaded successfully and queued for processing"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading batch");
            return Problem("Error uploading batch: " + ex.Message);
        }
    }

    /// <summary>
    /// Get the status of a batch by its ID
    /// </summary>
    /// <param name="batchId">The batch ID to check</param>
    /// <returns>Batch status information</returns>
    [HttpGet("{batchId}")]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(typeof(object), 404)]
    public async Task<IActionResult> GetBatchStatus(string batchId, [FromQuery] string? organizationId = null)
    {
        try
        {
            // Batch metadata is now in {orgId}-metadata-{year}/batches/active/{batchId}.json
            // For now, we'll need organizationId and year to find it
            if (string.IsNullOrEmpty(organizationId))
            {
                return BadRequest(new { error = "organizationId query parameter required" });
            }

            var year = DateTime.UtcNow.Year;
            var metadataContainer = ContainerHelper.GetMetadataContainer(organizationId, year);
            var metadataPath = ContainerHelper.Paths.ActiveBatchMetadata(batchId);
            
            var exists = await _blobService.ExistsAsync(
                metadataContainer,
                metadataPath);

            if (!exists)
            {
                return NotFound(new { error = "Batch not found" });
            }

            return Ok(new
            {
                batchId,
                status = "Processing",
                message = "Batch status endpoint - to be implemented"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting batch status");
            return Problem("Error getting batch status: " + ex.Message);
        }
    }
}