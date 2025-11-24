using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EGFlow.Delivery.Services;

/// <summary>
/// SMS delivery service using Twilio
/// To enable: Set DeliverySettings:SMS:UseMock = false in appsettings.json
/// </summary>
public interface ISmsDeliveryService
{
    Task<string> SendSmsAsync(string toPhone, string customerName, string invoiceNumber, string pdfUrl);
}

public class SmsDeliveryService : ISmsDeliveryService
{
    private readonly ILogger<SmsDeliveryService> _logger;
    private readonly IConfiguration _configuration;
    private readonly bool _useMock;
    private readonly string? _accountSid;
    private readonly string? _authToken;
    private readonly string? _fromPhone;

    public SmsDeliveryService(
        ILogger<SmsDeliveryService> logger,
        IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;

        // Read settings
        _useMock = _configuration.GetValue<bool>("DeliverySettings:SMS:UseMock", true);
        _accountSid = _configuration["DeliverySettings:SMS:TwilioAccountSid"];
        _authToken = _configuration["DeliverySettings:SMS:TwilioAuthToken"];
        _fromPhone = _configuration["DeliverySettings:SMS:TwilioFromPhone"];

        if (!_useMock && (string.IsNullOrEmpty(_accountSid) || string.IsNullOrEmpty(_authToken)))
        {
            _logger.LogWarning("Twilio credentials not configured. Falling back to mock mode.");
            _useMock = true;
        }
    }

    public async Task<string> SendSmsAsync(
        string toPhone, 
        string customerName, 
        string invoiceNumber, 
        string pdfUrl)
    {
        var trackingId = Guid.NewGuid().ToString("N")[..12].ToUpper();

        if (_useMock)
        {
            return await SendMockSmsAsync(toPhone, customerName, invoiceNumber, trackingId);
        }

        try
        {
            TwilioClient.Init(_accountSid, _authToken);

            var messageBody = $"Hi {customerName}, your invoice {invoiceNumber} from EGFlow is ready. " +
                              $"View it here: {pdfUrl} (Tracking: {trackingId})";

            var message = await MessageResource.CreateAsync(
                body: messageBody,
                from: new PhoneNumber(_fromPhone),
                to: new PhoneNumber(toPhone)
            );

            if (message.Status == MessageResource.StatusEnum.Sent || 
                message.Status == MessageResource.StatusEnum.Queued ||
                message.Status == MessageResource.StatusEnum.Delivered)
            {
                _logger.LogInformation("SMS sent via Twilio to {Phone} [Tracking: SMS-{TrackingId}, Twilio SID: {Sid}]", 
                    toPhone, trackingId, message.Sid);
                return $"SMS-{trackingId}";
            }
            else
            {
                _logger.LogError("Twilio SMS failed with status: {Status}", message.Status);
                throw new Exception($"Twilio SMS failed with status {message.Status}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending SMS via Twilio");
            throw;
        }
    }

    private async Task<string> SendMockSmsAsync(string toPhone, string customerName, string invoiceNumber, string trackingId)
    {
        _logger.LogInformation("[MOCK] Sending SMS to {Phone} ({Name}) - Invoice: {InvoiceNumber}", 
            toPhone, customerName, invoiceNumber);
        await Task.Delay(100); // Simulate sending
        _logger.LogInformation("[MOCK] SMS sent successfully [Tracking: SMS-{TrackingId}]", trackingId);
        return $"SMS-{trackingId}";
    }
}
