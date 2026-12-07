namespace IsshinAsshina.Infrastructure.Invoices;

public sealed record SmtpEmailSettings(
    string Host,
    int Port,
    string Username,
    string Password,
    string SenderAddress,
    string SenderName)
{
    public string AuthenticationMode { get; init; } = "password";
    public string OAuthClientId { get; init; } = string.Empty;
    public string OAuthClientSecret { get; init; } = string.Empty;
    public string OAuthRefreshToken { get; init; } = string.Empty;

    public static SmtpEmailSettings FromEnvironment() => new(
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_HOST") ?? string.Empty,
        ParsePort(Environment.GetEnvironmentVariable("ISSHIN_SMTP_PORT")),
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_USERNAME") ?? string.Empty,
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_PASSWORD") ?? string.Empty,
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_SENDER") ?? string.Empty,
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_SENDER_NAME") ?? "Isshin Asshina")
    {
        AuthenticationMode = Environment.GetEnvironmentVariable("ISSHIN_SMTP_AUTH_MODE") ?? "password",
        OAuthClientId = Environment.GetEnvironmentVariable("ISSHIN_SMTP_OAUTH_CLIENT_ID") ?? string.Empty,
        OAuthClientSecret = Environment.GetEnvironmentVariable("ISSHIN_SMTP_OAUTH_CLIENT_SECRET") ?? string.Empty,
        OAuthRefreshToken = Environment.GetEnvironmentVariable("ISSHIN_SMTP_OAUTH_REFRESH_TOKEN") ?? string.Empty
    };

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host)
            || Host.Length > 253
            || Host.Any(char.IsControl)
            || Port is < 1 or > 65535
            || string.IsNullOrWhiteSpace(SenderName)
            || SenderName.Length > 120
            || SenderName.Any(char.IsControl))
        {
            throw new InvalidOperationException(
                "La configuration SMTP est incomplète ou invalide. Vérifiez les paramètres ISSHIN_SMTP_*.");
        }

        if (AuthenticationMode.Equals("google-oauth2", StringComparison.OrdinalIgnoreCase))
        {
            if (!Host.Equals("smtp.gmail.com", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(Username)
                || string.IsNullOrWhiteSpace(OAuthClientId)
                || string.IsNullOrWhiteSpace(OAuthClientSecret)
                || string.IsNullOrWhiteSpace(OAuthRefreshToken)
                || !string.IsNullOrEmpty(Password))
            {
                throw new InvalidOperationException(
                    "La configuration OAuth2 Gmail est incomplète ou invalide.");
            }
        }
        else if (AuthenticationMode.Equals("password", StringComparison.OrdinalIgnoreCase))
        {
            if ((string.IsNullOrWhiteSpace(Username) && !string.IsNullOrEmpty(Password))
                || (!string.IsNullOrWhiteSpace(Username) && string.IsNullOrEmpty(Password)))
            {
                throw new InvalidOperationException(
                    "Les paramètres ISSHIN_SMTP_USERNAME et ISSHIN_SMTP_PASSWORD doivent être définis ensemble.");
            }
        }
        else
        {
            throw new InvalidOperationException("Le mode d'authentification SMTP n'est pas pris en charge.");
        }

        _ = InvoiceEmailService.ParseEmailAddress(SenderAddress, nameof(SenderAddress));
    }

    private static int ParsePort(string? value) =>
        int.TryParse(value, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var port)
            ? port
            : 587;
}
