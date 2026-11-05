using System.Security.Cryptography;
using Konscious.Security.Cryptography;

namespace CA05.MaHoa.Core;

/// <summary>Tham số Argon2id – lưu trong tệp để sau này có thể tăng độ mạnh mà vẫn mở được tệp cũ.</summary>
public readonly record struct Argon2Params(int MemoryKiB, int Iterations, int Parallelism)
{
    /// <summary>Mặc định cho máy để bàn: 64 MiB bộ nhớ, 3 vòng, 2 luồng (~0,1–0,3 giây mỗi lần).</summary>
    public static readonly Argon2Params Default = new(65536, 3, 2);

    public void Validate()
    {
        if (MemoryKiB < 8 * 1024 || MemoryKiB > 4 * 1024 * 1024)
            throw new CryptoFormatException("Tham số bộ nhớ Argon2 không hợp lệ.");
        if (Iterations < 1 || Iterations > 64)
            throw new CryptoFormatException("Số vòng lặp Argon2 không hợp lệ.");
        if (Parallelism < 1 || Parallelism > 64)
            throw new CryptoFormatException("Số luồng Argon2 không hợp lệ.");
    }
}

/// <summary>Dẫn xuất khóa 256-bit từ mật khẩu bằng Argon2id.</summary>
public static class Argon2Kdf
{
    public static byte[] DeriveKey(ReadOnlySpan<char> password, byte[] salt, Argon2Params p, int keyBytes = 32)
    {
        p.Validate();
        byte[] pwd = System.Text.Encoding.UTF8.GetBytes(password.ToArray());
        try
        {
            using var argon2 = new Argon2id(pwd)
            {
                Salt = salt,
                MemorySize = p.MemoryKiB,
                Iterations = p.Iterations,
                DegreeOfParallelism = p.Parallelism,
            };
            return argon2.GetBytes(keyBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pwd);
        }
    }
}
