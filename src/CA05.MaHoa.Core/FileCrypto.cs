using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace CA05.MaHoa.Core;

/// <summary>Cách dữ liệu được tiền xử lý trước khi mã hóa.</summary>
public enum Codec : byte { None = 0, GZip = 1 }

/// <summary>
/// Thông tin tệp gốc lưu kèm trong tệp mã hóa.
/// Codec: nội dung đã nén hay chưa. IsArchive: đây là một thư mục được đóng gói .zip.
/// </summary>
public sealed record FileMetadata(string OriginalName, long OriginalSize, DateTime ModifiedUtc,
    Codec Codec = Codec.None, bool IsArchive = false);

/// <summary>Báo tiến độ (đã xử lý / tổng số byte).</summary>
public delegate void ProgressCallback(long processed, long total);

/// <summary>
/// Mã hóa / giải mã tệp theo cấu trúc dòng (STREAM) với AES-256-GCM và khóa dẫn xuất Argon2id.
///
/// Cấu trúc tệp .ca05enc:
///   [Magic 8B "CA05ENC" + 0x01][flags 1B][kdf 1B=1(argon2id)]
///   [memKiB u32][iters u32][parallelism 1B][salt 16B][noncePrefix 7B][chunkSize u32]
///   (phần đầu được xác thực kèm khối 0)
///   Khối 0  : siêu dữ liệu (tên gốc, dung lượng, thời gian) – nonce bộ đếm 0
///   Khối 1..: nội dung tệp theo từng khối chunkSize – nonce bộ đếm tăng dần
/// Mỗi khối: [plaintextLen u32][ciphertext len B][tag 16B]. Khối cuối gắn cờ "last" trong nonce
/// để chống cắt cụt; bộ đếm chống đảo thứ tự; noncePrefix ngẫu nhiên mỗi tệp chống trùng.
/// </summary>
public static class FileCrypto
{
    public const string Extension = ".ca05enc";
    private static readonly byte[] Magic = "CA05ENC"u8.ToArray();
    private const byte FormatVersion = 1;
    private const byte KdfArgon2id = 1;
    private const int TagSize = 16;
    private const int NoncePrefixSize = 7;
    private const int NonceSize = 12;
    private const int SaltSize = 16;
    private const int DefaultChunkSize = 1 << 20; // 1 MiB
    private const int HeaderSize = 8 + 1 + 1 + 4 + 4 + 1 + SaltSize + NoncePrefixSize + 4; // = 45

    // -------------------------------------------------------------------- Mã hóa
    /// <summary>
    /// Mã hóa tệp <paramref name="inputPath"/>. Nếu <paramref name="storedMeta"/> được truyền thì dùng nó làm siêu
    /// dữ liệu lưu trong tệp (tên gốc, dung lượng gốc, codec, cờ thư mục) – dùng khi tệp đầu vào đã được nén / đóng gói
    /// sẵn ở một tệp tạm.
    /// </summary>
    public static void EncryptFile(string inputPath, string outputPath, ReadOnlySpan<char> password,
        Argon2Params? kdf = null, int chunkSize = DefaultChunkSize, ProgressCallback? progress = null,
        CancellationToken token = default, FileMetadata? storedMeta = null)
    {
        if (chunkSize < 4096 || chunkSize > 64 << 20)
            throw new ArgumentOutOfRangeException(nameof(chunkSize));
        var p = kdf ?? Argon2Params.Default;
        var info = new FileInfo(inputPath);
        long total = info.Length;

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] prefix = RandomNumberGenerator.GetBytes(NoncePrefixSize);
        byte[] header = BuildHeader(p, salt, prefix, chunkSize);
        byte[] key = Argon2Kdf.DeriveKey(password, salt, p);

