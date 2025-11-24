namespace EGFlow.Shared.Models;

/// <summary>
/// Organization metadata stored in {org-id}-data/organization.json
/// </summary>
public class OrganizationMetadata
{
    // REQUIRED FIELDS
    public string OrganizationId { get; set; } = string.Empty; // Auto-generated GUID
    public string OrganizationName { get; set; } = string.Empty;
    
    // OPTIONAL FIELDS
    public string? OrganizationNumber { get; set; }
    public string Country { get; set; } = "SE";
    public string Status { get; set; } = "Active"; // Active, Inactive, Suspended
    public string? XmlFormat { get; set; }
    public string? XmlEncoding { get; set; } // UTF-8, ISO-8859-1, Windows-1252, etc.
    
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    
    // NESTED STRUCTURES
    public ContactInfo? ContactInfo { get; set; }
    public BrandingInfo? Branding { get; set; }
    public TemplateConfig? Templates { get; set; }
    public DispatchConfig? Dispatch { get; set; }
}

public class ContactInfo
{
    public string? SupportEmail { get; set; }
    public string? SupportPhone { get; set; }
    public string? PhoneHours { get; set; }
    public string? Website { get; set; }
    public PostalAddress? PostalAddress { get; set; }
}

public class PostalAddress
{
    public string? Street { get; set; }
    public string? ZipCode { get; set; }
    public string? City { get; set; }
}

public class BrandingInfo
{
    public string? Logo { get; set; } // Path to logo file in codebase
    public string? PrimaryColor { get; set; } // Hex color code
    public string? SecondaryColor { get; set; } // Hex color code
}

public class TemplateConfig
{
    public string? Invoice { get; set; } // null = use standard
    public string? Email { get; set; } // null = use standard
    public string? Letter { get; set; } // null = use standard
    public string? Sms { get; set; } // null = use standard
}

public class DispatchConfig
{
    public string DefaultMethod { get; set; } = "Email"; // Email, SMS, Letter
    public List<string> PriorityOrder { get; set; } = new() { "Email", "SMS", "Letter" };
    
    public EmailConfig? Email { get; set; }
    public SmsConfig? Sms { get; set; }
    public LetterConfig? Letter { get; set; }
}

public class EmailConfig
{
    public bool Enabled { get; set; } = true;
    public string? SenderAddress { get; set; }
    public string? SenderName { get; set; }
    public string? SubjectFormat { get; set; }
}

public class SmsConfig
{
    public bool Enabled { get; set; } = false;
    public string? SenderName { get; set; }
    public string? Provider { get; set; } // Twilio, etc.
    public ProviderCredentials? Credentials { get; set; }
}

public class LetterConfig
{
    public bool Enabled { get; set; } = false;
    public string? Provider { get; set; } // ExternalPrintService, etc.
}

public class ProviderCredentials
{
    public string? Username { get; set; }
    public string? Password { get; set; } // Should be encrypted
}


public class BillingInfo
{
    public string Address { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
}

/// <summary>
/// Request model for updating organization (only specific fields allowed)
/// </summary>
public class OrganizationUpdateRequest
{
    public string? OrganizationName { get; set; }
    public string? OrganizationNumber { get; set; }
    public string? Status { get; set; }
    public string? Country { get; set; }
    public ContactInfo? ContactInfo { get; set; }
    public BrandingInfo? Branding { get; set; }
    public TemplateConfig? Templates { get; set; }
    public DispatchConfig? Dispatch { get; set; }
    public string? XmlFormat { get; set; }
    public string? XmlEncoding { get; set; }
    
    // Fields that CANNOT be updated:
    // - OrganizationId (immutable - GUID)
    // - CreatedAt (immutable)
}

/// <summary>
/// Request model for creating organization (organizationId will be auto-generated)
/// </summary>
public class OrganizationCreateRequest
{
    // REQUIRED
    public string OrganizationName { get; set; } = string.Empty;
    
    // OPTIONAL
    public string? OrganizationNumber { get; set; }
    public string Country { get; set; } = "SE";
    public ContactInfo? ContactInfo { get; set; }
    public BrandingInfo? Branding { get; set; }
    public TemplateConfig? Templates { get; set; }
    public DispatchConfig? Dispatch { get; set; }
    public string? XmlFormat { get; set; }
}
