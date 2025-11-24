using System.Xml.Linq;
using EGFlow.Shared.Models;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace EGFlow.Parser.Services;

public interface IXmlParserService
{
    Task<List<StandardInvoice>> ParseStandardXmlAsync(string standardXml);
}

public class XmlParserService : IXmlParserService
{
    private readonly ILogger<XmlParserService> _logger;

    public XmlParserService(ILogger<XmlParserService> logger)
    {
        _logger = logger;
    }

    public async Task<List<StandardInvoice>> ParseStandardXmlAsync(string standardXml)
    {
        try
        {
            var doc = XDocument.Parse(standardXml);
            var invoices = new List<StandardInvoice>();

            var invoiceElements = doc.Descendants("Invoice");

            foreach (var invoiceEl in invoiceElements)
            {
                var invoice = new StandardInvoice
                {
                    InvoiceNumber = invoiceEl.Element("InvoiceNumber")?.Value ?? "",
                    InvoiceDate = DateTime.Parse(invoiceEl.Element("InvoiceDate")?.Value ?? DateTime.Now.ToString()),
                    DueDate = DateTime.Parse(invoiceEl.Element("DueDate")?.Value ?? DateTime.Now.ToString()),
                    TotalAmount = decimal.Parse(invoiceEl.Element("TotalAmount")?.Value ?? "0"),
                    Currency = invoiceEl.Element("Currency")?.Value ?? "SEK",

                    Customer = new CustomerInfo
                    {
                        FirstName = invoiceEl.Element("Customer")?.Element("FirstName")?.Value ?? "",
                        LastName = invoiceEl.Element("Customer")?.Element("LastName")?.Value ?? "",
                        Email = invoiceEl.Element("Customer")?.Element("Email")?.Value ?? "",
                        SocialSecurityNumber = invoiceEl.Element("Customer")?.Element("SocialSecurityNumber")?.Value ?? "",
                        Phone = invoiceEl.Element("Customer")?.Element("Phone")?.Value ?? ""
                    },

                    Address = new AddressInfo
                    {
                        Street = invoiceEl.Element("Address")?.Element("Street")?.Value ?? "",
                        HouseNumber = invoiceEl.Element("Address")?.Element("HouseNumber")?.Value ?? "",
                        City = invoiceEl.Element("Address")?.Element("City")?.Value ?? "",
                        PostalCode = invoiceEl.Element("Address")?.Element("PostalCode")?.Value ?? "",
                        Country = invoiceEl.Element("Address")?.Element("Country")?.Value ?? "Sweden"
                    },

                    Totals = new InvoiceTotals
                    {
                        Subtotal = decimal.Parse(invoiceEl.Element("Totals")?.Element("Subtotal")?.Value ?? "0"),
                        Vat = decimal.Parse(invoiceEl.Element("Totals")?.Element("Vat")?.Value ?? "0"),
                        Total = decimal.Parse(invoiceEl.Element("Totals")?.Element("Total")?.Value ?? "0")
                    }
                };

                // Parse line items
                var lineItemsEl = invoiceEl.Element("LineItems");
                if (lineItemsEl != null)
                {
                    foreach (var lineEl in lineItemsEl.Elements("LineItem"))
                    {
                        invoice.LineItems.Add(new LineItem
                        {
                            Description = lineEl.Element("Description")?.Value ?? "",
                            Period = lineEl.Element("Period")?.Value ?? "",
                            Quantity = decimal.Parse(lineEl.Element("Quantity")?.Value ?? "0"),
                            UnitPrice = decimal.Parse(lineEl.Element("UnitPrice")?.Value ?? "0"),
                            Amount = decimal.Parse(lineEl.Element("Amount")?.Value ?? "0")
                        });
                    }
                }

                invoices.Add(invoice);
            }

            _logger.LogInformation("Parsed {Count} invoices from standard XML", invoices.Count);
            return await Task.FromResult(invoices);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error parsing standard XML");
            throw;
        }
    }
}