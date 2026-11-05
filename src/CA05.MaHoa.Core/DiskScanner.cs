namespace CA05.MaHoa.Core;

public enum FileCategory { HinhAnh, Video, AmThanh, TaiLieu, Nen, BoCaiDat, MaNguon, TepRac, Khac }

public enum SizeBucket { RatNho, Nho, VuaPhai, Lon, RatLon }

public sealed record ScannedFile(string Path, string Name, long Size, string Extension,
    FileCategory Category, bool IsJunk, string JunkReason, DateTime Modified)
{
    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? "";
    public SizeBucket Bucket => DiskScanner.BucketOf(Size);
}

public sealed record ScanResult(IReadOnlyList<ScannedFile> Files, long TotalSize, int Scanned, int Skipped)
{
    public long JunkSize => Files.Where(f => f.IsJunk).Sum(f => f.Size);
    public int JunkCount => Files.Count(f => f.IsJunk);
    public IReadOnlyDictionary<FileCategory, long> SizeByCategory =>
        Files.GroupBy(f => f.Category).ToDictionary(g => g.Key, g => g.Sum(f => f.Size));
    public IReadOnlyList<string> Extensions =>
        Files.Select(f => f.Extension).Where(e => e.Length > 0).Distinct()
             .OrderBy(e => e, StringComparer.OrdinalIgnoreCase).ToList();
}