        using var outStream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        try
        {
            outStream.Write(header);
            using var aes = new AesGcm(key, TagSize);

            byte[] meta = storedMeta != null ? BuildMetadata(storedMeta) : BuildMetadata(info);
            bool empty = total == 0;
            WriteChunk(outStream, aes, prefix, 0, meta, last: empty, aad: header);

            if (!empty)
            {
                using var inStream = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                byte[] buffer = new byte[chunkSize];
                long counter = 1;
                long done = 0;
                int n;
                while ((n = ReadFull(inStream, buffer)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    done += n;
                    bool last = done >= total; // khối cuối khi đã đọc hết
                    if (counter == uint.MaxValue && !last)
                        throw new CryptoFormatException("Tệp quá lớn để mã hóa.");
                    WriteChunk(outStream, aes, prefix, counter++, buffer.AsSpan(0, n), last, aad: ReadOnlySpan<byte>.Empty);
                    progress?.Invoke(done, total);
                }
            }
            else
            {
                progress?.Invoke(0, 0);
            }
        }
        catch
        {
            outStream.Dispose();
            TryDelete(outputPath);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    // -------------------------------------------------------------------- Giải mã
    public static FileMetadata DecryptFile(string inputPath, string outputPath, ReadOnlySpan<char> password,
        ProgressCallback? progress = null, CancellationToken token = default)
    {
        using var inStream = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var (p, salt, prefix, chunkSize, header) = ReadHeader(inStream);
        byte[] key = Argon2Kdf.DeriveKey(password, salt, p);

        using var outStream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        try
        {
            using var aes = new AesGcm(key, TagSize);
            long counter = 0;

            var (metaBytes, metaLast) = ReadChunk(inStream, aes, prefix, counter++, aad: header, chunkSize);
            FileMetadata meta = ParseMetadata(metaBytes);
            long total = meta.OriginalSize;
            long done = 0;

            if (!metaLast)
            {
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    var (plain, last) = ReadChunk(inStream, aes, prefix, counter++, ReadOnlySpan<byte>.Empty, chunkSize);
                    outStream.Write(plain);
                    done += plain.Length;
                    progress?.Invoke(done, total);
                    if (last) break;
                }
            }
            else
            {
                progress?.Invoke(0, 0);
            }

            // Không so dung lượng với OriginalSize: khi nén/đóng gói số byte thật khác kích thước gốc.
            // Tính toàn vẹn & chống cắt cụt đã do AES-GCM + cờ "khối cuối" trong nonce bảo đảm.
            _ = done;
            return meta;
        }
        catch
        {
            outStream.Dispose();
            TryDelete(outputPath);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    /// <summary>Kiểm tra một tệp có phải định dạng CA05ENC không (đọc phần đầu, không cần mật khẩu).</summary>
    public static bool IsEncryptedFile(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> m = stackalloc byte[8];
            if (ReadFull(fs, m) < 8) return false;
            return m[..7].SequenceEqual(Magic) && m[7] == FormatVersion;
        }
        catch { return false; }
    }

    // -------------------------------------------------------------------- phần đầu & siêu dữ liệu
    private static byte[] BuildHeader(Argon2Params p, byte[] salt, byte[] prefix, int chunkSize)
    {
        var h = new byte[HeaderSize];
        var s = h.AsSpan();
        Magic.CopyTo(s);
        s[7] = FormatVersion;
        s[8] = 0; // flags
        s[9] = KdfArgon2id;
        BinaryPrimitives.WriteUInt32LittleEndian(s.Slice(10, 4), (uint)p.MemoryKiB);
        BinaryPrimitives.WriteUInt32LittleEndian(s.Slice(14, 4), (uint)p.Iterations);
        s[18] = (byte)p.Parallelism;
        salt.CopyTo(s.Slice(19, SaltSize));
        prefix.CopyTo(s.Slice(35, NoncePrefixSize));
        BinaryPrimitives.WriteUInt32LittleEndian(s.Slice(42, 4), (uint)chunkSize);
        return h;
    }

    private static (Argon2Params, byte[] salt, byte[] prefix, int chunkSize, byte[] header) ReadHeader(Stream s)
    {
        var h = new byte[HeaderSize];
        if (ReadFull(s, h) < HeaderSize)
            throw new CryptoFormatException("Không phải tệp đã mã hóa (thiếu phần đầu).");
        if (!h.AsSpan(0, 7).SequenceEqual(Magic))
            throw new CryptoFormatException("Không phải tệp đã mã hóa CA05 (sai định danh).");
        if (h[7] != FormatVersion)
            throw new CryptoFormatException($"Phiên bản định dạng {h[7]} không được hỗ trợ.");
        if (h[9] != KdfArgon2id)
            throw new CryptoFormatException("Hàm dẫn xuất khóa không được hỗ trợ.");
        int mem = (int)BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(10, 4));
        int iters = (int)BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(14, 4));
        int par = h[18];
        byte[] salt = h[19..35];
        byte[] prefix = h[35..42];
        int chunk = (int)BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(42, 4));
        if (chunk < 4096 || chunk > 64 << 20)
            throw new CryptoFormatException("Kích thước khối không hợp lệ.");
        var p = new Argon2Params(mem, iters, par);
        p.Validate();
        return (p, salt, prefix, chunk, h);
    }

    private const byte MetaVersion = 2;

    private static byte[] BuildMetadata(FileInfo info) =>
        BuildMetadata(new FileMetadata(info.Name, info.Length, info.LastWriteTimeUtc));

    private static byte[] BuildMetadata(FileMetadata meta)
    {
        byte[] name = Encoding.UTF8.GetBytes(meta.OriginalName);
        if (name.Length > ushort.MaxValue) name = name[..ushort.MaxValue];
        var ms = new MemoryStream();
        ms.WriteByte(MetaVersion);
        Span<byte> tmp = stackalloc byte[8];
        BinaryPrimitives.WriteUInt16LittleEndian(tmp, (ushort)name.Length);
        ms.Write(tmp[..2]);
        ms.Write(name);
        BinaryPrimitives.WriteInt64LittleEndian(tmp, meta.OriginalSize);
        ms.Write(tmp);
        DateTime mt = meta.ModifiedUtc.Kind == DateTimeKind.Utc ? meta.ModifiedUtc : meta.ModifiedUtc.ToUniversalTime();
        BinaryPrimitives.WriteInt64LittleEndian(tmp, mt.ToFileTimeUtc());
        ms.Write(tmp);
        ms.WriteByte((byte)meta.Codec);                 // v2
        ms.WriteByte((byte)(meta.IsArchive ? 1 : 0));   // v2
        return ms.ToArray();
    }

    private static FileMetadata ParseMetadata(byte[] m)
    {
        try
        {
            var s = m.AsSpan();
            if (s.Length < 1 + 2 || (s[0] != 1 && s[0] != 2)) throw new CryptoAuthException("Siêu dữ liệu không hợp lệ.");
            byte ver = s[0];
            int nameLen = BinaryPrimitives.ReadUInt16LittleEndian(s.Slice(1, 2));
            int pos = 3;
            string name = Encoding.UTF8.GetString(s.Slice(pos, nameLen));
            pos += nameLen;
            long size = BinaryPrimitives.ReadInt64LittleEndian(s.Slice(pos, 8)); pos += 8;
            long ticks = BinaryPrimitives.ReadInt64LittleEndian(s.Slice(pos, 8)); pos += 8;
            DateTime mtime;
            try { mtime = DateTime.FromFileTimeUtc(ticks); } catch { mtime = DateTime.UtcNow; }
            Codec codec = Codec.None;
            bool archive = false;
            if (ver >= 2 && pos + 2 <= s.Length)
            {
                codec = s[pos] == (byte)Codec.GZip ? Codec.GZip : Codec.None;
                archive = s[pos + 1] == 1;
            }
            return new FileMetadata(SanitizeName(name), size, mtime, codec, archive);
        }
        catch (CryptoAuthException) { throw; }
        catch { throw new CryptoAuthException("Không đọc được thông tin tệp gốc."); }
    }

    /// <summary>Bỏ thành phần thư mục để tránh tệp mã hóa ác ý ghi ra ngoài thư mục đích.</summary>
    public static string SanitizeName(string name)
    {
        name = name.Replace('\\', '/');
        int slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Trim().TrimStart('.');
        return string.IsNullOrWhiteSpace(name) ? "tep_giai_ma" : name;
    }

    // -------------------------------------------------------------------- khối GCM
    private static void WriteChunk(Stream outS, AesGcm aes, byte[] prefix, long counter, ReadOnlySpan<byte> plain,
        bool last, ReadOnlySpan<byte> aad)
    {
        Span<byte> nonce = stackalloc byte[NonceSize];
        BuildNonce(nonce, prefix, counter, last);
        byte[] cipher = new byte[plain.Length];
        Span<byte> tag = stackalloc byte[TagSize];
        aes.Encrypt(nonce, plain, cipher, tag, aad);
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(len, (uint)plain.Length);
        outS.Write(len);
        outS.Write(cipher);
        outS.Write(tag);
    }

    private static (byte[] plain, bool last) ReadChunk(Stream inS, AesGcm aes, byte[] prefix, long counter,
        ReadOnlySpan<byte> aad, int chunkSize)
    {
        Span<byte> len = stackalloc byte[4];
        if (ReadFull(inS, len) < 4)
            throw new CryptoAuthException("Tệp bị cắt cụt hoặc hỏng.");
        uint plainLen = BinaryPrimitives.ReadUInt32LittleEndian(len);
        if (plainLen > (uint)chunkSize)
            throw new CryptoAuthException("Khối dữ liệu không hợp lệ (có thể bị sửa đổi).");
        byte[] cipher = new byte[plainLen];
        Span<byte> tag = stackalloc byte[TagSize];
        if (ReadFull(inS, cipher) < cipher.Length || ReadFull(inS, tag) < TagSize)
            throw new CryptoAuthException("Tệp bị cắt cụt hoặc hỏng.");

        bool last = !HasMore(inS);
        byte[] plain = new byte[plainLen];
        try
        {
            Span<byte> nonce = stackalloc byte[NonceSize];
            BuildNonce(nonce, prefix, counter, last);
            aes.Decrypt(nonce, cipher, tag, plain, aad);
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new CryptoAuthException("Sai mật khẩu, hoặc tệp đã bị sửa đổi / hỏng.");
        }
        return (plain, last);
    }

    private static void BuildNonce(Span<byte> nonce, byte[] prefix, long counter, bool last)
    {
        prefix.CopyTo(nonce);
        BinaryPrimitives.WriteUInt32BigEndian(nonce.Slice(NoncePrefixSize, 4), (uint)counter);
        nonce[NonceSize - 1] = last ? (byte)1 : (byte)0;
    }

    // -------------------------------------------------------------------- tiện ích luồng
    private static int ReadFull(Stream s, Span<byte> buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = s.Read(buffer[total..]);
            if (n == 0) break;
            total += n;
        }
        return total;
    }

    private static bool HasMore(Stream s)
    {
        if (s.CanSeek) return s.Position < s.Length;
        int b = s.ReadByte();
        if (b < 0) return false;
        s.Seek(-1, SeekOrigin.Current);
        return true;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* bỏ qua */ }
    }
}
