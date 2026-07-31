using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.Email;

public class SmtpEmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly IEmailTemplateService _templateService;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(
        IOptions<EmailSettings> settings,
        IEmailTemplateService templateService,
        ILogger<SmtpEmailService> logger)
    {
        _settings = settings.Value;
        _templateService = templateService;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        using var client = new SmtpClient(_settings.SmtpHost, _settings.SmtpPort)
        {
            Credentials = new NetworkCredential(_settings.SmtpUsername, _settings.SmtpPassword),
            EnableSsl = _settings.UseSsl
        };

        var mail = new MailMessage
        {
            From = new MailAddress(message.FromEmail ?? _settings.FromEmail, message.FromName ?? _settings.FromName),
            Subject = message.Subject,
            Body = message.Body,
            IsBodyHtml = message.IsHtml
        };

        mail.To.Add(new MailAddress(message.ToEmail, message.ToName));

        if (message.Attachments is not null)
        {
            foreach (var attachment in message.Attachments)
            {
                mail.Attachments.Add(new Attachment(
                    new MemoryStream(attachment.Content),
                    attachment.FileName,
                    attachment.ContentType));
            }
        }

        try
        {
            await client.SendMailAsync(mail, ct);
            _logger.LogInformation("Email sent to {ToEmail} with subject '{Subject}'", message.ToEmail, message.Subject);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {ToEmail}", message.ToEmail);
            throw;
        }
    }

    public async Task SendTemplatedAsync(string templateName, Dictionary<string, string> placeholders, string toEmail, string? toName = null, CancellationToken ct = default)
    {
        var variables = new Dictionary<string, string>(placeholders, StringComparer.OrdinalIgnoreCase)
        {
            ["AppName"] = _settings.FromName,
            ["Year"] = DateTime.UtcNow.Year.ToString()
        };

        var rendered = await _templateService.RenderAsync(templateName, variables, ct);

        await SendAsync(new EmailMessage
        {
            ToEmail = toEmail,
            ToName = toName,
            Subject = rendered.Subject,
            Body = rendered.HtmlBody,
            IsHtml = true
        }, ct);
    }
}
