using System.Net.Http.Headers;
using System.Text.Json;

namespace XuanfuTodo.Core;

public readonly record struct GitHubRelease(string Tag, string? HtmlUrl, string? DownloadUrl);

public readonly record struct UpdateInfo(
    bool Reached,
    bool HasUpdate,
    string? LatestVersion,
    string? ReleasePageUrl,
    string? DownloadUrl)
{
    public static UpdateInfo Silent => new(false, false, null, null, null);
}

public static class GitHubReleaseParser
{
    public static bool TryParse(string json, out GitHubRelease release)
    {
        release = default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("tag_name", out var tagEl))
                return false;
            var tag = tagEl.GetString();
            if (string.IsNullOrWhiteSpace(tag))
                return false;
            var html = root.TryGetProperty("html_url", out var htmlEl) ? htmlEl.GetString() : null;
            string? download = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                download = PickInstallerUrl(assets);

            release = new GitHubRelease(tag, html, download);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// 下载链接只指向安装包（文件名里带 setup 或 install 的 exe，或 msi）。
    /// 不使用 zip，也不使用不带安装字样的程序 exe。
    /// </summary>
    public static string? PickInstallerUrl(JsonElement assets)
    {
        string? any = null;
        string? x64 = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? "" : "";
            var url = asset.TryGetProperty("browser_download_url", out var urlEl) ? urlEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(url) || !IsInstallerName(name))
                continue;
            any ??= url;
            if (name.Contains("x64", StringComparison.OrdinalIgnoreCase))
            {
                x64 = url;
                break;
            }
        }

        return x64 ?? any;
    }

    public static bool IsInstallerName(string name)
    {
        if (name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
            return true;
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;
        return name.Contains("setup", StringComparison.OrdinalIgnoreCase)
               || name.Contains("install", StringComparison.OrdinalIgnoreCase);
    }
}

public static class UpdateChecker
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/TANLANGE/EXE-to-do/releases/latest";

    public static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("XuanfuTodo");
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        http.DefaultRequestHeaders.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        return http;
    }

    public static async Task<UpdateInfo> CheckAsync(HttpClient http, string currentVersion, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
            request.Headers.UserAgent.ParseAdd("XuanfuTodo");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
            using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return UpdateInfo.Silent;
            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!GitHubReleaseParser.TryParse(json, out var release))
                return UpdateInfo.Silent;
            var page = SanitizeUrl(release.HtmlUrl);
            var download = SanitizeUrl(release.DownloadUrl);
            var newer = VersionComparator.IsNewer(release.Tag, currentVersion);
            return new UpdateInfo(true, newer, release.Tag, page, download);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            return UpdateInfo.Silent;
        }
    }

    public static string? SanitizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;
        if (!uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return null;
        var host = uri.IdnHost;
        if (host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase))
            return url;
        return null;
    }
}
