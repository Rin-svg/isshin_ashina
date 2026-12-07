using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IsshinAsshina.Infrastructure.Invoices;

public sealed class GoogleSmtpOAuthTokenProvider(HttpClient? httpClient = null)
{
    private static readonly HttpClient SharedHttpClient = new();

    public async Task<string> GetAccessTokenAsync(
        SmtpEmailSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        if (!settings.AuthenticationMode.Equals("google-oauth2", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("La configuration n'utilise pas OAuth2 Gmail.");
        }

        var client = httpClient ?? SharedHttpClient;
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://oauth2.googleapis.com/token")
        {
            Content = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("client_id", settings.OAuthClientId),
                new KeyValuePair<string, string>("client_secret", settings.OAuthClientSecret),
                new KeyValuePair<string, string>("refresh_token", settings.OAuthRefreshToken),
                new KeyValuePair<string, string>("grant_type", "refresh_token")
            ])
        };
        using var response = await client.SendAsync(request, cancellationToken);
        var tokenResponse = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        if (!response.IsSuccessStatusCode
            || string.IsNullOrWhiteSpace(tokenResponse?.AccessToken))
        {
            var error = string.IsNullOrWhiteSpace(tokenResponse?.Error)
                ? $"HTTP {(int)response.StatusCode}"
                : tokenResponse.Error;
            throw new InvalidOperationException(
                $"Google OAuth2 n'a pas délivré de jeton SMTP ({error}). Reconfigurez l'autorisation Google si le jeton a expiré.");
        }

        return tokenResponse.AccessToken;
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("error")] string? Error);
}
