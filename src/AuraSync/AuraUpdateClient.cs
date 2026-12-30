using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AuraSync;

internal sealed record AuraRelease(Version Version, string Tag, AuraAsset Installer, AuraAsset Checksum);
internal sealed record AuraAsset(string Name, Uri Url, long Size, byte[]? Digest);
internal readonly record struct AuraDownloadProgress(long Received, long Total);

/// <summary>Stable, versioned installers exclusively from the official AuraSync release repository.</summary>
internal sealed class AuraUpdateClient : IDisposable
{
    internal const string Repository = "harshhh2007/AuraSync";
    internal const long MaxInstallerBytes = 512L * 1024 * 1024;
    private static readonly Uri Latest = new("https://api.github.com/repos/" + Repository + "/releases/latest");
    private static readonly Regex StableTag = new(@"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z", RegexOptions.CultureInvariant);
    private readonly HttpClient http;

    internal AuraUpdateClient(HttpMessageHandler? handler = null)
    {
        http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AuraSync-UpdateCenter/1.0");
    }

    internal static Version InstalledVersion => typeof(AuraUpdateClient).Assembly.GetName().Version is Version v
        ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(3, 0, 0);

    internal static Version? VersionFromTag(string? tag) =>
        tag != null && StableTag.IsMatch(tag) &&
        Version.TryParse(tag[1..], out Version? version) &&
        version.Major <= 65534 && version.Minor <= 65534 && version.Build <= 65534
        ? version : null;

    internal static byte[] ParseChecksum(string content)
    {
        string hex = content.Trim();
        if (hex.Length != 64 || !hex.All(Uri.IsHexDigit))
            throw new InvalidDataException("The release checksum must be exactly one SHA-256 hash.");
        return Convert.FromHexString(hex);
    }

    internal static bool IsTrustedDownloadUri(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
            uri.UserInfo.Length != 0 || uri.Fragment.Length != 0) return false;
        return uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
               uri.Host.Equals("release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
               uri.Host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
               uri.Host.Equals("github-releases.githubusercontent.com", StringComparison.OrdinalIgnoreCase);
    }

    internal static AuraRelease? ParseRelease(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        var root = doc.RootElement;
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
            return null;
        string? tag = root.GetProperty("tag_name").GetString();
        Version? version = VersionFromTag(tag);
        // Older installers can predate our asset naming/checksum convention.
        if (version == null || version.CompareTo(current) <= 0) return null;
        string name = "AuraSync_Setup_" + tag + ".exe";
        AuraAsset? installer = null, checksum = null;
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            var assetName = asset.GetProperty("name").GetString();
            if (assetName != name && assetName != name + ".sha256") continue;
            bool isInstaller = assetName == name;
            if ((isInstaller && installer != null) || (!isInstaller && checksum != null))
                throw new InvalidDataException("Duplicate release asset.");
            long size = asset.GetProperty("size").GetInt64();
            if (size <= 0 || size > (isInstaller ? MaxInstallerBytes : 256))
                throw new InvalidDataException("Release asset has an invalid size.");
            string expected = $"https://github.com/{Repository}/releases/download/{tag}/{assetName}";
            if (asset.GetProperty("browser_download_url").GetString() != expected)
                throw new InvalidDataException("Unexpected release download URL.");
            byte[]? digest = null;
            if (asset.TryGetProperty("digest", out var value) && value.ValueKind == JsonValueKind.String)
            {
                string? raw = value.GetString();
                if (raw != null && raw.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    digest = ParseChecksum(raw[7..]);
            }
            var item = new AuraAsset(assetName!, new Uri(expected), size, digest);
            if (isInstaller) installer = item;
            else checksum = item;
        }
        if (installer == null || checksum == null)
            throw new InvalidDataException("The new release is not ready for in-app updates. Required installer or checksum missing.");
        return new AuraRelease(version, tag!, installer, checksum);
    }

    internal async Task<AuraRelease?> CheckAsync(Version current, CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        using var request = new HttpRequestMessage(HttpMethod.Get, Latest);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
            throw new HttpRequestException("GitHub update checks are temporarily rate limited. Try again later.");
        response.EnsureSuccessStatusCode();
        var data = await ReadBoundedAsync(response.Content, 2 * 1024 * 1024, limit.Token).ConfigureAwait(false);
        return ParseRelease(Encoding.UTF8.GetString(data), current);
    }

