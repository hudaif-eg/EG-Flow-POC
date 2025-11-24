namespace EGFlow.Mapper.Models;

public class MappingConfiguration
{
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string RootPath { get; set; } = string.Empty;
    public MappingFields Mappings { get; set; } = new();
}

public class MappingFields
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceDate { get; set; } = string.Empty;
    public string DueDate { get; set; } = string.Empty;
    public string TotalAmount { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;

    public CustomerMapping Customer { get; set; } = new();
    public AddressMapping Address { get; set; } = new();
    public LineItemMapping LineItems { get; set; } = new();
    public TotalsMapping Totals { get; set; } = new();
}

public class CustomerMapping
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SocialSecurityNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
}

public class AddressMapping
{
    public string Street { get; set; } = string.Empty;
    public string HouseNumber { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
}

public class LineItemMapping
{
    public string Path { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Period { get; set; } = string.Empty;
    public string Quantity { get; set; } = string.Empty;
    public string UnitPrice { get; set; } = string.Empty;
    public string Amount { get; set; } = string.Empty;
}

public class TotalsMapping
{
    public string Subtotal { get; set; } = string.Empty;
    public string Vat { get; set; } = string.Empty;
    public string Total { get; set; } = string.Empty;
}