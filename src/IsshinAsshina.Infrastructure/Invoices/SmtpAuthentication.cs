using MailKit.Net.Smtp;
using MailKit.Security;

namespace IsshinAsshina.Infrastructure.Invoices;

public static class SmtpAuthentication
{
    public static async Task AuthenticateAsync(
        SmtpClient client,
        SmtpEmailSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();

        if (settings.AuthenticationMode.Equals("google-oauth2", StringComparison.OrdinalIgnoreCase))
        {
            var accessToken = await new GoogleSmtpOAuthTokenProvider()
                .GetAccessTokenAsync(settings, cancellationToken);
            await client.AuthenticateAsync(
                new SaslMechanismOAuth2(settings.Username, accessToken),
                cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(settings.Username))
        {
            await client.AuthenticateAsync(settings.Username, settings.Password, cancellationToken);
        }
    }
}
