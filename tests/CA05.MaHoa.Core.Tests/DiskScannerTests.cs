using CA05.MaHoa.Core;
using Xunit;

namespace CA05.MaHoa.Core.Tests;

public class DiskScannerTests : IDisposable
{
    private readonly string _dir;
    public DiskScannerTests()
    {
        // KHÔNG dùng thư mục Temp của hệ điều hành: bộ quét coi mọi tệp trong thư mục temp là rác,
        // sẽ làm sai phép thử "tệp thường không phải rác".
        _dir = Path.Combine(AppContext.BaseDirectory, "ca05scan_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private void Mk(string rel, int size)
    {
        string p = Path.Combine(_dir, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, new byte[size]);
    }

    [Fact]
    public void Scan_sorts_by_size_desc_and_sums()
    {
        Mk("a.mp4", 3000);
        Mk("b.docx", 1000);
        Mk("sub/c.jpg", 2000);
        var r = DiskScanner.Scan(_dir);
        Assert.Equal(3, r.Files.Count);
        Assert.Equal(6000, r.TotalSize);
        Assert.Equal(new[] { "a.mp4", "c.jpg", "b.docx" }, r.Files.Select(f => f.Name));
    }

    [Fact]
    public void Categorizes_by_extension()
    {
        Assert.Equal(FileCategory.Video, DiskScanner.Categorize(".MP4"));
        Assert.Equal(FileCategory.HinhAnh, DiskScanner.Categorize(".png"));
        Assert.Equal(FileCategory.TaiLieu, DiskScanner.Categorize(".pdf"));
        Assert.Equal(FileCategory.Nen, DiskScanner.Categorize(".zip"));
        Assert.Equal(FileCategory.BoCaiDat, DiskScanner.Categorize(".msi"));
        Assert.Equal(FileCategory.Khac, DiskScanner.Categorize(".xyz"));
    }

    [Fact]
    public void Size_buckets()
    {
        Assert.Equal(SizeBucket.RatNho, DiskScanner.BucketOf(500 * 1024));
        Assert.Equal(SizeBucket.Nho, DiskScanner.BucketOf(5L * 1024 * 1024));
        Assert.Equal(SizeBucket.VuaPhai, DiskScanner.BucketOf(50L * 1024 * 1024));
        Assert.Equal(SizeBucket.Lon, DiskScanner.BucketOf(500L * 1024 * 1024));
        Assert.Equal(SizeBucket.RatLon, DiskScanner.BucketOf(3L * 1024 * 1024 * 1024));
    }

    [Theory]
    [InlineData(@"D:\Data\note.tmp", "note.tmp", true)]
    [InlineData(@"D:\Data\app.log", "app.log", true)]
    [InlineData(@"D:\Data\~$baocao.docx", "~$baocao.docx", true)]
    [InlineData(@"C:\Users\a\AppData\Local\Temp\x.bin", "x.bin", true)]
    [InlineData(@"D:\Cache\data.bin", "data.bin", true)]
    [InlineData(@"D:\Templates\mau.docx", "mau.docx", false)]   // "Templates" không phải "temp"
    [InlineData(@"D:\TaiLieu\keep.docx", "keep.docx", false)]
    public void JunkInfo_classifies(string path, string name, bool expected)
    {
        Assert.Equal(expected, DiskScanner.JunkInfo(path, Path.GetExtension(name), name).junk);
    }

    [Fact]
    public void Scan_flags_junk_by_extension_and_name()
    {
        Mk("note.tmp", 10);
        Mk("app.log", 20);
        Mk("~$baocao.docx", 10);
        Mk("a.jpg", 5000);
        var r = DiskScanner.Scan(_dir);
        var byName = r.Files.ToDictionary(f => f.Name);
        Assert.True(byName["note.tmp"].IsJunk);
        Assert.Equal(FileCategory.TepRac, byName["note.tmp"].Category);
        Assert.True(byName["app.log"].IsJunk);
        Assert.True(byName["~$baocao.docx"].IsJunk);
        Assert.False(byName["a.jpg"].IsJunk);
        Assert.Equal(FileCategory.HinhAnh, byName["a.jpg"].Category);
    }

    [Fact]
    public void MinSize_filter_and_extensions_list()
    {
        Mk("big.bin", 5000);
        Mk("small.bin", 100);
        Mk("a.jpg", 3000);
        var r = DiskScanner.Scan(_dir, minSize: 1000);
        Assert.Equal(2, r.Files.Count);
        Assert.DoesNotContain(r.Files, f => f.Name == "small.bin");
        Assert.Contains(".jpg", r.Extensions);
        Assert.Equal(8000, r.SizeByCategory.Values.Sum());
    }
}
