using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace CA05.MaHoa.Core;

/// <summary>Kiểm tra bản phát hành công khai và tải EXE sau khi đối chiếu SHA-256 do GitHub cung cấp.</summary>
public static class ReleaseUpdates
{
    private const string Repository = "nguyenchicong035/nguyenchicong035";
    private const string ApiUrl = "https://api.github.com/repos/" + Repository + "/releases/latest";
    public const string ReleasesUrl = "https://github.com/" + Repository + "/releases/latest";
    private const long MaxDownloadBytes = 1024L * 1024 * 1024;

    public sealed record Release(Version Version, string PageUrl, string DownloadUrl, string Sha256, string FileName);

    public static async Task<Release> CheckAsync(HttpClient client, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ApiUrl);
        request.Headers.UserAgent.ParseAdd("CA05-MaHoa-Updater/1.0");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = json.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!tag.StartsWith('v') || !Version.TryParse(tag[1..], out var version) || version.Build < 0)
            throw new InvalidDataException("Phiên bản phát hành không hợp lệ.");
        string name = $"CA05_MaHoa_{tag}.exe";
        string? download = null, digest = null;
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            string assetName = asset.GetProperty("name").GetString() ?? "";
            string url = asset.GetProperty("browser_download_url").GetString() ?? "";
            if (!IsReleaseAssetUrl(url, tag, assetName)) continue;
            if (assetName == name)
            {
                download = url;
                digest = asset.TryGetProperty("digest", out var value) ? value.GetString() : null;
            }
        }
        string page = root.GetProperty("html_url").GetString() ?? "";
        if (download == null || digest == null ||
            !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ||
            digest.Length != 71 || !digest[7..].All(Uri.IsHexDigit) ||
            !Uri.TryCreate(page, UriKind.Absolute, out var pageUri) ||
            pageUri.Scheme != Uri.UriSchemeHttps || pageUri.Host != "github.com" ||
            pageUri.AbsolutePath != $"/{Repository}/releases/tag/{tag}")
            throw new InvalidDataException("Bản phát hành thiếu tệp EXE hoặc mã SHA-256 hợp lệ.");
        return new Release(version, page, download, digest[7..], name);
    }

    private static bool IsReleaseAssetUrl(string url, string tag, string name) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.Host == "github.com" &&
        uri.AbsolutePath == $"/{Repository}/releases/download/{tag}/{name}";

    public static async Task<string> DownloadAsync(HttpClient client, Release release, string directory,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(directory);
        string destination = Path.Combine(directory, release.FileName);
        string temp = Path.Combine(directory, ".ca05-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using var response = await client.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaxDownloadBytes)
                throw new InvalidDataException("Gói cập nhật quá lớn.");
            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using var sha = SHA256.Create();
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken)) != 0)
                {
                    total += read;
                    if (total > MaxDownloadBytes) throw new InvalidDataException("Gói cập nhật quá lớn.");
                    sha.TransformBlock(buffer, 0, read, null, 0);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                if (!CryptographicOperations.FixedTimeEquals(sha.Hash!, Convert.FromHexString(release.Sha256)))
                    throw new InvalidDataException("Mã SHA-256 không khớp; đã hủy tải xuống.");
            }
            for (int copy = 0; ; copy++)
            {
                string candidate = copy == 0 ? destination : Path.Combine(directory,
                    Path.GetFileNameWithoutExtension(release.FileName) + $" ({copy}).exe");
                try
                {
                    File.Move(temp, candidate);
                    return candidate;
                }
                catch (IOException) when (File.Exists(candidate)) { }
            }
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
