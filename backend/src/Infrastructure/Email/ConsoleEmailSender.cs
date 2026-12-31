using GymSaaS.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace GymSaaS.Infrastructure.Email;

/// <summary>
/// Development email sender: logs the message (including any action link) instead of
/// delivering it. Swap for a real provider (SendGrid/Resend/SES/SMTP) in production by
/// registering a different <see cref="IEmailSender"/> in DependencyInjection.
/// </summary>
public sealed class ConsoleEmailSender : IEmailSender
{
    private readonly ILogger<ConsoleEmailSender> _logger;

    public ConsoleEmailSender(ILogger<ConsoleEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default) =>
        SendAsync(new EmailMessage(toEmail, subject, htmlBody), cancellationToken);

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        _logger.LogInformation(
            "[DEV EMAIL] To: {To} | Subject: {Subject} | IdempotencyKey: {IdempotencyKey}\n{Body}",
            message.ToEmail,
            message.Subject,
            message.IdempotencyKey,
            message.HtmlBody);

        return Task.CompletedTask;
    }
}
