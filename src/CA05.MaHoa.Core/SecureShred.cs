using System.Security.Cryptography;

namespace CA05.MaHoa.Core;

/// <summary>
/// Xóa an toàn: ghi đè dữ liệu lên tệp nhiều lượt rồi xóa, để khó khôi phục.
/// Lưu ý: trên ổ SSD / USB flash, việc ghi đè KHÔNG bảo đảm tuyệt đối do cơ chế cân bằng hao mòn (wear-leveling).
/// </summary>
public static class SecureShred
{
    /// <summary>Ghi đè rồi xóa tệp. passes = số lượt ghi đè (mặc định 3). Trả về true nếu tệp đã bị xóa.</summary>
    public static bool Wipe(string path, int passes = 3, ProgressCallback? progress = null, CancellationToken token = default)
    {
        if (!File.Exists(path)) return true;
        if (passes < 1) passes = 1;
        long length;
        try
        {
            var fi = new FileInfo(path) { Attributes = FileAttributes.Normal };
            length = fi.Length;
        }
        catch { length = 0; }

        if (length > 0)
        {
            const int buf = 1 << 20;
            byte[] block = new byte[(int)Math.Min(buf, length)];
            long totalWork = (long)passes * length;
            long done = 0;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
            for (int pass = 0; pass < passes; pass++)
            {
                token.ThrowIfCancellationRequested();
                fs.Position = 0;
                long remaining = length;
                // Lượt cuối ghi số 0; các lượt trước ghi dữ liệu ngẫu nhiên
                bool zeros = pass == passes - 1;
                while (remaining > 0)
                {
                    int n = (int)Math.Min(block.Length, remaining);
                    if (zeros) Array.Clear(block, 0, n); else RandomNumberGenerator.Fill(block.AsSpan(0, n));
                    fs.Write(block, 0, n);
                    remaining -= n;
                    done += n;
                    progress?.Invoke(done, totalWork);
                }
                fs.Flush(true); // ép ghi xuống đĩa trước lượt sau
            }
        }

        try
        {
            // Đổi tên ngẫu nhiên vài lần để xóa cả tên tệp khỏi bảng thư mục, rồi xóa
            string dir = Path.GetDirectoryName(path) ?? ".";
            string current = path;
            for (int i = 0; i < 3; i++)
            {
                string next = Path.Combine(dir, Guid.NewGuid().ToString("N"));
                File.Move(current, next);
                current = next;
            }
            File.Delete(current);
            return true;
        }
        catch
        {
            try { File.Delete(path); return !File.Exists(path); } catch { return false; }
        }
    }
}
