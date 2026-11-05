using System.Security.Cryptography;
using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>
/// Mật khẩu đăng nhập phần mềm. Lưu bộ xác minh Argon2id (không lưu mật khẩu), bọc thêm DPAPI gắn với máy +
/// tài khoản Windows: chép tệp cấu hình sang máy khác sẽ không mở được, phải đặt lại mật khẩu trên máy đó.
/// </summary>
internal static class MasterPassword
{
    private const byte Version = 1;
    private static readonly Argon2Params Kdf = new(65536, 3, 2);

    public static bool IsConfigured => File.Exists(AppPaths.Config) && new FileInfo(AppPaths.Config).Length > 0;

    public static void Set(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] verifier = Argon2Kdf.DeriveKey(password, salt, Kdf, 32);
        byte[] blob = new byte[1 + 16 + 32];
        blob[0] = Version;
        salt.CopyTo(blob, 1);
        verifier.CopyTo(blob, 17);
        byte[] prot = ProtectedData.Protect(blob, Protection.MachineEntropy(), DataProtectionScope.CurrentUser);
        File.WriteAllBytes(AppPaths.Config, prot);
        CryptographicOperations.ZeroMemory(verifier);
        CryptographicOperations.ZeroMemory(blob);
    }

    public enum Result { Ok, Wrong, NotOnThisMachine }

    public static Result Verify(string password)
    {
        byte[] blob;
        try
        {
            byte[] prot = File.ReadAllBytes(AppPaths.Config);
            blob = ProtectedData.Unprotect(prot, Protection.MachineEntropy(), DataProtectionScope.CurrentUser);
        }
        catch
        {
            // Giải mã DPAPI thất bại = cấu hình của máy/tài khoản khác
            return Result.NotOnThisMachine;
        }
        try
        {
            if (blob.Length < 1 + 16 + 32 || blob[0] != Version) return Result.NotOnThisMachine;
            byte[] salt = blob[1..17];
            byte[] stored = blob[17..49];
            byte[] got = Argon2Kdf.DeriveKey(password, salt, Kdf, 32);
            bool ok = CryptographicOperations.FixedTimeEquals(got, stored);
            CryptographicOperations.ZeroMemory(got);
            return ok ? Result.Ok : Result.Wrong;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(blob);
        }
    }

    public static bool Change(string oldPassword, string newPassword)
    {
        if (Verify(oldPassword) != Result.Ok) return false;
        Set(newPassword);
        return true;
    }

    /// <summary>Xóa cấu hình đăng nhập trên máy này (để đặt lại mật khẩu mới).</summary>
    public static void Reset()
    {
        try { if (File.Exists(AppPaths.Config)) File.Delete(AppPaths.Config); } catch { }
    }
}
