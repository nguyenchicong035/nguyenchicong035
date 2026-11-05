using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace CA05.MaHoa.App;

/// <summary>Đường dẫn lưu cấu hình, nhật ký của phần mềm (theo tài khoản Windows trên máy này).</summary>
internal static class AppPaths
{
    public static string Dir
    {
        get
        {
            string b = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string d = Path.Combine(b, "CA05_MaHoa");
            Directory.CreateDirectory(d);
            return d;
        }
    }

    public static string Config => Path.Combine(Dir, "config.dat");
    public static string History => Path.Combine(Dir, "lichsu.jsonl");

    public static string ReportsDir
    {
        get
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CA05_MaHoa");
            Directory.CreateDirectory(d);
            return d;
        }
    }
}

/// <summary>
/// Bảo vệ phần mềm (bản thân ứng dụng của tác giả): chống gỡ lỗi để làm khó việc dịch ngược, và lấy "dấu máy"
/// để gắn mật khẩu đăng nhập với máy. Không can thiệp gì vào hệ thống của người dùng.
/// </summary>
internal static class Protection
{
    [DllImport("kernel32.dll")] private static extern bool IsDebuggerPresent();
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CheckRemoteDebuggerPresent(IntPtr hProcess, ref bool pbDebuggerPresent);
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();

    /// <summary>Có trình gỡ lỗi đang bám vào tiến trình không (dùng để từ chối chạy khi bị soi mã).</summary>
    public static bool DebuggerAttached()
    {
        try
        {
            if (System.Diagnostics.Debugger.IsAttached || IsDebuggerPresent()) return true;
            bool remote = false;
            if (CheckRemoteDebuggerPresent(GetCurrentProcess(), ref remote) && remote) return true;
        }
        catch { /* bỏ qua */ }
        return false;
    }

    /// <summary>Dấu máy (ổn định theo máy + tài khoản) để trộn vào DPAPI, giúp cấu hình không dùng được ở máy khác.</summary>
    public static byte[] MachineEntropy()
    {
        string guid = "";
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            guid = k?.GetValue("MachineGuid") as string ?? "";
        }
        catch { /* bỏ qua */ }
        string seed = "CA05-MaHoa|" + guid + "|" + Environment.MachineName + "|" + Environment.UserName;
        return SHA256.HashData(Encoding.UTF8.GetBytes(seed));
    }
}