/// <summary>
/// Quét một thư mục: liệt kê tệp kèm dung lượng, phân loại theo định dạng và theo mức dung lượng,
/// đánh dấu tệp rác (tạm, bộ đệm, nhật ký, bản sao lưu…) để dễ dọn chỗ. Chỉ đọc; không xóa gì.
/// </summary>
public static class DiskScanner
{
    public static readonly string[] ImageExt = { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".heic", ".svg", ".ico", ".raw", ".cr2", ".nef" };
    public static readonly string[] VideoExt = { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".mpg", ".mpeg", ".3gp", ".ts" };
    public static readonly string[] AudioExt = { ".mp3", ".wav", ".flac", ".aac", ".ogg", ".wma", ".m4a", ".opus", ".mid" };
    public static readonly string[] DocExt = { ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf", ".txt", ".rtf", ".odt", ".ods", ".csv", ".md", ".xps" };
    public static readonly string[] ArchiveExt = { ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso", ".cab" };
    public static readonly string[] InstallerExt = { ".exe", ".msi", ".msix", ".appx", ".apk", ".dmg", ".pkg" };
    public static readonly string[] CodeExt = { ".cs", ".c", ".cpp", ".h", ".py", ".js", ".ts", ".java", ".go", ".rs", ".php", ".html", ".css", ".json", ".xml", ".sql" };

    // Tệp rác thường gặp: an toàn để xóa nhằm giải phóng dung lượng
    public static readonly string[] JunkExt = { ".tmp", ".temp", ".log", ".bak", ".old", ".dmp", ".chk", ".cache", ".~", ".part", ".crdownload", ".download", ".err", ".dump" };
    private static readonly string[] JunkFolders = { "\\temp\\", "\\tmp\\", "\\cache\\", "\\caches\\", "\\logs\\", "\\log\\", "\\$recycle.bin\\", "\\windows\\temp\\", "\\appdata\\local\\temp\\" };

    public static SizeBucket BucketOf(long size) => size switch
    {
        < 1L * 1024 * 1024 => SizeBucket.RatNho,              // < 1 MB
        < 10L * 1024 * 1024 => SizeBucket.Nho,                // 1–10 MB
        < 100L * 1024 * 1024 => SizeBucket.VuaPhai,           // 10–100 MB
        < 1024L * 1024 * 1024 => SizeBucket.Lon,              // 100 MB – 1 GB
        _ => SizeBucket.RatLon,                               // > 1 GB
    };

    public static string BucketText(SizeBucket b) => b switch
    {
        SizeBucket.RatNho => "Dưới 1 MB",
        SizeBucket.Nho => "1 – 10 MB",
        SizeBucket.VuaPhai => "10 – 100 MB",
        SizeBucket.Lon => "100 MB – 1 GB",
        _ => "Trên 1 GB",
    };

    public static string CategoryText(FileCategory c) => c switch
    {
        FileCategory.HinhAnh => "Hình ảnh",
        FileCategory.Video => "Video",
        FileCategory.AmThanh => "Âm thanh",
        FileCategory.TaiLieu => "Tài liệu",
        FileCategory.Nen => "Tệp nén",
        FileCategory.BoCaiDat => "Bộ cài đặt",
        FileCategory.MaNguon => "Mã nguồn",
        FileCategory.TepRac => "Tệp rác",
        _ => "Khác",
    };

    public static FileCategory Categorize(string ext)
    {
        ext = ext.ToLowerInvariant();
        if (ImageExt.Contains(ext)) return FileCategory.HinhAnh;
        if (VideoExt.Contains(ext)) return FileCategory.Video;
        if (AudioExt.Contains(ext)) return FileCategory.AmThanh;
        if (DocExt.Contains(ext)) return FileCategory.TaiLieu;
        if (ArchiveExt.Contains(ext)) return FileCategory.Nen;
        if (InstallerExt.Contains(ext)) return FileCategory.BoCaiDat;
        if (CodeExt.Contains(ext)) return FileCategory.MaNguon;
        return FileCategory.Khac;
    }

    /// <summary>Tệp có phải loại rác (an toàn để xóa) không -> (đúng/sai, lý do).</summary>
    public static (bool junk, string reason) JunkInfo(string path, string ext, string name)
    {
        ext = ext.ToLowerInvariant();
        string low = path.ToLowerInvariant().Replace('/', '\\');
        if (JunkExt.Contains(ext)) return (true, $"Tệp {ext} (tạm / nhật ký / sao lưu)");
        if (name.StartsWith("~$") || name.StartsWith("~")) return (true, "Tệp tạm của ứng dụng");
        if (name.Equals("thumbs.db", StringComparison.OrdinalIgnoreCase) || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
            return (true, "Tệp hệ thống nhỏ, có thể bỏ");
        foreach (var f in JunkFolders)
            if (low.Contains(f)) return (true, "Nằm trong thư mục tạm / bộ đệm");
        return (false, "");
    }

    public static ScanResult Scan(string root, long minSize = 0, IProgress<int>? progress = null, CancellationToken token = default)
    {
        var files = new List<ScannedFile>();
        int scanned = 0, skipped = 0;
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            string dir = stack.Pop();
            string[] subs;
            try { subs = Directory.GetDirectories(dir); }
            catch { skipped++; subs = Array.Empty<string>(); }
            foreach (var s in subs)
            {
                try
                {
                    var attr = File.GetAttributes(s);
                    if ((attr & FileAttributes.ReparsePoint) != 0) continue; // tránh vòng lặp liên kết
                    stack.Push(s);
                }
                catch { skipped++; }
            }

            FileInfo[] entries;
            try { entries = new DirectoryInfo(dir).GetFiles(); }
            catch { skipped++; continue; }
            foreach (var fi in entries)
            {
                try
                {
                    scanned++;
                    if (fi.Length < minSize) continue;
                    string ext = fi.Extension;
                    var (junk, reason) = JunkInfo(fi.FullName, ext, fi.Name);
                    var cat = junk ? FileCategory.TepRac : Categorize(ext);
                    files.Add(new ScannedFile(fi.FullName, fi.Name, fi.Length, ext, cat, junk, reason, fi.LastWriteTime));
                }
                catch { skipped++; }
                if (scanned % 500 == 0) progress?.Report(scanned);
            }
        }
        progress?.Report(scanned);
        var ordered = files.OrderByDescending(f => f.Size).ToList();
        return new ScanResult(ordered, ordered.Sum(f => f.Size), scanned, skipped);
    }
}
