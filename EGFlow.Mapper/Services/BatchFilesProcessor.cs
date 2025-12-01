using System.Text.Json;
using System.Xml.Linq;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;

namespace EGFlow.Mapper.Services;

/// <summary>
/// NEW ARCHITECTURE: Processes batch XML files
/// Reads XML from blob, splits into individual JSON items, stores items in blob, queues for processing
/// </summary>
public interface IBatchFilesProcessor
{
    Task ProcessBatchFileAsync(BatchFileMessage message, CancellationToken cancellationToken);
}

public class BatchFilesProcessor : IBatchFilesProcessor
{
    private readonly ILogger<BatchFilesProcessor> _logger;
    private readonly IBlobStorageService _blobService;
    private readonly IQueueService _queueService;
    
    public BatchFilesProcessor(
        ILogger<BatchFilesProcessor> logger,
        IBlobStorageService blobService,
        IQueueService queueService)
    {
        _logger = logger;
        _blobService = blobService;
        _queueService = queueService;
    }
    
    public async Task ProcessBatchFileAsync(BatchFileMessage message, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing batch file {BatchId} for org {OrgId}", message.BatchId, message.OrgId);
        
        try
        {
            // 1. Download XML from blob
            // XmlBlobPath format: "{container}/{path}" or just "{container}/{path}"
            // Parse the container and blob path from XmlBlobPath
            var pathParts = message.XmlBlobPath.Split('/', 2);
            string containerName;
            string blobPath;
            
            if (pathParts.Length == 2)
            {
                // XmlBlobPath is "{container}/{path}"
                containerName = pathParts[0];
                blobPath = pathParts[1];
            }
            else
            {
                // Fallback: construct from helper (for new architecture)
                containerName = ContainerHelper.GetBatchesContainer(message.OrgId, message.Year);
                blobPath = ContainerHelper.Paths.OriginalXml(message.BatchId);
            }
            
            _logger.LogInformation("Downloading XML from container={Container}, path={Path}", containerName, blobPath);
            var xmlContent = await _blobService.DownloadAsStringAsync(containerName, blobPath);
            
            // 2. Parse XML and extract documents
            _logger.LogInformation("Parsing XML batch (length: {Length} chars)", xmlContent.Length);
            var xdoc = XDocument.Parse(xmlContent);
            
            // Find all documents in the batch
            // Support multiple XML structures
            var documentElements = new List<XElement>();
            
            // Zynergy format: <Batch><Invoice>
            documentElements.AddRange(xdoc.Descendants("Invoice"));
            
            // Gasell format: <customers><customer>
            documentElements.AddRange(xdoc.Descendants("customer"));
            
            // Xellent UBL format: Root is the invoice itself
            if (!documentElements.Any() && xdoc.Root != null && 
                (xdoc.Root.Name.LocalName == "Invoice" || xdoc.Root.Name.LocalName.Contains("Invoice")))
            {
                documentElements.Add(xdoc.Root);
            }
            
            // Generic fallback
            if (!documentElements.Any())
            {
                documentElements.AddRange(xdoc.Descendants("Document"));
                documentElements.AddRange(xdoc.Descendants("document"));
            }
            
            if (!documentElements.Any())
            {
                _logger.LogWarning("No documents found in batch {BatchId}", message.BatchId);
                return;
            }
            
            _logger.LogInformation("Found {Count} documents in batch {BatchId}", documentElements.Count, message.BatchId);
            
            var documentsContainer = ContainerHelper.GetDocumentsContainer(message.OrgId, message.Year);
            
            // 3. Process each document
            int processedCount = 0;
            foreach (var docElement in documentElements)
            {
                var itemId = Guid.NewGuid().ToString();
                
                try
                {
                    // Extract top-level fields that EG Flow needs to understand
                    var invoiceItem = ExtractInvoiceItem(docElement, message.OrgId, message.BatchId, itemId);
                    
                    // Serialize to JSON (use JsonPropertyName attributes, no naming policy override)
                    var jsonContent = JsonSerializer.Serialize(invoiceItem, new JsonSerializerOptions 
                    { 
                        WriteIndented = true
                        // No PropertyNamingPolicy - use JsonPropertyName attributes from model
                    });
                    
                    // Store JSON in blob: {orgId}-documents-{year}/batch-items/{batchId}/jsons/{itemId}.json
                    var jsonPath = $"batch-items/{message.BatchId}/jsons/{itemId}.json";
                    await _blobService.UploadAsync(documentsContainer, jsonPath, jsonContent);
                    
                    _logger.LogInformation("Stored item {ItemId} JSON at {Path}", itemId, jsonPath);
                    
                    // Queue for processing
                    await _queueService.SendMessageAsync(QueueNames.BatchFileItemsQueue, new BatchFileItemMessage
                    {
                        BatchId = message.BatchId,
                        ItemId = itemId,
                        OrgId = message.OrgId,
                        JsonBlobPath = $"{documentsContainer}/{jsonPath}",
                        Year = message.Year
                    });
                    
                    processedCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing document item {ItemId} in batch {BatchId}", itemId, message.BatchId);
                    // Continue processing other items
                }
            }
            
            _logger.LogInformation("Successfully processed {Count}/{Total} items from batch {BatchId}", 
                processedCount, documentElements.Count, message.BatchId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing batch file {BatchId}", message.BatchId);
            
            // Check retry count
            message.AttemptCount++;
            message.LastAttemptAt = DateTime.UtcNow;
            message.LastError = ex.Message;
            
            if (message.AttemptCount >= QueueNames.MaxRetryAttempts)
            {
                _logger.LogError("Max retries exceeded for batch {BatchId}, moving to poison queue", message.BatchId);
                await _queueService.SendMessageAsync(QueueNames.BatchFilesPoisonQueue, message);
            }
            else
            {
                var retryDelay = QueueNames.RetryDelays[message.AttemptCount - 1];
                _logger.LogWarning("Retry {Attempt}/{Max} for batch {BatchId} after {Delay}", 
                    message.AttemptCount, QueueNames.MaxRetryAttempts, message.BatchId, retryDelay);
                
                // Re-queue with delay (using visibility timeout if supported, or manual delay)
                await Task.Delay(retryDelay, cancellationToken);
                await _queueService.SendMessageAsync(QueueNames.BatchFilesQueue, message);
            }
            
            throw;
        }
    }
    
    private InvoiceItem ExtractInvoiceItem(XElement docElement, string orgId, string batchId, string itemId)
    {
        // Extract fields that EG Flow understands
        var invoiceItem = new InvoiceItem
        {
            OrgId = orgId,
            BatchId = batchId,
            ItemId = itemId
        };
        
        // Determine XML format and extract accordingly
        var rootName = docElement.Name.LocalName.ToLower();
        
        if (rootName == "customer")
        {
            // GASELL FORMAT
            invoiceItem = ExtractGasellFormat(docElement, orgId, batchId, itemId);
        }
        else if (rootName == "invoice" && docElement.Element("InvoiceData") != null)
        {
            // ZYNERGY FORMAT
            invoiceItem = ExtractZynergyFormat(docElement, orgId, batchId, itemId);
        }
        else if (docElement.Name.NamespaceName.Contains("ubl") || docElement.Element("BuyerParty") != null)
        {
            // XELLENT UBL FORMAT
            invoiceItem = ExtractXellentFormat(docElement, orgId, batchId, itemId);
        }
        else
        {
            // GENERIC FORMAT
            invoiceItem = ExtractGenericFormat(docElement, orgId, batchId, itemId);
        }
        
        // Put the ENTIRE document XML into the data field (for template rendering)
        var docJson = XmlToJsonElement(docElement);
        invoiceItem.Data = docJson;
        
        return invoiceItem;
    }
    
    private InvoiceItem ExtractGasellFormat(XElement docElement, string orgId, string batchId, string itemId)
    {
        var item = new InvoiceItem
        {
            OrgId = orgId,
            BatchId = batchId,
            ItemId = itemId,
            OrgName = GetElementValue(docElement, "organization_name") ?? orgId
        };
        
        // Email
        item.RecipientEmail = GetElementValue(docElement, "email");
        
        // Phone
        var phones = GetElementValue(docElement, "phone_numbers")?.Split(',').FirstOrDefault()?.Trim();
        item.RecipientPhone = phones ?? GetElementValue(docElement, "cell_phone") ?? GetElementValue(docElement, "day_phone");
        
        // Name
        var firstName = GetElementValue(docElement, "first_name");
        var lastName = GetElementValue(docElement, "last_name");
        item.RecipientName = $"{firstName} {lastName}".Trim();
        
        // Try to find invoice info in site/contract
        var site = docElement.Element("site");
        var contract = site?.Element("contract");
        
        // Invoice number - use customer_id or generate
        item.InvoiceNumber = GetElementValue(docElement, "customer_id") ?? itemId;
        
        // Dates
        var dueDateStr = GetElementValue(contract, "first_valid_termination_date_incl_notice_to_quit_period");
        if (DateTime.TryParse(dueDateStr, out var dueDate))
            item.DueDate = dueDate;
        
        var startDateStr = GetElementValue(contract, "start_date");
        if (DateTime.TryParse(startDateStr, out var startDate))
            item.IssueDate = startDate;
        
        // Amount - calculate from consumption and price
        var consumptionStr = GetElementValue(site, "consumption_as_int");
        var priceStr = GetElementValue(contract, "current_total_price");
        
        if (decimal.TryParse(consumptionStr, out var consumption) && 
            decimal.TryParse(priceStr, out var price))
        {
            item.InvoiceAmount = (consumption * price) / 100; // Estimated monthly amount
        }
        
        item.InvoiceCurrency = "SEK";
        item.Template = "gasell-invoice-template.html";
        item.PreferredDistribution = string.IsNullOrWhiteSpace(item.RecipientEmail) 
            ? DistributionChannels.Postal 
            : DistributionChannels.Email;
        
        return item;
    }
    
    private InvoiceItem ExtractZynergyFormat(XElement docElement, string orgId, string batchId, string itemId)
    {
        var invoiceData = docElement.Element("InvoiceData");
        var customer = docElement.Element("Customer");
        var address = docElement.Element("InvoiceAddress");
        
        var item = new InvoiceItem
        {
            OrgId = orgId,
            BatchId = batchId,
            ItemId = itemId,
            OrgName = "Zynergy"
        };
        
        // Invoice details
        item.InvoiceNumber = GetElementValue(invoiceData, "InvoiceNumber");
        
        var amountStr = GetElementValue(invoiceData, "InvoiceAmount");
        if (decimal.TryParse(amountStr, out var amount))
            item.InvoiceAmount = amount;
        
        item.InvoiceCurrency = GetElementValue(invoiceData, "Currency") ?? "SEK";
        
        // Dates
        var dueDateStr = GetElementValue(invoiceData, "DueDate");
        if (DateTime.TryParse(dueDateStr, out var dueDate))
            item.DueDate = dueDate;
        
        var issueDateStr = GetElementValue(invoiceData, "InvoiceDate");
        if (DateTime.TryParse(issueDateStr, out var issueDate))
            item.IssueDate = issueDate;
        
        // Customer info
        var firstName = GetElementValue(customer, "FirstName");
        var lastName = GetElementValue(customer, "LastName");
        item.RecipientName = $"{firstName} {lastName}".Trim();
        item.RecipientEmail = GetElementValue(customer, "EmailAddress");
        item.RecipientPhone = GetElementValue(customer, "PhoneNumber");
        
        item.Template = "zynergy-invoice-template.html";
        item.PreferredDistribution = string.IsNullOrWhiteSpace(item.RecipientEmail) 
            ? DistributionChannels.Postal 
            : DistributionChannels.Email;
        
        return item;
    }
    
    private InvoiceItem ExtractXellentFormat(XElement docElement, string orgId, string batchId, string itemId)
    {
        // Handle namespace
        XNamespace ns = docElement.GetDefaultNamespace();
        XNamespace comNs = docElement.GetNamespaceOfPrefix("com") ?? ns;
        XNamespace mainNs = docElement.GetNamespaceOfPrefix("main") ?? ns;
        
        var item = new InvoiceItem
        {
            OrgId = orgId,
            BatchId = batchId,
            ItemId = itemId,
            OrgName = "Xellent Energy"
        };
        
        // Invoice details
        item.InvoiceNumber = GetElementValue(docElement, comNs + "ID");
        
        var issueDateStr = GetElementValue(docElement, comNs + "IssueDate");
        if (DateTime.TryParse(issueDateStr, out var issueDate))
            item.IssueDate = issueDate;
        
        // Currency
        item.InvoiceCurrency = GetElementValue(docElement, mainNs + "InvoiceCurrencyCode") ?? "SEK";
        
        // Amount from LegalTotals
        var legalTotals = docElement.Element(comNs + "LegalTotals");
        var amountStr = GetElementValue(legalTotals, comNs + "ToBePaidTotalAmount");
        if (decimal.TryParse(amountStr, out var amount))
            item.InvoiceAmount = amount;
        
        // Customer info from BuyerParty
        var buyerParty = docElement.Element(comNs + "BuyerParty");
        var partyName = buyerParty?.Element(comNs + "PartyName");
        item.RecipientName = GetElementValue(partyName, comNs + "AdditionalName") 
            ?? GetElementValue(partyName, comNs + "Name");
        
        var contactInfo = buyerParty?.Element(comNs + "ContactInformation");
        item.RecipientEmail = contactInfo?.Attribute("E-Mail")?.Value;
        item.RecipientPhone = contactInfo?.Attribute("sms")?.Value;
        
        // Due date from payment terms
        var paymentTerms = docElement.Element(comNs + "PaymentTerms");
        var rateAmount = GetElementValue(paymentTerms, comNs + "RateAmount");
        if (item.IssueDate.HasValue && decimal.TryParse(rateAmount, out var days))
        {
            item.DueDate = item.IssueDate.Value.AddDays((double)days);
        }
        
        item.Template = "xellent-ubl-template.html";
        item.PreferredDistribution = string.IsNullOrWhiteSpace(item.RecipientEmail) 
            ? DistributionChannels.Postal 
            : DistributionChannels.Email;
        
        return item;
    }
    
    private InvoiceItem ExtractGenericFormat(XElement docElement, string orgId, string batchId, string itemId)
    {
        // Generic extraction for unknown formats
        var item = new InvoiceItem
        {
            OrgId = orgId,
            BatchId = batchId,
            ItemId = itemId,
            OrgName = GetElementValue(docElement, "SupplierName", "Supplier", "CompanyName", "OrganizationName") ?? orgId
        };
        
        // Template selection (could be based on document type, customer type, etc.)
        var documentType = GetElementValue(docElement, "DocumentType", "Type", "InvoiceType");
        item.Template = DetermineTemplate(documentType);
        
        // Invoice details
        item.InvoiceNumber = GetElementValue(docElement, "InvoiceNumber", "DocumentNumber", "Number", "ID");
        
        var amountStr = GetElementValue(docElement, "TotalAmount", "Amount", "Total", "GrandTotal", "InvoiceAmount");
        if (decimal.TryParse(amountStr, out var amount))
        {
            item.InvoiceAmount = amount;
        }
        
        item.InvoiceCurrency = GetElementValue(docElement, "Currency", "CurrencyCode") ?? "USD";
        
        // Dates
        var dueDateStr = GetElementValue(docElement, "DueDate", "PaymentDueDate");
        if (DateTime.TryParse(dueDateStr, out var dueDate))
        {
            item.DueDate = dueDate;
        }
        
        var issueDateStr = GetElementValue(docElement, "IssueDate", "InvoiceDate", "Date");
        if (DateTime.TryParse(issueDateStr, out var issueDate))
        {
            item.IssueDate = issueDate;
        }
        
        // Recipient information
        item.RecipientName = GetElementValue(docElement, "CustomerName", "BuyerName", "RecipientName");
        item.RecipientEmail = GetElementValue(docElement, "CustomerEmail", "Email", "BuyerEmail");
        item.RecipientPhone = GetElementValue(docElement, "CustomerPhone", "Phone", "BuyerPhone");
        
        // Distribution preference
        var distributionPref = GetElementValue(docElement, "PreferredDistribution", "Distribution", "DeliveryMethod");
        item.PreferredDistribution = distributionPref?.ToLower() ?? DistributionChannels.Email;
        
        return item;
    }
    
    private string? GetElementValue(XElement? parent, params string[] possibleNames)
    {
        if (parent == null) return null;
        
        foreach (var name in possibleNames)
        {
            var element = parent.Descendants(name).FirstOrDefault() 
                ?? parent.Descendants(name.ToLower()).FirstOrDefault();
            
            if (element != null && !string.IsNullOrWhiteSpace(element.Value))
            {
                return element.Value.Trim();
            }
        }
        return null;
    }
    
    private string? GetElementValue(XElement? parent, XName elementName)
    {
        if (parent == null) return null;
        
        var element = parent.Descendants(elementName).FirstOrDefault();
        if (element != null && !string.IsNullOrWhiteSpace(element.Value))
        {
            return element.Value.Trim();
        }
        return null;
    }
    
    private string DetermineTemplate(string? documentType)
    {
        // Default template selection logic
        // Can be enhanced based on organization config, document type, etc.
        return documentType?.ToLower() switch
        {
            "invoice" => "invoice-template.html",
            "receipt" => "receipt-template.html",
            "statement" => "statement-template.html",
            _ => "invoice-template.html" // default
        };
    }
    
    private JsonElement XmlToJsonElement(XElement element)
    {
        // Convert XML element to JSON for template rendering
        // This creates a flexible JSON structure that Handlebars can use
        
        var dict = new Dictionary<string, object>();
        
        // Add element value if it's a text node
        if (!element.HasElements && !string.IsNullOrWhiteSpace(element.Value))
        {
            return JsonDocument.Parse($"\"{element.Value}\"").RootElement;
        }
        
        // Add attributes
        foreach (var attr in element.Attributes())
        {
            dict[attr.Name.LocalName] = attr.Value;
        }
        
        // Add child elements
        var elementGroups = element.Elements().GroupBy(e => e.Name.LocalName);
        foreach (var group in elementGroups)
        {
            var items = group.ToList();
            if (items.Count == 1)
            {
                // Single element - store as object
                dict[group.Key] = XmlToJsonElement(items[0]);
            }
            else
            {
                // Multiple elements with same name - store as array
                dict[group.Key] = items.Select(XmlToJsonElement).ToArray();
            }
        }
        
        // If element has both value and children, add value as special field
        if (element.HasElements && !string.IsNullOrWhiteSpace(element.Value))
        {
            var textValue = string.Join("", element.Nodes()
                .Where(n => n.NodeType == System.Xml.XmlNodeType.Text)
                .Select(n => ((System.Xml.Linq.XText)n).Value.Trim())
                .Where(t => !string.IsNullOrWhiteSpace(t)));
            
            if (!string.IsNullOrWhiteSpace(textValue))
            {
                dict["_value"] = textValue;
            }
        }
        
        var json = JsonSerializer.Serialize(dict);
        return JsonDocument.Parse(json).RootElement;
    }
}
