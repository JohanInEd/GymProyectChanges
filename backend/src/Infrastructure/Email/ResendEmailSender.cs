using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymSaaS.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymSaaS.Infrastructure.Email;

/// <summary>
/// Production email sender backed by the Resend HTTP API (<c>POST /emails</c>).
/// Retries transient failures (network errors, HTTP 429, HTTP 5xx) with <c>Retry-After</c>
/// or exponential backoff, and fails fast on permanent 4xx errors without logging secrets.
/// </summary>
public sealed class ResendEmailSender : IEmailSender
{
    private const int MaxIdempotencyKeyLength = 256;
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(10);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly IOptions<EmailOptions> _options;
    private readonly ILogger<ResendEmailSender> _logger;
    private readonly TimeProvider _timeProvider;

    public ResendEmailSender(
        HttpClient httpClient,
        IOptions<EmailOptions> options,
        ILogger<ResendEmailSender> logger,
        TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default) =>
        SendAsync(new EmailMessage(toEmail, subject, htmlBody), cancellationToken);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var options = _options.Value;
        var apiKey = options.ApiKey?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Resend API key is not configured.");
        }

        var endpointUri = ResolveEndpointUri(options);
        var maxRetries = Math.Max(0, options.MaxRetries);

        var payload = new ResendSendEmailRequest
        {
            From = string.IsNullOrWhiteSpace(options.From)
                ? "Gym Assist <hola@mail.gymassist.online>"
                : options.From.Trim(),
            To = [message.ToEmail],
            Subject = message.Subject,
            Html = message.HtmlBody,
            Text = string.IsNullOrWhiteSpace(message.TextBody) ? null : message.TextBody,
            ReplyTo = string.IsNullOrWhiteSpace(options.ReplyTo) ? null : options.ReplyTo.Trim()
        };

        for (var attempt = 0; attempt <= maxRetries; attempt++)
        {
            using var request = BuildRequest(endpointUri, apiKey, message.IdempotencyKey, payload);

            HttpResponseMessage? response = null;
            try
            {
                try
                {
                    response = await _httpClient.SendAsync(request, cancellationToken);
                }
                catch (HttpRequestException ex)
                {
                    if (attempt < maxRetries)
                    {
                        var retryDelay = GetRetryDelay(response: null, attempt);
                        _logger.LogWarning(
                            ex,
                            "Transient network error sending email via Resend to {To} (attempt {Attempt}/{TotalAttempts}). Retrying in {DelayMs}ms.",
                            message.ToEmail,
                            attempt + 1,
                            maxRetries + 1,
                            (int)retryDelay.TotalMilliseconds);

                        if (retryDelay > TimeSpan.Zero)
                        {
                            await Task.Delay(retryDelay, _timeProvider, cancellationToken);
                        }

                        continue;
                    }

                    _logger.LogError(
                        ex,
                        "Network error sending email via Resend to {To} after {TotalAttempts} attempts.",
                        message.ToEmail,
                        maxRetries + 1);
                    throw;
                }

                if (response.IsSuccessStatusCode)
                {
                    var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    string? emailId = null;
                    if (!string.IsNullOrWhiteSpace(responseBody))
                    {
                        try
                        {
                            emailId = JsonSerializer.Deserialize<ResendSendEmailResponse>(responseBody, JsonOptions)?.Id;
                        }
                        catch (JsonException)
                        {
                            // Keep emailId null if response payload differs from expected JSON object.
                        }
                    }

                    _logger.LogInformation(
                        "Resend email queued: Id={EmailId}, To={To}, Subject={Subject}",
                        emailId ?? "unknown",
                        message.ToEmail,
                        message.Subject);
                    return;
                }

                var statusCode = (int)response.StatusCode;
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                var isTransientStatus = response.StatusCode == HttpStatusCode.TooManyRequests || statusCode >= 500;

                if (isTransientStatus && attempt < maxRetries)
                {
                    var retryDelay = GetRetryDelay(response, attempt);
                    response.Dispose();
                    response = null;

                    _logger.LogWarning(
                        "Resend returned transient HTTP {StatusCode} for email to {To} (attempt {Attempt}/{TotalAttempts}): {ErrorBody}. Retrying in {DelayMs}ms.",
                        statusCode,
                        message.ToEmail,
                        attempt + 1,
                        maxRetries + 1,
                        errorBody,
                        (int)retryDelay.TotalMilliseconds);

                    if (retryDelay > TimeSpan.Zero)
                    {
                        await Task.Delay(retryDelay, _timeProvider, cancellationToken);
                    }

                    continue;
                }

                _logger.LogError(
                    "Resend rejected email to {To} with HTTP {StatusCode} (attempt {Attempt}/{TotalAttempts}): {ErrorBody}",
                    message.ToEmail,
                    statusCode,
                    attempt + 1,
                    maxRetries + 1,
                    errorBody);

                throw new InvalidOperationException($"Resend rejected email with status {(int)response.StatusCode}: {errorBody}");
            }
            finally
            {
                response?.Dispose();
            }
        }
    }

    private Uri ResolveEndpointUri(EmailOptions options)
    {
        var rawBaseUrl = _httpClient.BaseAddress?.ToString();
        if (string.IsNullOrWhiteSpace(rawBaseUrl))
        {
            rawBaseUrl = string.IsNullOrWhiteSpace(options.BaseUrl)
                ? "https://api.resend.com"
                : options.BaseUrl;
        }

        return new Uri($"{rawBaseUrl.TrimEnd('/')}/emails", UriKind.Absolute);
    }

    private static HttpRequestMessage BuildRequest(
        Uri endpointUri,
        string apiKey,
        string? idempotencyKey,
        ResendSendEmailRequest payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, endpointUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var normalizedKey = idempotencyKey.Trim();
            if (normalizedKey.Length > MaxIdempotencyKeyLength)
            {
                normalizedKey = normalizedKey[..MaxIdempotencyKeyLength];
            }

            request.Headers.TryAddWithoutValidation("Idempotency-Key", normalizedKey);
        }

        request.Content = JsonContent.Create(payload, options: JsonOptions);
        return request;
    }

    private TimeSpan GetRetryDelay(HttpResponseMessage? response, int attempt)
    {
        var retryAfter = response?.Headers.RetryAfter;
        if (retryAfter is not null)
        {
            if (retryAfter.Delta is { } delta)
            {
                if (delta <= TimeSpan.Zero)
                {
                    return TimeSpan.Zero;
                }

                return delta > MaxRetryDelay ? MaxRetryDelay : delta;
            }

            if (retryAfter.Date is { } date)
            {
                var remaining = date - _timeProvider.GetUtcNow();
                if (remaining <= TimeSpan.Zero)
                {
                    return TimeSpan.Zero;
                }

                return remaining > MaxRetryDelay ? MaxRetryDelay : remaining;
            }
        }

        // Exponential backoff: 500ms, 1500ms, 4500ms... capped at 10s.
        var backoffMs = 500d * Math.Pow(3, attempt);
        return TimeSpan.FromMilliseconds(Math.Min(backoffMs, MaxRetryDelay.TotalMilliseconds));
    }

    private sealed class ResendSendEmailRequest
    {
        [JsonPropertyName("from")]
        public required string From { get; init; }

        [JsonPropertyName("to")]
        public required string[] To { get; init; }

        [JsonPropertyName("subject")]
        public required string Subject { get; init; }

        [JsonPropertyName("html")]
        public required string Html { get; init; }

        [JsonPropertyName("text")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Text { get; init; }

        [JsonPropertyName("reply_to")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ReplyTo { get; init; }
    }

    private sealed class ResendSendEmailResponse
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }
    }
}