    private async Task<HttpResponseMessage> GetAssetAsync(Uri initial, CancellationToken token)
    {
        Uri current = initial;
        for (int hop = 0; hop <= 5; hop++)
        {
            if (!IsTrustedDownloadUri(current))
                throw new InvalidDataException("An update download attempted to leave GitHub's trusted HTTPS hosts.");
            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                Uri? location = response.Headers.Location;
                response.Dispose();
                if (location == null) throw new InvalidDataException("Missing redirect location.");
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                continue;
            }
            try { response.EnsureSuccessStatusCode(); return response; }
            catch { response.Dispose(); throw; }
        }
        throw new InvalidDataException("Too many update download redirects.");
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, int maxBytes, CancellationToken token)
    {
        if (content.Headers.ContentLength is long length && length > maxBytes)
            throw new InvalidDataException("Update metadata is too large.");
        await using var stream = await content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var output = new MemoryStream();
        byte[] buffer = new byte[8192];
        while (true)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false);
            if (n == 0) break;
            if (output.Length + n > maxBytes) throw new InvalidDataException("Update metadata is too large.");
            output.Write(buffer, 0, n);
        }
        return output.ToArray();
    }

    internal async Task<string> DownloadAsync(AuraRelease release, string updatesRoot, IProgress<AuraDownloadProgress>? progress, CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromMinutes(20));
        token = limit.Token;
        byte[] wanted;
        using (var checksumResponse = await GetAssetAsync(release.Checksum.Url, token).ConfigureAwait(false))
        {
            byte[] data = await ReadBoundedAsync(checksumResponse.Content, 256, token).ConfigureAwait(false);
            if (data.LongLength != release.Checksum.Size)
                throw new InvalidDataException("Checksum asset size changed.");
            if (release.Checksum.Digest is byte[] digest &&
                !CryptographicOperations.FixedTimeEquals(SHA256.HashData(data), digest))
                throw new InvalidDataException("Checksum asset did not match GitHub's digest.");
            wanted = ParseChecksum(Encoding.UTF8.GetString(data));
        }
        if (release.Installer.Digest is byte[] apiDigest &&
            !CryptographicOperations.FixedTimeEquals(wanted, apiDigest))
            throw new InvalidDataException("Release checksum disagrees with GitHub's asset digest.");

        string folder = Path.Combine(updatesRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string part = Path.Combine(folder, release.Installer.Name + ".part");
        string final = Path.Combine(folder, release.Installer.Name);
        try
        {
            using var response = await GetAssetAsync(release.Installer.Url, token).ConfigureAwait(false);
            if (response.Content.Headers.ContentLength is long bytes && bytes != release.Installer.Size)
                throw new InvalidDataException("Installer size changed.");
            await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long received = 0;
            var clock = Stopwatch.StartNew();
            progress?.Report(new AuraDownloadProgress(0, release.Installer.Size));
            await using (var output = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                65536, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                byte[] buffer = new byte[65536];
                while (true)
                {
                    int n = await input.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false);
                    if (n == 0) break;
                    received += n;
                    if (received > release.Installer.Size || received > MaxInstallerBytes)
                        throw new InvalidDataException("Installer is larger than declared.");
                    hash.AppendData(buffer, 0, n);
                    await output.WriteAsync(buffer.AsMemory(0, n), token).ConfigureAwait(false);
                    if (clock.ElapsedMilliseconds >= 125)
                    {
                        progress?.Report(new AuraDownloadProgress(received, release.Installer.Size));
                        clock.Restart();
                    }
                }
                await output.FlushAsync(token).ConfigureAwait(false);
            }
            if (received != release.Installer.Size ||
                !CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), wanted))
                throw new InvalidDataException("Installer integrity check failed. Nothing will be installed.");
            token.ThrowIfCancellationRequested();
            File.Move(part, final);
            progress?.Report(new AuraDownloadProgress(received, received));
            return final;
        }
        catch
        {
            TryRemoveStage(folder);
            throw;
        }
    }

    internal static void TryRemoveStage(string folder)
    {
        try
        {
            if (Guid.TryParseExact(Path.GetFileName(folder), "N", out _) && Directory.Exists(folder) &&
                (File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0)
                Directory.Delete(folder, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Dispose() => http.Dispose();
}
