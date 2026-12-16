using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace unplayd.Caching;

public sealed class IgdbRateLimitedException : Exception;

/// <summary>
/// Minimal IGDB client. Authenticates through Twitch client credentials and
/// keeps the access token until shortly before it expires.
/// </summary>
public sealed class IgdbClient(HttpClient http, IConfiguration config, ILogger<IgdbClient> logger)
{
    private const int MaxLoggedChars = 2000;

    // Overridable only so tests can point the client at a fake server.
    private string TokenUrl => config["IGDB_TOKEN_URL"] ?? "https://id.twitch.tv/oauth2/token";
    private string ApiBase => config["IGDB_API_BASE"] ?? "https://api.igdb.com/v4/";

    private string? _token;
    private DateTimeOffset _tokenExpiry;

    public string? ClientId => config["IGDB_CLIENT_ID"];
    private string? ClientSecret => config["IGDB_CLIENT_SECRET"];

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    /// <summary>
    /// Runs an Apicalypse query against an endpoint and returns the JSON
    /// array. Throws <see cref="IgdbRateLimitedException"/> on HTTP 429.
    /// </summary>
    public async Task<JsonElement> QueryAsync(string endpoint, string query, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var token = await GetTokenAsync(ct);
            using var request = new HttpRequestMessage(HttpMethod.Post, ApiBase + endpoint)
            {
                Content = new StringContent(query, Encoding.UTF8, "text/plain"),
            };
            request.Headers.Add("Client-ID", ClientId);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await http.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                _token = null; // token was revoked or expired early; get a new one once
                continue;
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new IgdbRateLimitedException();

            if (!response.IsSuccessStatusCode)
            {
                // IGDB explains rejected queries in the response body. Only the
                // query and the endpoint are logged, never headers or the token.
                var body = await response.Content.ReadAsStringAsync(ct);
                logger.LogError(
                    "IGDB request to {Endpoint} failed with {Status}.\nRequest: {Query}\nResponse: {Body}",
                    endpoint, (int)response.StatusCode, Truncate(query), Truncate(body));
                response.EnsureSuccessStatusCode();
            }

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return doc.RootElement.Clone();
        }
    }

    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _tokenExpiry)
            return _token;

        var url = $"{TokenUrl}?client_id={Uri.EscapeDataString(ClientId!)}" +
                  $"&client_secret={Uri.EscapeDataString(ClientSecret!)}&grant_type=client_credentials";
        using var response = await http.PostAsync(url, null, ct);
        if (!response.IsSuccessStatusCode)
        {
            // The URL holds the client secret, so it is not logged.
            logger.LogError("Twitch token request failed with {Status}.\nResponse: {Body}",
                (int)response.StatusCode, Truncate(await response.Content.ReadAsStringAsync(ct)));
            response.EnsureSuccessStatusCode();
        }

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        _token = doc.RootElement.GetProperty("access_token").GetString()
                 ?? throw new InvalidOperationException("Twitch returned no access token.");
        var expiresIn = doc.RootElement.GetProperty("expires_in").GetInt64();
        _tokenExpiry = DateTimeOffset.UtcNow.AddSeconds(expiresIn - 60);
        return _token;
    }

    private static string Truncate(string text) =>
        text.Length <= MaxLoggedChars ? text : text[..MaxLoggedChars] + $"... ({text.Length - MaxLoggedChars} more chars)";
}
