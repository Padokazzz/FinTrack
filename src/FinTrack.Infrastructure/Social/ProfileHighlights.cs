using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;

namespace FinTrack.Infrastructure.Social;

public sealed record HighlightInput(string? Title, string? Url);
public sealed record ProfileHighlight(string Title, string Url, string? VideoId);

public static partial class ProfileHighlights
{
    public const int Capacity = 3;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool TryNormalize(IReadOnlyList<HighlightInput>? input, out string? json)
    {
        json = null;
        if (input is null)
            return true;
        if (input.Count > Capacity)
            return false;

        var result = new List<ProfileHighlight>(input.Count);
        var urls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in input)
        {
            var title = entry?.Title?.Trim();
            var url = entry?.Url?.Trim();
            if (string.IsNullOrWhiteSpace(title) || title.Length > 60
                || !TryHttpsUrl(url, out var uri))
                return false;

            var videoId = GetVideoId(uri);
            var destination = videoId is null ? uri.AbsoluteUri : $"https://www.youtube.com/watch?v={videoId}";
            if (!urls.Add(destination))
                return false;
            result.Add(new(title, destination, videoId));
        }
        json = JsonSerializer.Serialize(result, Json);
        return true;
    }

    public static bool TryHttpsUrl(string? url, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        return !string.IsNullOrWhiteSpace(url) && url.Length <= 512
            && Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsWellFormedOriginalString() && uri.HostNameType == UriHostNameType.Dns
            && uri.UserInfo.Length == 0 && uri.AbsoluteUri.Length <= 512;
    }

    public static ProfileHighlight[] Read(string json) => JsonSerializer.Deserialize<ProfileHighlight[]>(json, Json) ?? [];

    private static string? GetVideoId(Uri uri)
    {
        if (!uri.IsDefaultPort)
            return null;
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? videoId = null;
        switch (uri.IdnHost)
        {
            case "youtu.be" or "www.youtu.be":
                if (parts.Length == 1)
                    videoId = parts[0];
                break;
            case "youtube.com" or "www.youtube.com" or "m.youtube.com" or "www.youtube-nocookie.com" or "youtube-nocookie.com":
                if (parts is ["watch"])
                {
                    var values = HttpUtility.ParseQueryString(uri.Query).GetValues("v");
                    if (values?.Length == 1)
                        videoId = values[0];
                }
                else if (parts is ["embed" or "shorts" or "live", var id])
                    videoId = id;
                break;
        }
        return videoId is not null && VideoIdPattern().IsMatch(videoId) ? videoId : null;
    }

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{11}\z", RegexOptions.CultureInvariant)]
    private static partial Regex VideoIdPattern();
}
