using System.Security.Cryptography;
using System.Text;
using CA05.MaHoa.Core;
using Xunit;

namespace CA05.MaHoa.Core.Tests;

public class FileTaskTests : IDisposable
{
    private readonly string _dir;
    private static readonly Argon2Params Fast = new(8 * 1024, 1, 1);
    public FileTaskTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ca05task_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Compress_then_encrypt_roundtrip_and_shrinks()
    {
        string src = Path.Combine(_dir, "tài liệu.txt");
        File.WriteAllText(src, string.Concat(Enumerable.Repeat("Nội dung lặp lại nhiều lần để nén hiệu quả. ", 5000)));
        long plain = new FileInfo(src).Length;
        string enc = Path.Combine(_dir, "a" + FileCrypto.Extension);
        FileTask.EncryptPath(src, enc, "mk", compress: true, Fast);
        Assert.True(new FileInfo(enc).Length < plain / 2, "Tệp nén+mã hóa phải nhỏ hơn nhiều so với bản gốc");

        string outDir = Path.Combine(_dir, "out");
        var r = FileTask.DecryptPath(enc, outDir, "mk");
        Assert.False(r.IsFolder);
        Assert.Equal(Codec.GZip, r.Meta.Codec);
        Assert.Equal("tài liệu.txt", r.Meta.OriginalName);
        Assert.Equal(File.ReadAllText(src), File.ReadAllText(r.OutputPath));
    }

    [Fact]
    public void Encrypt_without_compress_still_works()
    {
        string src = Path.Combine(_dir, "b.bin");
        byte[] data = RandomNumberGenerator.GetBytes(300000);
        File.WriteAllBytes(src, data);
        string enc = Path.Combine(_dir, "b" + FileCrypto.Extension);
        FileTask.EncryptPath(src, enc, "pw", compress: false, Fast);
        var r = FileTask.DecryptPath(enc, Path.Combine(_dir, "o2"), "pw");
        Assert.Equal(Codec.None, r.Meta.Codec);
        Assert.Equal(data, File.ReadAllBytes(r.OutputPath));
    }

    [Fact]
    public void Folder_packed_into_one_file_and_restored()
    {
        string folder = Path.Combine(_dir, "HoSo");
        Directory.CreateDirectory(Path.Combine(folder, "con"));
        File.WriteAllText(Path.Combine(folder, "a.txt"), "tệp A");
        File.WriteAllText(Path.Combine(folder, "con", "b.txt"), "tệp B lồng");
        File.WriteAllBytes(Path.Combine(folder, "c.bin"), RandomNumberGenerator.GetBytes(20000));

        string enc = Path.Combine(_dir, "HoSo" + FileCrypto.Extension);
        FileTask.EncryptPath(folder, enc, "mk", compress: false, Fast);

        string outDir = Path.Combine(_dir, "giaima");
        var r = FileTask.DecryptPath(enc, outDir, "mk");
        Assert.True(r.IsFolder);
        Assert.True(r.Meta.IsArchive);
        Assert.Equal("tệp A", File.ReadAllText(Path.Combine(r.OutputPath, "a.txt")));
        Assert.Equal("tệp B lồng", File.ReadAllText(Path.Combine(r.OutputPath, "con", "b.txt")));
        Assert.Equal(20000, new FileInfo(Path.Combine(r.OutputPath, "c.bin")).Length);
    }

    [Fact]
    public void Wrong_password_on_task_fails()
    {
        string src = Path.Combine(_dir, "d.txt");
        File.WriteAllText(src, "bí mật");
        string enc = Path.Combine(_dir, "d" + FileCrypto.Extension);
        FileTask.EncryptPath(src, enc, "đúng", compress: true, Fast);
        Assert.Throws<CryptoAuthException>(() => FileTask.DecryptPath(enc, Path.Combine(_dir, "x"), "sai"));
    }

    [Fact]
    public void Metadata_v2_codec_and_archive_survive_in_simple_crypto()
    {
        // Bảo đảm siêu dữ liệu v2 đọc lại đúng qua FileCrypto thuần
        string src = Path.Combine(_dir, "e.bin");
        File.WriteAllBytes(src, RandomNumberGenerator.GetBytes(100));
        string enc = Path.Combine(_dir, "e" + FileCrypto.Extension);
        var meta = new FileMetadata("ten-goc.docx", 999, DateTime.UtcNow, Codec.GZip, IsArchive: true);
        FileCrypto.EncryptFile(src, enc, "pw", Fast, storedMeta: meta);
        var got = FileCrypto.DecryptFile(enc, Path.Combine(_dir, "e.out"), "pw");
        Assert.Equal("ten-goc.docx", got.OriginalName);
        Assert.Equal(999, got.OriginalSize);
        Assert.Equal(Codec.GZip, got.Codec);
        Assert.True(got.IsArchive);
    }
}

public class SecureShredTests : IDisposable
{
    private readonly string _dir;
    public SecureShredTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ca05shred_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Wipe_removes_file()
    {
        string p = Path.Combine(_dir, "secret.txt");
        File.WriteAllText(p, "dữ liệu cần tiêu hủy");
        Assert.True(SecureShred.Wipe(p, passes: 3));
        Assert.False(File.Exists(p));
    }

    [Fact]
    public void Wipe_reports_progress_and_handles_empty()
    {
        string p = Path.Combine(_dir, "big.bin");
        File.WriteAllBytes(p, new byte[3 * (1 << 20)]);
        long last = 0, total = 0;
        Assert.True(SecureShred.Wipe(p, passes: 2, progress: (d, t) => { last = d; total = t; }));
        Assert.Equal(2L * 3 * (1 << 20), total);
        Assert.Equal(total, last);

        string empty = Path.Combine(_dir, "empty.txt");
        File.WriteAllText(empty, "");
        Assert.True(SecureShred.Wipe(empty));
        Assert.False(File.Exists(empty));
    }

    [Fact]
    public void Wipe_missing_file_is_noop()
    {
        Assert.True(SecureShred.Wipe(Path.Combine(_dir, "khongco.txt")));
    }
}
