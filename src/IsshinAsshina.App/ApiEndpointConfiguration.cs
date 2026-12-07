namespace IsshinAsshina.App;

internal static class ApiEndpointConfiguration
{
    public static Uri Resolve(string? configuredUrl)
    {
        var apiUrl = configuredUrl ?? "https://localhost:5080/";
        if (!Uri.TryCreate(apiUrl, UriKind.Absolute, out var address)
            || address.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(address.UserInfo)
            || !string.IsNullOrEmpty(address.Query)
            || !string.IsNullOrEmpty(address.Fragment)
            || (address.Scheme == "http" && !address.IsLoopback))
        {
            throw new InvalidOperationException(
                "ISSHIN_API_URL doit être une URL HTTPS absolue ; HTTP est autorisé uniquement sur localhost.");
        }

        return address.AbsoluteUri.EndsWith("/", StringComparison.Ordinal)
            ? address
            : new Uri(address.AbsoluteUri + "/", UriKind.Absolute);
    }
}
