using System.Xml.Linq;
using System.Xml.XPath;
using EGFlow.Mapper.Models;
using EGFlow.Shared.Models;
using Microsoft.Extensions.Logging;

namespace EGFlow.Mapper.Services;

public interface IXmlTransformService
{
    Task<string> TransformToStandardXmlAsync(string originalXml, MappingConfiguration config);
}

public class XmlTransformService : IXmlTransformService
{
    private readonly ILogger<XmlTransformService> _logger;

    public XmlTransformService(ILogger<XmlTransformService> logger)
    {
        _logger = logger;
    }

    public async Task<string> TransformToStandardXmlAsync(string originalXml, MappingConfiguration config)
    {
        try
        {
            // Remove namespaces to make XPath simpler
            var cleanedXml = RemoveNamespaces(originalXml);
            _logger.LogInformation("Cleaned XML, removed namespaces");

            var originalDoc = XDocument.Parse(cleanedXml);
            var invoices = new List<StandardInvoice>();

            // Find all invoice nodes based on root path
            var invoiceNodes = originalDoc.XPathSelectElements(config.RootPath);

            _logger.LogInformation("Found {Count} invoice nodes using XPath: {XPath}",
                invoiceNodes.Count(), config.RootPath);

            foreach (var node in invoiceNodes)
            {
                var invoice = MapInvoice(node, config);
                invoices.Add(invoice);
            }

            // Generate standard XML
            var standardXml = GenerateStandardXml(invoices, config.CustomerId);

            _logger.LogInformation("Transformed {Count} invoices for {CustomerId}",
                invoices.Count, config.CustomerId);

            return await Task.FromResult(standardXml);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error transforming XML for {CustomerId}", config.CustomerId);
            throw;
        }
    }

    private string RemoveNamespaces(string xml)
    {
        var doc = XDocument.Parse(xml);

        // Remove all xmlns attributes and use local names only
        foreach (var element in doc.Descendants())
        {
            element.Name = element.Name.LocalName;
            element.ReplaceAttributes(element.Attributes()
                .Where(a => !a.IsNamespaceDeclaration));
        }

        return doc.ToString();
    }

    private StandardInvoice MapInvoice(XElement node, MappingConfiguration config)
    {
        var invoice = new StandardInvoice
        {
            InvoiceNumber = GetElementValue(node, config.Mappings.InvoiceNumber),
            InvoiceDate = GetDateValue(node, config.Mappings.InvoiceDate),
            DueDate = GetDateValue(node, config.Mappings.DueDate),
            TotalAmount = GetDecimalValue(node, config.Mappings.TotalAmount),
            Currency = GetElementValue(node, config.Mappings.Currency) ?? "SEK",

            Customer = new CustomerInfo
            {
                FirstName = GetElementValue(node, config.Mappings.Customer.FirstName),
                LastName = GetElementValue(node, config.Mappings.Customer.LastName),
                Email = GetElementValue(node, config.Mappings.Customer.Email),
                SocialSecurityNumber = GetElementValue(node, config.Mappings.Customer.SocialSecurityNumber),
                Phone = GetElementValue(node, config.Mappings.Customer.Phone)
            },

            Address = new AddressInfo
            {
                Street = GetElementValue(node, config.Mappings.Address.Street),
                HouseNumber = GetElementValue(node, config.Mappings.Address.HouseNumber),
                City = GetElementValue(node, config.Mappings.Address.City),
                PostalCode = GetElementValue(node, config.Mappings.Address.PostalCode),
                Country = GetElementValue(node, config.Mappings.Address.Country) ?? "Sweden"
            },

            Totals = new InvoiceTotals
            {
                Subtotal = GetDecimalValue(node, config.Mappings.Totals.Subtotal),
                Vat = GetDecimalValue(node, config.Mappings.Totals.Vat),
                Total = GetDecimalValue(node, config.Mappings.Totals.Total)
            }
        };

        // Map line items
        if (!string.IsNullOrEmpty(config.Mappings.LineItems.Path))
        {
            var lineItemNodes = node.XPathSelectElements(config.Mappings.LineItems.Path);

            foreach (var itemNode in lineItemNodes)
            {
                invoice.LineItems.Add(new LineItem
                {
                    Description = GetElementValue(itemNode, config.Mappings.LineItems.Description),
                    Period = GetElementValue(itemNode, config.Mappings.LineItems.Period),
                    Quantity = GetDecimalValue(itemNode, config.Mappings.LineItems.Quantity),
                    UnitPrice = GetDecimalValue(itemNode, config.Mappings.LineItems.UnitPrice),
                    Amount = GetDecimalValue(itemNode, config.Mappings.LineItems.Amount)
                });
            }
        }

        return invoice;
    }

    private string GetElementValue(XElement node, string path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;

        try
        {
            var element = node.XPathSelectElement(path);
            return element?.Value ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private DateTime GetDateValue(XElement node, string path)
    {
        var value = GetElementValue(node, path);
        return DateTime.TryParse(value, out var date) ? date : DateTime.MinValue;
    }

    private decimal GetDecimalValue(XElement node, string path)
    {
        var value = GetElementValue(node, path);
        value = value.Replace(",", ".");
        return decimal.TryParse(value, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : 0m;
    }

    private string GenerateStandardXml(List<StandardInvoice> invoices, string customerId)
    {
        var doc = new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            new XElement("EGFlowBatch",
                new XElement("BatchMetadata",
                    new XElement("BatchId", Guid.NewGuid().ToString()),
                    new XElement("CustomerId", customerId),
                    new XElement("ProcessedAt", DateTime.UtcNow.ToString("O")),
                    new XElement("TotalInvoices", invoices.Count)
                ),
                new XElement("Invoices",
                    invoices.Select(inv => new XElement("Invoice",
                        new XElement("InvoiceNumber", inv.InvoiceNumber),
                        new XElement("InvoiceDate", inv.InvoiceDate.ToString("yyyy-MM-dd")),
                        new XElement("DueDate", inv.DueDate.ToString("yyyy-MM-dd")),
                        new XElement("TotalAmount", inv.TotalAmount),
                        new XElement("Currency", inv.Currency),
                        new XElement("Customer",
                            new XElement("FirstName", inv.Customer.FirstName),
                            new XElement("LastName", inv.Customer.LastName),
                            new XElement("Email", inv.Customer.Email),
                            new XElement("SocialSecurityNumber", inv.Customer.SocialSecurityNumber),
                            new XElement("Phone", inv.Customer.Phone)
                        ),
                        new XElement("Address",
                            new XElement("Street", inv.Address.Street),
                            new XElement("HouseNumber", inv.Address.HouseNumber),
                            new XElement("City", inv.Address.City),
                            new XElement("PostalCode", inv.Address.PostalCode),
                            new XElement("Country", inv.Address.Country)
                        ),
                        new XElement("LineItems",
                            inv.LineItems.Select(item => new XElement("LineItem",
                                new XElement("Description", item.Description),
                                new XElement("Period", item.Period),
                                new XElement("Quantity", item.Quantity),
                                new XElement("UnitPrice", item.UnitPrice),
                                new XElement("Amount", item.Amount)
                            ))
                        ),
                        new XElement("Totals",
                            new XElement("Subtotal", inv.Totals.Subtotal),
                            new XElement("Vat", inv.Totals.Vat),
                            new XElement("Total", inv.Totals.Total)
                        )
                    ))
                )
            )
        );

        return doc.ToString();
    }
}