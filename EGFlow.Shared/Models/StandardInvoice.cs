namespace EGFlow.Shared.Models;

public class StandardInvoice
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public DateTime DueDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "SEK";

    public CustomerInfo Customer { get; set; } = new();
    public AddressInfo Address { get; set; } = new();
    public List<LineItem> LineItems { get; set; } = new();
    public InvoiceTotals Totals { get; set; } = new();
}

public class CustomerInfo
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string Email { get; set; } = string.Empty;
    public string SocialSecurityNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
}

public class AddressInfo
{
    public string Street { get; set; } = string.Empty;
    public string HouseNumber { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string Country { get; set; } = "Sweden";

    public string FullAddress => $"{Street} {HouseNumber}".Trim();
}

public class LineItem
{
    public string Description { get; set; } = string.Empty;
    public string Period { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
}

public class InvoiceTotals
{
    public decimal Subtotal { get; set; }
    public decimal Vat { get; set; }
    public decimal Total { get; set; }
}