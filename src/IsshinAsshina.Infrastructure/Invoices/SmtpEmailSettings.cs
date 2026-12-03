namespace IsshinAsshina.Infrastructure.Invoices;

public sealed record SmtpEmailSettings(
    string Host,
    int Port,
    string Username,
    string Password,
    string SenderAddress,
    string SenderName)
{
    public static SmtpEmailSettings FromEnvironment() => new(
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_HOST") ?? string.Empty,
        ParsePort(Environment.GetEnvironmentVariable("ISSHIN_SMTP_PORT")),
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_USERNAME") ?? string.Empty,
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_PASSWORD") ?? string.Empty,
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_SENDER") ?? string.Empty,
        Environment.GetEnvironmentVariable("ISSHIN_SMTP_SENDER_NAME") ?? "Isshin Asshina");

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

        if ((string.IsNullOrWhiteSpace(Username) && !string.IsNullOrEmpty(Password))
            || (!string.IsNullOrWhiteSpace(Username) && string.IsNullOrEmpty(Password)))
        {
            throw new InvalidOperationException(
                "Les paramètres ISSHIN_SMTP_USERNAME et ISSHIN_SMTP_PASSWORD doivent être définis ensemble.");
        }

        _ = InvoiceEmailService.ParseEmailAddress(SenderAddress, nameof(SenderAddress));
    }

    private static int ParsePort(string? value) =>
        int.TryParse(value, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var port)
            ? port
            : 587;
}
