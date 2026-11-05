using System.Text.Json;

namespace CA05.MaHoa.App;

/// <summary>
/// Chống dò mật khẩu đăng nhập: đếm số lần sai và KHÓA TẠM (không xóa dữ liệu). Mỗi lần kiểm tra cũng được làm chậm.
/// An toàn hơn cơ chế tự hủy: gõ nhầm không làm mất tệp.
/// </summary>
internal static class LoginGuard
{
    private sealed record State(int Fails, long UntilUnix);
    private static string File => Path.Combine(AppPaths.Dir, "login.guard");

    private static State Load()
    {
        try { return JsonSerializer.Deserialize<State>(System.IO.File.ReadAllText(File)) ?? new State(0, 0); }
        catch { return new State(0, 0); }
    }
    private static void Save(State s)
    {
        try { System.IO.File.WriteAllText(File, JsonSerializer.Serialize(s)); } catch { }
    }

    /// <summary>Số giây còn bị khóa (0 nếu không bị khóa).</summary>
    public static int LockedSeconds()
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long until = Load().UntilUnix;
        return until > now ? (int)(until - now) : 0;
    }

    public static void OnWrong()
    {
        var s = Load();
        int fails = s.Fails + 1;
        long until = 0;
        if (fails >= 5)
        {
            // 5 lần sai -> khóa 30s, mỗi lần sai tiếp theo nhân đôi, tối đa 15 phút
            int seconds = Math.Min(900, 30 * (1 << Math.Min(fails - 5, 5)));
            until = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + seconds;
        }
        Save(new State(fails, until));
    }

    public static void OnSuccess() => Save(new State(0, 0));

    public static int Fails => Load().Fails;
}
