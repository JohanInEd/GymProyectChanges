namespace GymSaaS.Application.Abstractions;

public sealed record EmailMessage(
    string ToEmail,
    string Subject,
    string HtmlBody,
    string? TextBody = null,
    string? IdempotencyKey = null);

public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default);
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
