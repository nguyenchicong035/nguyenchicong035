using System.IO.Compression;

namespace CA05.MaHoa.Core;

/// <summary>Kết quả giải mã: đường dẫn đã tạo, thông tin tệp gốc, có phải thư mục không.</summary>
public sealed record DecryptOutcome(string OutputPath, FileMetadata Meta, bool IsFolder);

/// <summary>
/// Lớp điều phối trên FileCrypto: thêm NÉN trước khi mã hóa và đóng gói cả THƯ MỤC thành một tệp mã hóa.
/// Thứ tự đúng: nén / đóng gói trước, mã hóa sau (dữ liệu đã mã hóa không nén được).
/// </summary>
public static class FileTask
{
    private static string Temp(string dir, string tag) => Path.Combine(dir, "~ca05_" + tag + "_" + Guid.NewGuid().ToString("N") + ".tmp");

    /// <summary>Mã hóa một tệp hoặc một thư mục. compress chỉ áp dụng cho tệp đơn (thư mục luôn đóng gói .zip).</summary>
    public static void EncryptPath(string inputPath, string outputPath, ReadOnlySpan<char> password, bool compress,
        Argon2Params? kdf = null, ProgressCallback? progress = null, CancellationToken token = default)
    {
        string workDir = Path.GetDirectoryName(Path.GetFullPath(outputPath)) ?? Path.GetTempPath();
        string? temp = null;
        try
        {
            FileMetadata meta;
            string source;
            if (Directory.Exists(inputPath))
            {
                // Thư mục -> đóng gói .zip (đã nén) rồi mã hóa
                temp = Temp(workDir, "zip");
                ZipFile.CreateFromDirectory(inputPath, temp, CompressionLevel.Optimal, includeBaseDirectory: false);
                string name = new DirectoryInfo(inputPath.TrimEnd(Path.DirectorySeparatorChar)).Name;
                meta = new FileMetadata(name + ".zip", new FileInfo(temp).Length, DateTime.UtcNow, Codec.None, IsArchive: true);
                source = temp;
            }
            else
            {
                var fi = new FileInfo(inputPath);
                if (compress)
                {
                    temp = Temp(workDir, "gz");
                    using (var inS = File.OpenRead(inputPath))
                    using (var outS = File.Create(temp))
                    using (var gz = new GZipStream(outS, CompressionLevel.Optimal))
                        CopyWithCancel(inS, gz, token);
                    meta = new FileMetadata(fi.Name, fi.Length, fi.LastWriteTimeUtc, Codec.GZip, IsArchive: false);
                    source = temp;
                }
                else
                {
                    meta = new FileMetadata(fi.Name, fi.Length, fi.LastWriteTimeUtc, Codec.None, IsArchive: false);
                    source = inputPath;
                }
            }
            FileCrypto.EncryptFile(source, outputPath, password, kdf, progress: progress, token: token, storedMeta: meta);
        }
        finally
        {
            if (temp != null) TryDelete(temp);
        }
    }

    /// <summary>Giải mã vào thư mục <paramref name="outDir"/>, tự khôi phục tên gốc, giải nén / bung thư mục nếu cần.</summary>
    public static DecryptOutcome DecryptPath(string inputPath, string outDir, ReadOnlySpan<char> password,
        ProgressCallback? progress = null, CancellationToken token = default)
    {
        Directory.CreateDirectory(outDir);
        string temp = Temp(outDir, "dec");
        bool tempConsumed = false;
        try
        {
            var meta = FileCrypto.DecryptFile(inputPath, temp, password, progress, token);
            if (meta.IsArchive)
            {
                string folderName = meta.OriginalName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                    ? meta.OriginalName[..^4] : meta.OriginalName;
                string dest = UniqueDir(Path.Combine(outDir, FileCrypto.SanitizeName(folderName)));
                Directory.CreateDirectory(dest);
                ExtractSafely(temp, dest);
                return new DecryptOutcome(dest, meta, IsFolder: true);
            }
            string final = UniqueFile(Path.Combine(outDir, meta.OriginalName));
            if (meta.Codec == Codec.GZip)
            {
                using (var inS = File.OpenRead(temp))
                using (var gz = new GZipStream(inS, CompressionMode.Decompress))
                using (var outS = File.Create(final))
                    CopyWithCancel(gz, outS, token);
            }
            else
            {
                File.Move(temp, final);
                tempConsumed = true; // temp đã trở thành tệp kết quả, không được xóa
            }
            try { File.SetLastWriteTimeUtc(final, meta.ModifiedUtc); } catch { }
            return new DecryptOutcome(final, meta, IsFolder: false);
        }
        finally
        {
            if (!tempConsumed) TryDelete(temp);
        }
    }

    /// <summary>Giải nén zip, chặn lối tắt vượt ra ngoài thư mục đích (Zip Slip).</summary>
    private static void ExtractSafely(string zipPath, string destDir)
    {
        string root = Path.GetFullPath(destDir);
        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var e in zip.Entries)
        {
            string target = Path.GetFullPath(Path.Combine(root, e.FullName));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                !target.Equals(root, StringComparison.OrdinalIgnoreCase))
                continue; // bỏ mục có đường dẫn nguy hiểm
            if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\") || e.Name.Length == 0)
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            e.ExtractToFile(target, overwrite: true);
        }
    }

    private static void CopyWithCancel(Stream src, Stream dst, CancellationToken token)
    {
        byte[] buf = new byte[1 << 20];
        int n;
        while ((n = src.Read(buf, 0, buf.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            dst.Write(buf, 0, n);
        }
    }

    private static string UniqueFile(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path)!, name = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
        for (int i = 1; ; i++)
        {
            string p = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
    }

    private static string UniqueDir(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path)) return path;
        for (int i = 1; ; i++)
        {
            string p = path + $" ({i})";
            if (!Directory.Exists(p) && !File.Exists(p)) return p;
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
