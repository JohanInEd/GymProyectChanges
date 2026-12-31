namespace GymSaaS.Infrastructure.Email;

/// <summary>Bound to the "Email" configuration section.</summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string? ApiKey { get; set; }

    public string From { get; set; } = "Gym Assist <hola@mail.gymassist.online>";

    public string? ReplyTo { get; set; }

    public string BaseUrl { get; set; } = "https://api.resend.com";

    public int MaxRetries { get; set; } = 2;
}
