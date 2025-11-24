using SendGrid;
using SendGrid.Helpers.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EGFlow.Delivery.Services;

/// <summary>
/// Email delivery service using SendGrid
/// To enable: Set DeliverySettings:Email:UseMock = false in appsettings.json
/// </summary>
public interface IEmailDeliveryService
{
    Task<string> SendEmailAsync(string toEmail, string toName, string subject, string pdfUrl, byte[]? pdfAttachment = null);
}

public class EmailDeliveryService : IEmailDeliveryService
{
    private readonly ILogger<EmailDeliveryService> _logger;
    private readonly IConfiguration _configuration;
    private readonly bool _useMock;
    private readonly string? _sendGridApiKey;
    private readonly string _fromEmail;
    private readonly string _fromName;

    public EmailDeliveryService(
        ILogger<EmailDeliveryService> logger,
        IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;

        // Read settings
        _useMock = _configuration.GetValue<bool>("DeliverySettings:Email:UseMock", true);
        _sendGridApiKey = _configuration["DeliverySettings:Email:SendGridApiKey"];
        _fromEmail = _configuration["DeliverySettings:Email:FromEmail"] ?? "noreply@egflow.com";
        _fromName = _configuration["DeliverySettings:Email:FromName"] ?? "EGFlow Invoices";

        if (!_useMock && string.IsNullOrEmpty(_sendGridApiKey))
        {
            _logger.LogWarning("SendGrid API key not configured. Falling back to mock mode.");
            _useMock = true;
        }
    }

    public async Task<string> SendEmailAsync(
        string toEmail, 
        string toName, 
        string subject, 
        string pdfUrl, 
        byte[]? pdfAttachment = null)
    {
        var trackingId = Guid.NewGuid().ToString("N")[..12].ToUpper();

        if (_useMock)
        {
            return await SendMockEmailAsync(toEmail, toName, subject, trackingId);
        }

        try
        {
            var client = new SendGridClient(_sendGridApiKey);
            var from = new EmailAddress(_fromEmail, _fromName);
            var to = new EmailAddress(toEmail, toName);

            var htmlContent = $@"
                <html>
                <body style='font-family: Arial, sans-serif;'>
                    <h2>Your Invoice from EGFlow</h2>
                    <p>Dear {toName},</p>
                    <p>Please find your invoice attached to this email.</p>
                    <p>If you have any questions, please contact our support team.</p>
                    <br/>
                    <p>Best regards,<br/>EGFlow Team</p>
                    <hr/>
                    <small style='color: #666;'>Tracking ID: {trackingId}</small>
                </body>
                </html>
            ";

            var msg = MailHelper.CreateSingleEmail(from, to, subject, "", htmlContent);

            // Attach PDF if provided
            if (pdfAttachment != null && pdfAttachment.Length > 0)
            {
                var base64Pdf = Convert.ToBase64String(pdfAttachment);
                msg.AddAttachment("invoice.pdf", base64Pdf, "application/pdf");
            }

            var response = await client.SendEmailAsync(msg);

            if (response.StatusCode == System.Net.HttpStatusCode.Accepted || 
                response.StatusCode == System.Net.HttpStatusCode.OK)
            {
                _logger.LogInformation("Email sent via SendGrid to {Email} [Tracking: EMAIL-{TrackingId}]", 
                    toEmail, trackingId);
                return $"EMAIL-{trackingId}";
            }
            else
            {
                var body = await response.Body.ReadAsStringAsync();
                _logger.LogError("SendGrid error: {StatusCode} - {Body}", response.StatusCode, body);
                throw new Exception($"SendGrid failed with status {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending email via SendGrid");
            throw;
        }
    }

    private async Task<string> SendMockEmailAsync(string toEmail, string toName, string subject, string trackingId)
    {
        _logger.LogInformation("[MOCK] Sending email to {Email} ({Name}) - {Subject}", 
            toEmail, toName, subject);
        await Task.Delay(100); // Simulate sending
        _logger.LogInformation("[MOCK] Email sent successfully [Tracking: EMAIL-{TrackingId}]", trackingId);
        return $"EMAIL-{trackingId}";
    }
}
