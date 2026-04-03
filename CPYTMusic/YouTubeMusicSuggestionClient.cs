using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CPYTMusic;

internal sealed partial class YouTubeMusicSuggestionClient
{
    private static readonly HttpClient Client = CreateHttpClient();
    private static readonly TimeSpan BootstrapCacheDuration = TimeSpan.FromHours(6);
    private static readonly Regex ApiKeyRegex = new("\"INNERTUBE_API_KEY\":\"(?<value>[^\"]+)\"", RegexOptions.Compiled);
    private static readonly Regex ClientVersionRegex = new("\"INNERTUBE_CLIENT_VERSION\":\"(?<value>[^\"]+)\"", RegexOptions.Compiled);
    private static readonly Regex VisitorDataRegex = new("\"VISITOR_DATA\":\"(?<value>[^\"]+)\"", RegexOptions.Compiled);

    private readonly object _bootstrapLock = new();
    private BootstrapData? _bootstrap;

    public async Task<IReadOnlyList<string>> GetSearchSuggestionsAsync(string query, CancellationToken cancellationToken)
    {
        query = query.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        try
        {
            return await SendSuggestionsRequestAsync(query, await GetBootstrapAsync(cancellationToken), cancellationToken);
        }
        catch (HttpRequestException)
        {
            InvalidateBootstrap();
            return await SendSuggestionsRequestAsync(query, await GetBootstrapAsync(cancellationToken), cancellationToken);
        }
    }

    private static async Task<IReadOnlyList<string>> SendSuggestionsRequestAsync(
        string query,
        BootstrapData bootstrap,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://music.youtube.com/youtubei/v1/music/get_search_suggestions?prettyPrint=false&key={Uri.EscapeDataString(bootstrap.ApiKey)}");

        request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
        request.Headers.TryAddWithoutValidation("Origin", "https://music.youtube.com");
        request.Headers.TryAddWithoutValidation("X-Goog-Visitor-Id", bootstrap.VisitorData);
        request.Content = CreateSuggestionRequestContent(query, bootstrap);

        using var response = await Client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseSuggestions(responseBody);
    }

    private async Task<BootstrapData> GetBootstrapAsync(CancellationToken cancellationToken)
    {
        lock (_bootstrapLock)
        {
            if (_bootstrap is not null && _bootstrap.ExpiresAtUtc > DateTimeOffset.UtcNow)
            {
                return _bootstrap;
            }
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://music.youtube.com/");
        request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");

        using var response = await Client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        var apiKey = ExtractRequiredValue(ApiKeyRegex, html, "INNERTUBE_API_KEY");
        var clientVersion = ExtractRequiredValue(ClientVersionRegex, html, "INNERTUBE_CLIENT_VERSION");
        var visitorData = ExtractRequiredValue(VisitorDataRegex, html, "VISITOR_DATA");

        var bootstrap = new BootstrapData(
            apiKey,
            clientVersion,
            visitorData,
            DateTimeOffset.UtcNow.Add(BootstrapCacheDuration));

        lock (_bootstrapLock)
        {
            _bootstrap = bootstrap;
        }

        return bootstrap;
    }

    private static List<string> ParseSuggestions(string responseBody)
    {
        using var document = JsonDocument.Parse(responseBody);
        if (!document.RootElement.TryGetProperty("contents", out var contents) || contents.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var suggestions = new List<string>();
        foreach (var content in contents.EnumerateArray())
        {
            if (!content.TryGetProperty("searchSuggestionsSectionRenderer", out var renderer) ||
                !renderer.TryGetProperty("contents", out var suggestionContents) ||
                suggestionContents.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var suggestionEntry in suggestionContents.EnumerateArray())
            {
                if (TryGetSuggestionQuery(suggestionEntry, "searchSuggestionRenderer", out var suggestion) ||
                    TryGetSuggestionQuery(suggestionEntry, "historySuggestionRenderer", out suggestion))
                {
                    suggestions.Add(suggestion);
                }
            }
        }

        return suggestions;
    }

    private static ByteArrayContent CreateSuggestionRequestContent(string query, BootstrapData bootstrap)
    {
        using var stream = new System.IO.MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("input", query);

            writer.WritePropertyName("context");
            writer.WriteStartObject();

            writer.WritePropertyName("client");
            writer.WriteStartObject();
            writer.WriteString("clientName", "WEB_REMIX");
            writer.WriteString("clientVersion", bootstrap.ClientVersion);
            writer.WriteString("hl", "en");
            writer.WriteString("gl", "US");
            writer.WriteEndObject();

            writer.WritePropertyName("user");
            writer.WriteStartObject();
            writer.WriteEndObject();

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        var content = new ByteArrayContent(stream.ToArray());
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        return content;
    }

    private static bool TryGetSuggestionQuery(JsonElement entry, string rendererName, out string suggestion)
    {
        suggestion = string.Empty;
        if (!entry.TryGetProperty(rendererName, out var renderer) ||
            !renderer.TryGetProperty("navigationEndpoint", out var navigationEndpoint) ||
            !navigationEndpoint.TryGetProperty("searchEndpoint", out var searchEndpoint) ||
            !searchEndpoint.TryGetProperty("query", out var queryElement))
        {
            return false;
        }

        suggestion = queryElement.GetString() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(suggestion);
    }

    private static string ExtractRequiredValue(Regex regex, string html, string fieldName)
    {
        var match = regex.Match(html);
        if (!match.Success)
        {
            throw new InvalidOperationException($"Could not find {fieldName} in the YouTube Music bootstrap payload.");
        }

        return match.Groups["value"].Value;
    }

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.Deflate | DecompressionMethods.GZip,
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(8),
        };

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/135.0.0.0 Safari/537.36");

        return client;
    }

    private void InvalidateBootstrap()
    {
        lock (_bootstrapLock)
        {
            _bootstrap = null;
        }
    }

    private sealed record BootstrapData(
        string ApiKey,
        string ClientVersion,
        string VisitorData,
        DateTimeOffset ExpiresAtUtc);
}
