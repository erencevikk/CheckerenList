using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CheckerenList.Core;

public enum ReleaseCheckState { Current, NewRelease, NothingPublished, Unavailable }
public sealed record ReleaseCheck(ReleaseCheckState State, Version? Version = null, Uri? Page = null);

/// <summary>
/// Looks for a newer public release on GitHub (adapted from PilotPing's ReleaseUpdates.cs). It only reads the
/// release information and opens the page when asked; nothing is downloaded or installed. No flight feature
/// depends on it.
/// </summary>
public static class ReleaseUpdates
{
    public const string Repository = "erencevikk/CheckerenList";
    public const string Web = "https://github.com/" + Repository;
    private static readonly Uri Endpoint = new("https://api.github.com/repos/" + Repository + "/releases/latest");
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 1024 * 1024 };

    public static async Task<ReleaseCheck> CheckAsync(AppVersion current, CancellationToken cancellation, HttpClient? transport = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint);
        request.Headers.UserAgent.ParseAdd($"CheckerenList/{current}");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        try
        {
            using var response = await (transport ?? Client).SendAsync(request, cancellation).ConfigureAwait(false);
            // GitHub answers 404 both for a repository without a release and for one that does not exist yet.
            if (response.StatusCode == HttpStatusCode.NotFound) return new(ReleaseCheckState.NothingPublished);
            if (response.StatusCode != HttpStatusCode.OK) return new(ReleaseCheckState.Unavailable);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false));
            return Parse(document.RootElement, current);
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or OperationCanceledException &&
                                  !cancellation.IsCancellationRequested)
        {
            return new(ReleaseCheckState.Unavailable);
        }
    }

    public static ReleaseCheck Parse(JsonElement root, AppVersion current)
    {
        string? Text(string name) => root.TryGetProperty(name, out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
        if (root.ValueKind != JsonValueKind.Object) return new(ReleaseCheckState.Unavailable);
        string? tag = Text("tag_name");
        if (tag is null || !Regex.IsMatch(tag, @"\Av?\d{1,4}\.\d{1,4}\.\d{1,4}\z") ||
            !Version.TryParse(tag.TrimStart('v'), out var version) ||
            !root.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
            !root.TryGetProperty("prerelease", out var pre) || pre.ValueKind != JsonValueKind.False)
            return new(ReleaseCheckState.Unavailable);
        // Only the project's own release page is ever opened, whatever the response says.
        var page = new Uri(Web + "/releases/tag/" + tag);
        if (!string.Equals(Text("html_url"), page.AbsoluteUri, StringComparison.OrdinalIgnoreCase)) return new(ReleaseCheckState.Unavailable);
        return new AppVersion(version).CompareTo(current) > 0 ? new(ReleaseCheckState.NewRelease, version, page) : new(ReleaseCheckState.Current, version);
    }
}
