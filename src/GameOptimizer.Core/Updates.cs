using System.Net.Http.Headers;
using System.Text.Json;

namespace GameOptimizer.Core;

/// <summary>Result of an update check against the GitHub Releases feed.</summary>
public sealed record UpdateCheckResult(
    bool Succeeded,
    bool UpdateAvailable,
    string CurrentVersion,
    string? LatestVersion,
    string? DownloadUrl,
    string? ReleaseUrl,
    string? Error);

/// <summary>Pure version and release-feed rules for the update check.</summary>
public static class UpdatePolicy
{
    public const string ReleasesPage = "https://github.com/greninja43434/PC-Game-Optimizer/releases";
    public const string LatestReleaseApi = "https://api.github.com/repos/greninja43434/PC-Game-Optimizer/releases/latest";

    /// <summary>
    /// Reads the version from a tag such as "v1.4.0-build.6" or "1.4.0".
    /// Build metadata after a dash is ignored. Returns null when no version is found.
    /// </summary>
    public static Version? ParseVersion(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var value = text.Trim();
        if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            value = value[1..];
        }

        var dash = value.IndexOf('-');
        if (dash >= 0)
        {
            value = value[..dash];
        }

        var parts = value.Split('.');
        if (parts.Length < 2)
        {
            return null;
        }

        var numbers = new List<int>();
        foreach (var part in parts)
        {
            var digits = new string(part.TakeWhile(char.IsDigit).ToArray());
            if (digits.Length == 0 || !int.TryParse(digits, out var number))
            {
                return null;
            }

            numbers.Add(number);
        }

        while (numbers.Count < 3)
        {
            numbers.Add(0);
        }

        return new Version(numbers[0], numbers[1], numbers[2]);
    }

    /// <summary>True when the latest version is newer than the current version.</summary>
    public static bool IsNewer(string? latest, string? current)
    {
        var a = ParseVersion(latest);
        var b = ParseVersion(current);
        return a != null && b != null && a > b;
    }

    /// <summary>Reads the GitHub "latest release" JSON. Never throws.</summary>
    public static UpdateCheckResult ParseResponse(string? json, string currentVersion)
    {
        var current = Normalize(currentVersion);
        try
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return Failed(current, "The update server sent an empty reply.");
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Failed(current, "The update server sent an unknown reply.");
            }

            var tag = GetString(root, "tag_name") ?? GetString(root, "name");
            var latest = ParseVersion(tag);
            if (latest == null)
            {
                return Failed(current, "The update server reply had no version number.");
            }

            var releaseUrl = GetString(root, "html_url") ?? ReleasesPage;
            string? download = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                // Prefer the installer, then any exe.
                string? exeFallback = null;
                foreach (var asset in assets.EnumerateArray())
                {
                    if (asset.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var name = GetString(asset, "name") ?? string.Empty;
                    var url = GetString(asset, "browser_download_url");
                    if (url == null)
                    {
                        continue;
                    }

                    if (name.StartsWith("GameOptimizer-Setup", StringComparison.OrdinalIgnoreCase) &&
                        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        download = url;
                        break;
                    }

                    if (exeFallback == null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        exeFallback = url;
                    }
                }

                download ??= exeFallback;
            }

            var latestText = $"{latest.Major}.{latest.Minor}.{latest.Build}";
            var available = IsNewer(latestText, current);
            return new UpdateCheckResult(true, available, current, latestText, download, releaseUrl, null);
        }
        catch (Exception ex)
        {
            return Failed(current, "The update server reply could not be read: " + ex.Message);
        }
    }

    public static UpdateCheckResult Failed(string currentVersion, string error)
    {
        return new UpdateCheckResult(false, false, Normalize(currentVersion), null, null, ReleasesPage, error);
    }

    private static string Normalize(string? version)
    {
        var parsed = ParseVersion(version);
        return parsed == null ? (version ?? string.Empty) : $"{parsed.Major}.{parsed.Minor}.{parsed.Build}";
    }

    private static string? GetString(JsonElement obj, string name)
    {
        return obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}

/// <summary>Asks the public GitHub Releases API for the newest Game Optimizer version. No account or key is needed.</summary>
public sealed class UpdateChecker
{
    private readonly string _apiUrl;
    private readonly Func<HttpClient> _clientFactory;

    public UpdateChecker(string apiUrl = UpdatePolicy.LatestReleaseApi, Func<HttpClient>? clientFactory = null)
    {
        _apiUrl = apiUrl;
        _clientFactory = clientFactory ?? CreateClient;
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GameOptimizer", "1.4"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    /// <summary>Checks the newest release. Never throws: failures come back as Succeeded = false with an error message.</summary>
    public async Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        try
        {
            using var client = _clientFactory();
            using var response = await client.GetAsync(_apiUrl, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var current = UpdatePolicy.Failed(currentVersion, $"The update server replied with status {(int)response.StatusCode}. Check your internet connection and try again.");
                return current;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var result = UpdatePolicy.ParseResponse(json, currentVersion);
            // A release without an installer asset still points to the Releases page.
            if (result.DownloadUrl == null && result.Succeeded)
            {
                result = result with { DownloadUrl = null };
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            return UpdatePolicy.Failed(currentVersion, "The update check timed out. Check your internet connection and try again.");
        }
        catch (Exception ex)
        {
            return UpdatePolicy.Failed(currentVersion, "The update check failed: " + ex.Message);
        }
    }
}
