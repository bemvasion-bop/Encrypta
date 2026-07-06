using System.Net;
using System.Net.Mail;

namespace SecureFileEncryption.API.Services;

public class EmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendEmailAsync(string to, string subject, string body)
    {
        var host = _configuration["Smtp:Host"];
        var from = _configuration["Smtp:From"] ?? "security@encrypta.local";

        if (string.IsNullOrWhiteSpace(host))
        {
            _logger.LogInformation("Email to {To}: {Subject} - {Body}", to, subject, body);
            return;
        }

        using var client = new SmtpClient(host)
        {
            Port = int.TryParse(_configuration["Smtp:Port"], out var port) ? port : 587,
            EnableSsl = bool.TryParse(_configuration["Smtp:EnableSsl"], out var ssl) && ssl
        };

        var username = _configuration["Smtp:Username"];
        var password = _configuration["Smtp:Password"];

        if (!string.IsNullOrWhiteSpace(username))
        {
            client.Credentials = new NetworkCredential(username, password);
        }

        using var message = new MailMessage(from, to, subject, body);
        await client.SendMailAsync(message);
    }
}
