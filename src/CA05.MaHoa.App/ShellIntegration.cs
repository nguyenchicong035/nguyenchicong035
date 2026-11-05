using Microsoft.Win32;

namespace CA05.MaHoa.App;

/// <summary>Thêm / gỡ mục "Mã hóa bằng CA05" vào menu chuột phải (chỉ cho tài khoản hiện tại – HKCU, không cần Administrator).</summary>
internal static class ShellIntegration
{
    private const string FileKey = @"Software\Classes\*\shell\CA05MaHoa";
    private const string FolderKey = @"Software\Classes\Directory\shell\CA05MaHoa";

    public static bool IsInstalled()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(FileKey); return k != null; }
        catch { return false; }
    }

    public static void Install()
    {
        string exe = Environment.ProcessPath ?? Application.ExecutablePath;
        Add(FileKey, exe);
        Add(FolderKey, exe);
    }

    private static void Add(string key, string exe)
    {
        using var k = Registry.CurrentUser.CreateSubKey(key);
        k.SetValue("", "Mã hóa bằng CA05");
        k.SetValue("Icon", exe + ",0");
        using var c = k.CreateSubKey("command");
        c.SetValue("", $"\"{exe}\" \"%1\"");
    }

    public static void Uninstall()
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(FileKey, false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(FolderKey, false); } catch { }
    }
}
