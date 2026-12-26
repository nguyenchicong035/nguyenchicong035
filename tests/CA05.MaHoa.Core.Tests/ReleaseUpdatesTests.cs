using System.Net;
using System.Security.Cryptography;
using System.Text;
using CA05.MaHoa.Core;
using Xunit;

namespace CA05.MaHoa.Core.Tests;

public class ReleaseUpdatesTests
{
    private const string Base = "https://github.com/nguyenchicong035/nguyenchicong035/releases";
    private const string Name = "CA05_MaHoa_v1.2.0.zip";
    private static string Json(string archiveUrl) => $$"""
        {"tag_name":"v1.2.0","html_url":"{{Base}}/tag/v1.2.0","assets":[
          {"name":"{{Name}}","browser_download_url":"{{archiveUrl}}"},
          {"name":"{{Name}}.sha256","browser_download_url":"{{Base}}/download/v1.2.0/{{Name}}.sha256"}]}
        """;

    [Fact]
    public async Task CheckOnlyAcceptsExpectedReleaseAssets()
    {
        using var client = Client(_ => Json(Base + "/download/v1.2.0/" + Name));
        var release = await ReleaseUpdates.CheckAsync(client);
        Assert.Equal(new Version(1, 2, 0), release.Version);
        Assert.Equal(Name, release.ArchiveName);
    }

    [Fact]
    public async Task CheckRejectsUntrustedAssetUrls()
    {
        using var client = Client(_ => Json("https://example.org/" + Name));
        await Assert.ThrowsAsync<InvalidDataException>(() => ReleaseUpdates.CheckAsync(client));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DownloadOnlyKeepsVerifiedArchive(bool correctHash)
    {
        byte[] archive = Encoding.UTF8.GetBytes("test archive contents");
        string digest = Convert.ToHexString(SHA256.HashData(correctHash ? archive : Encoding.UTF8.GetBytes("wrong")));
        using var client = Client(uri => uri.AbsolutePath.EndsWith(".sha256") ? digest + "  " + Name : archive);
        string dir = Path.Combine(Path.GetTempPath(), "ca05-update-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var release = new ReleaseUpdates.Release(new Version(1, 2, 0), Base + "/tag/v1.2.0",
                Base + "/download/v1.2.0/" + Name, Base + "/download/v1.2.0/" + Name + ".sha256", Name);
            if (correctHash)
            {
                string path = await ReleaseUpdates.DownloadAsync(client, release, dir);
                Assert.Equal(archive, await File.ReadAllBytesAsync(path));
            }
            else
            {
                await Assert.ThrowsAsync<InvalidDataException>(() => ReleaseUpdates.DownloadAsync(client, release, dir));
                Assert.Empty(Directory.GetFiles(dir));
            }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task DownloadDoesNotOverwriteExistingArchive()
    {
        byte[] archive = Encoding.UTF8.GetBytes("new package");
        string digest = Convert.ToHexString(SHA256.HashData(archive));
        using var client = Client(uri => uri.AbsolutePath.EndsWith(".sha256") ? digest : archive);
        string dir = Path.Combine(Path.GetTempPath(), "ca05-update-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string original = Path.Combine(dir, Name);
            await File.WriteAllTextAsync(original, "previous download");
            var release = new ReleaseUpdates.Release(new Version(1, 2, 0), Base + "/tag/v1.2.0",
                Base + "/download/v1.2.0/" + Name, Base + "/download/v1.2.0/" + Name + ".sha256", Name);
            string path = await ReleaseUpdates.DownloadAsync(client, release, dir);
            Assert.NotEqual(original, path);
            Assert.Equal("previous download", await File.ReadAllTextAsync(original));
            Assert.Equal(archive, await File.ReadAllBytesAsync(path));
        }
        finally { Directory.Delete(dir, true); }
    }

    private static HttpClient Client(Func<Uri, object> response) => new(new StubHandler(response));

    private sealed class StubHandler(Func<Uri, object> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            object result = response(request.RequestUri!);
            var content = result is byte[] bytes ? new ByteArrayContent(bytes) : new StringContent((string)result);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
