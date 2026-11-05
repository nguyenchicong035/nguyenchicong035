using System.Security.Cryptography;
using System.Text;

namespace CA05.MaHoa.Core;

public enum PasswordStrength { RatYeu, Yeu, TrungBinh, Manh, RatManh }

/// <summary>Tạo mật khẩu ngẫu nhiên và ước lượng độ mạnh.</summary>
public static class PasswordTools
{
    private const string Lower = "abcdefghijkmnpqrstuvwxyz";          // bỏ l,o dễ nhầm
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";          // bỏ I,O
    private const string Digits = "23456789";                        // bỏ 0,1
    private const string Symbols = "!@#$%&*?-_=+";

    /// <summary>Mật khẩu ngẫu nhiên mạnh, bảo đảm có đủ các nhóm ký tự đã chọn.</summary>
    public static string Generate(int length = 20, bool upper = true, bool lower = true, bool digits = true,
        bool symbols = true)
    {
        if (length < 4) length = 4;
        var sets = new List<string>();
        if (lower) sets.Add(Lower);
        if (upper) sets.Add(Upper);
        if (digits) sets.Add(Digits);
        if (symbols) sets.Add(Symbols);
        if (sets.Count == 0) sets.Add(Lower + Upper + Digits);
        string all = string.Concat(sets);

        var chars = new char[length];
        // mỗi nhóm xuất hiện ít nhất một lần
        for (int i = 0; i < sets.Count && i < length; i++)
            chars[i] = sets[i][RandomNumberGenerator.GetInt32(sets[i].Length)];
        for (int i = sets.Count; i < length; i++)
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        // trộn Fisher–Yates bằng nguồn ngẫu nhiên an toàn
        for (int i = length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return new string(chars);
    }

    /// <summary>Ước lượng độ mạnh theo entropy (bit) – đơn giản, đủ để nhắc người dùng.</summary>
    public static (PasswordStrength level, double bits) Estimate(string password)
    {
        if (string.IsNullOrEmpty(password)) return (PasswordStrength.RatYeu, 0);
        int pool = 0;
        if (password.Any(char.IsLower)) pool += 26;
        if (password.Any(char.IsUpper)) pool += 26;
        if (password.Any(char.IsDigit)) pool += 10;
        if (password.Any(c => !char.IsLetterOrDigit(c))) pool += 32;
        if (pool == 0) pool = 26;

        // phạt ký tự lặp lại để không đánh giá quá cao "aaaaaaaa"
        int distinct = password.Distinct().Count();
        double effectiveLen = password.Length * Math.Min(1.0, (distinct + 1.0) / password.Length);
        double bits = effectiveLen * Math.Log2(pool);

        PasswordStrength level = bits switch
        {
            < 28 => PasswordStrength.RatYeu,
            < 40 => PasswordStrength.Yeu,
            < 60 => PasswordStrength.TrungBinh,
            < 80 => PasswordStrength.Manh,
            _ => PasswordStrength.RatManh,
        };
        return (level, bits);
    }

    public static string StrengthText(PasswordStrength s) => s switch
    {
        PasswordStrength.RatYeu => "Rất yếu",
        PasswordStrength.Yeu => "Yếu",
        PasswordStrength.TrungBinh => "Trung bình",
        PasswordStrength.Manh => "Mạnh",
        _ => "Rất mạnh",
    };

    /// <summary>Băm SHA-256 (hex) của mật khẩu – chỉ dùng để nhận biết trùng mật khẩu trong nhật ký, KHÔNG lưu mật khẩu.</summary>
    public static string Fingerprint(string password)
    {
        byte[] h = SHA256.HashData(Encoding.UTF8.GetBytes("ca05|" + password));
        return Convert.ToHexString(h, 0, 4);
    }
}
