using System.Security.Cryptography;
using CA05.MaHoa.Core;
using Xunit;

namespace CA05.MaHoa.Core.Tests;

public class FileCryptoTests : IDisposable
{
    private readonly string _dir;
    // Argon2 nhẹ để kiểm thử chạy nhanh (bản dùng thật mạnh hơn nhiều)
    private static readonly Argon2Params Fast = new(8 * 1024, 1, 1);

    public FileCryptoTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ca05mh_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private string Write(string name, byte[] data)
    {
        string p = Path.Combine(_dir, name);
        File.WriteAllBytes(p, data);
        return p;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4096)]
    [InlineData(1 << 20)]            // đúng một khối
    [InlineData((1 << 20) + 123)]    // hơn một khối
    [InlineData(5 * (1 << 20) + 77)] // nhiều khối
    public void Roundtrip_restores_exact_bytes(int size)
    {
        byte[] data = RandomNumberGenerator.GetBytes(size);
        string input = Write("tai lieu mật.docx", data);
        string enc = input + FileCrypto.Extension;
        string dec = Path.Combine(_dir, "giaima.bin");

        FileCrypto.EncryptFile(input, enc, "MậtKhẩu#2026", Fast);
        Assert.True(FileCrypto.IsEncryptedFile(enc));
        Assert.False(FileCrypto.IsEncryptedFile(input));

        var meta = FileCrypto.DecryptFile(enc, dec, "MậtKhẩu#2026");
        Assert.Equal("tai lieu mật.docx", meta.OriginalName);
        Assert.Equal(size, meta.OriginalSize);
        Assert.Equal(data, File.ReadAllBytes(dec));
    }

    [Fact]
    public void Wrong_password_fails_and_leaves_no_output()
    {
        string input = Write("a.txt", RandomNumberGenerator.GetBytes(10000));
        string enc = input + FileCrypto.Extension;
        string dec = Path.Combine(_dir, "out.bin");
        FileCrypto.EncryptFile(input, enc, "đúng-mật-khẩu", Fast);

        Assert.Throws<CryptoAuthException>(() => FileCrypto.DecryptFile(enc, dec, "sai-mật-khẩu"));
        Assert.False(File.Exists(dec)); // không để lại tệp rác khi sai mật khẩu
    }

    [Fact]
    public void Tampered_ciphertext_is_detected()
    {
        string input = Write("b.txt", RandomNumberGenerator.GetBytes(50000));
        string enc = input + FileCrypto.Extension;
        FileCrypto.EncryptFile(input, enc, "pw", Fast);

        byte[] c = File.ReadAllBytes(enc);
        c[^20] ^= 0xFF;                 // sửa một byte trong khối cuối
        File.WriteAllBytes(enc, c);

        Assert.Throws<CryptoAuthException>(() => FileCrypto.DecryptFile(enc, Path.Combine(_dir, "o.bin"), "pw"));
    }

    [Fact]
    public void Truncated_file_is_detected()
    {
        string input = Write("c.bin", RandomNumberGenerator.GetBytes(3 * (1 << 20)));
        string enc = input + FileCrypto.Extension;
        FileCrypto.EncryptFile(input, enc, "pw", Fast);

        byte[] c = File.ReadAllBytes(enc);
        File.WriteAllBytes(enc, c[..(c.Length - 40000)]); // cắt cụt -> mất cờ khối cuối
        Assert.ThrowsAny<Exception>(() => FileCrypto.DecryptFile(enc, Path.Combine(_dir, "o.bin"), "pw"));
    }

    [Fact]
    public void Each_encryption_uses_fresh_salt_and_nonce()
    {
        string input = Write("d.txt", RandomNumberGenerator.GetBytes(1000));
        string e1 = Path.Combine(_dir, "1" + FileCrypto.Extension);
        string e2 = Path.Combine(_dir, "2" + FileCrypto.Extension);
        FileCrypto.EncryptFile(input, e1, "pw", Fast);
        FileCrypto.EncryptFile(input, e2, "pw", Fast);
        Assert.NotEqual(File.ReadAllBytes(e1), File.ReadAllBytes(e2)); // không lộ việc hai tệp giống nhau
    }

    [Fact]
    public void Progress_reports_total()
    {
        string input = Write("e.bin", RandomNumberGenerator.GetBytes(2 * (1 << 20) + 5));
        string enc = Path.Combine(_dir, "e" + FileCrypto.Extension);
        long last = 0, total = 0;
        FileCrypto.EncryptFile(input, enc, "pw", Fast, progress: (d, t) => { last = d; total = t; });
        Assert.Equal(2 * (1 << 20) + 5, total);
        Assert.Equal(total, last);
    }

    [Fact]
    public void Sanitize_name_strips_path_traversal()
    {
        Assert.Equal("evil.txt", FileCrypto.SanitizeName("../../evil.txt"));
        Assert.Equal("evil.txt", FileCrypto.SanitizeName(@"C:\Windows\evil.txt"));
        Assert.Equal("tep_giai_ma", FileCrypto.SanitizeName("..."));
    }

    [Fact]
    public void Not_an_encrypted_file_throws_format()
    {
        string input = Write("plain.txt", RandomNumberGenerator.GetBytes(100));
        Assert.Throws<CryptoFormatException>(() =>
            FileCrypto.DecryptFile(input, Path.Combine(_dir, "o"), "pw"));
    }
}
