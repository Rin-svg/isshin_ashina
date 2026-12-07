using System.Net;
using System.Text;
using IsshinAsshina.Infrastructure.Invoices;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class GoogleSmtpOAuthTokenProviderTests
{
    [Fact]
    public async Task GetAccessTokenAsync_ExchangesRefreshTokenWithoutExposingIt()
    {
        var handler = new StubHttpMessageHandler((request, body) =>
        {
            Assert.Equal("https://oauth2.googleapis.com/token", request.RequestUri?.ToString());
            Assert.Contains("grant_type=refresh_token", body);
            Assert.Contains("refresh_token=protected-refresh-token", body);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"access_token":"temporary-access-token","expires_in":3600,"token_type":"Bearer"}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });
        using var httpClient = new HttpClient(handler);
        var provider = new GoogleSmtpOAuthTokenProvider(httpClient);

        var token = await provider.GetAccessTokenAsync(CreateSettings());

        Assert.Equal("temporary-access-token", token);
    }

    [Fact]
    public async Task GetAccessTokenAsync_ReportsGoogleErrorWithoutReturningToken()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(
                    """{"error":"invalid_grant","error_description":"refresh token expired"}""",
                    Encoding.UTF8,
                    "application/json")
            });
        using var httpClient = new HttpClient(handler);
        var provider = new GoogleSmtpOAuthTokenProvider(httpClient);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GetAccessTokenAsync(CreateSettings()));

        Assert.Contains("invalid_grant", exception.Message);
        Assert.DoesNotContain("protected-refresh-token", exception.Message);
    }

    private static SmtpEmailSettings CreateSettings() =>
        new(
            "smtp.gmail.com",
            587,
            "sender@gmail.com",
            string.Empty,
            "sender@gmail.com",
            "Isshin Asshina")
        {
            AuthenticationMode = "google-oauth2",
            OAuthClientId = "desktop-client.apps.googleusercontent.com",
            OAuthClientSecret = "protected-client-secret",
            OAuthRefreshToken = "protected-refresh-token"
        };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, string, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return respond(request, body);
        }
    }
}
