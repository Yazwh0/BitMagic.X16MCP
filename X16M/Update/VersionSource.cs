using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using NuGet.Versioning;

namespace X16M.Update;

/// <summary>
/// The versions of BitMagic.X16M that can be installed: from nuget.org, listed ones only, so
/// unlisting a bad release stops anyone else moving to it. Or from a folder of .nupkg files when
/// X16M_UPDATE_FEED points at one, for testing.
/// </summary>
public static partial class VersionSource
{
    private const string RegistrationUrl = "https://api.nuget.org/v3/registration5-gz-semver2/bitmagic.x16m/index.json";

    public static async Task<IReadOnlyList<NuGetVersion>> GetVersions(string? feed, CancellationToken token)
    {
        if (feed is not null)
            return FromFolder(feed);

        using var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate })
        {
            Timeout = TimeSpan.FromSeconds(10),
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"BitMagic.X16M/{typeof(VersionSource).Assembly.GetName().Version}");

        using var index = await GetJson(http, RegistrationUrl, token);
        var versions = new List<NuGetVersion>();

        foreach (var page in index.RootElement.GetProperty("items").EnumerateArray())
        {
            // small packages have their versions inline, bigger ones only link to each page
            if (page.TryGetProperty("items", out var items))
            {
                AddVersions(items, versions);
                continue;
            }

            using var pageDocument = await GetJson(http, page.GetProperty("@id").GetString()!, token);
            AddVersions(pageDocument.RootElement.GetProperty("items"), versions);
        }

        return versions;
    }

    /// <summary>The newest version worth moving to, or null when there isn't one.</summary>
    public static NuGetVersion? PickNewer(IEnumerable<NuGetVersion> versions, NuGetVersion current, bool includePrerelease) =>
        versions
            .Where(v => includePrerelease || !v.IsPrerelease)
            .Where(v => VersionComparer.VersionRelease.Compare(v, current) > 0)
            .OrderByDescending(v => v, VersionComparer.VersionRelease)
            .FirstOrDefault();

    private static void AddVersions(JsonElement items, List<NuGetVersion> versions)
    {
        foreach (var item in items.EnumerateArray())
        {
            var entry = item.GetProperty("catalogEntry");
            if (entry.TryGetProperty("listed", out var listed) && listed.ValueKind == JsonValueKind.False)
                continue;

            if (NuGetVersion.TryParse(entry.GetProperty("version").GetString(), out var version))
                versions.Add(version);
        }
    }

    private static async Task<JsonDocument> GetJson(HttpClient http, string url, CancellationToken token)
    {
        using var response = await http.GetAsync(url, token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        return await JsonDocument.ParseAsync(stream, cancellationToken: token);
    }

    // bitmagic.x16m.0.1.900.nupkg, not the per-RID bitmagic.x16m.win-x64.0.1.900.nupkg
    [GeneratedRegex(@"^bitmagic\.x16m\.(\d.*)\.nupkg$", RegexOptions.IgnoreCase)]
    private static partial Regex PackageFileName();

    private static List<NuGetVersion> FromFolder(string folder) =>
        Directory.EnumerateFiles(folder, "*.nupkg")
            .Select(f => PackageFileName().Match(Path.GetFileName(f)))
            .Where(m => m.Success && NuGetVersion.TryParse(m.Groups[1].Value, out _))
            .Select(m => NuGetVersion.Parse(m.Groups[1].Value))
            .ToList();
}
