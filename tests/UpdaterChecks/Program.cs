using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AuraSync;

static void Require(bool condition, string description)
{
    if (!condition) throw new Exception("FAIL: " + description);
    Console.WriteLine("PASS: " + description);
}

static async Task FailsAsync(Func<Task> action, string description)
{
    try { await action(); }
    catch (InvalidDataException) { Require(true, description); return; }
    throw new Exception("FAIL: " + description);
}

byte[] payload = Encoding.UTF8.GetBytes("test fixture, never executed");
string checksum = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
byte[] checksumBytes = Encoding.ASCII.GetBytes(checksum + "\n");
const string tag = "v3.0.1";
const string setup = "AuraSync_Setup_v3.0.1.exe";
const string root = "https://github.com/harshhh2007/AuraSync/releases/download/v3.0.1/";
string Fixture(bool prerelease = false, string versionTag = tag, bool includeChecksum = true, bool badUrl = false, bool badDigest = false)
{
    object Asset(string name, long size, string digest, string url) =>
        new { name, size, digest = "sha256:" + digest, browser_download_url = url };
    string hash = badDigest ? new string('0', 64) : checksum;
    var assets = new List<object> { Asset(setup, payload.Length, hash, badUrl ? "https://example.org/a.exe" : root + setup) };
    if (includeChecksum) assets.Add(Asset(setup + ".sha256", checksumBytes.Length, Convert.ToHexString(SHA256.HashData(checksumBytes)), root + setup + ".sha256"));
    return JsonSerializer.Serialize(new { draft = false, prerelease, tag_name = versionTag, assets });
}

var current = new Version(3, 0, 0);
Require(AuraUpdateClient.VersionFromTag("v3.0.1") == new Version(3, 0, 1), "stable version accepted");
foreach (string bad in new[] { "v3.0.1-beta", "v3.0.1.2", "v03.0.1", "v65535.0.1", "3.0.1", "v3.0.1\n" })
    Require(AuraUpdateClient.VersionFromTag(bad) == null, "invalid tag rejected");
Require(AuraUpdateClient.ParseRelease(Fixture(prerelease: true), current) == null, "prerelease ignored");
Require(AuraUpdateClient.ParseRelease(Fixture(versionTag: "v2.0.0"), current) == null, "downgrade rejected");
Require(AuraUpdateClient.ParseRelease(Fixture(), new Version(3, 0, 1)) == null, "same version ignored");
await FailsAsync(() => Task.FromResult(AuraUpdateClient.ParseRelease(Fixture(includeChecksum: false), current)), "missing checksum rejected");
await FailsAsync(() => Task.FromResult(AuraUpdateClient.ParseRelease(Fixture(badUrl: true), current)), "foreign asset rejected");
Require(AuraUpdateClient.IsTrustedDownloadUri(new Uri("https://release-assets.githubusercontent.com/a?token=x")), "GitHub release CDN accepted");
foreach (string bad in new[] { "http://github.com/x", "https://github.com.evil.test/x", "https://github.com@evil.test/x", "https://github.com:444/a", "file:///C:/test" })
    Require(!AuraUpdateClient.IsTrustedDownloadUri(new Uri(bad)), "unsafe redirect host rejected");

string tmp = Path.Combine(Path.GetTempPath(), "AuraUpdaterChecks-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tmp);
try
{
    using (var client = new AuraUpdateClient(new StubHandler(req =>
    {
        if (req.RequestUri!.Host == "api.github.com") return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Fixture()) };
        if (req.RequestUri.AbsolutePath.EndsWith(".sha256")) return Bytes(checksumBytes);
        return Bytes(payload);
    })))
    {
        AuraRelease release = (await client.CheckAsync(current, CancellationToken.None))!;
        Require(release.Version == new Version(3, 0, 1), "mocked latest stable release parsed");
        string file = await client.DownloadAsync(release, tmp, null, CancellationToken.None);
        Require(File.ReadAllBytes(file).SequenceEqual(payload), "verified file downloaded exactly");
        AuraUpdateClient.TryRemoveStage(Path.GetDirectoryName(file)!);
    }
    var parsed = AuraUpdateClient.ParseRelease(Fixture(), current)!;
    using (var client = new AuraUpdateClient(new StubHandler(req =>
    {
        if (req.RequestUri!.AbsolutePath.EndsWith(".sha256")) return Bytes(checksumBytes);
        var corrupted = payload.ToArray();
        corrupted[0] ^= 1;
        return Bytes(corrupted);
    })))
        await FailsAsync(() => client.DownloadAsync(parsed, tmp, null, CancellationToken.None), "same-size corrupt binary rejected");
    Require(!Directory.EnumerateFileSystemEntries(tmp).Any(), "corrupt staging folder removed");

    using (var client = new AuraUpdateClient(new StubHandler(req =>
    {
        if (req.RequestUri!.AbsolutePath.EndsWith(".sha256")) return Bytes(checksumBytes);
        var result = new HttpResponseMessage(HttpStatusCode.Redirect);
        result.Headers.Location = new Uri("https://example.org/not-allowed");
        return result;
    })))
        await FailsAsync(() => client.DownloadAsync(parsed, tmp, null, CancellationToken.None), "redirect rejected before external request");

    using (var client = new AuraUpdateClient(new StubHandler(req => Bytes(checksumBytes))))
        await FailsAsync(() => client.DownloadAsync(AuraUpdateClient.ParseRelease(Fixture(badDigest: true), current)!, tmp, null, CancellationToken.None), "API digest mismatch rejected");
    Require(!Directory.EnumerateFileSystemEntries(tmp).Any(), "no partial installers remain");
}
finally { Directory.Delete(tmp, recursive: true); }

Console.WriteLine("All updater checks passed. Mock payloads are never executed.");

static HttpResponseMessage Bytes(byte[] data) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(data) };

sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(respond(request));
    }
}
