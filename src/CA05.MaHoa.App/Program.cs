using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Chống gỡ lỗi: làm khó việc dịch ngược phần mềm. Thoát nhẹ nhàng, không đụng tới hệ thống.
        if (Protection.DebuggerAttached())
        {
            MessageBox.Show("Phần mềm không chạy khi đang có trình gỡ lỗi.", "CA05 Mã hóa",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 2;
        }

        ApplicationConfiguration.Initialize();

        if (args.Length > 0 && args[0] == "--selftest")
            return SelfTest(args.Length > 1 ? args[1] : null);

        using (var login = new LoginForm())
        {
            if (login.ShowDialog() != DialogResult.OK) return 0;
        }
        Application.Run(new MainForm());
        return 0;
    }

    /// <summary>
    /// Tự kiểm tra (dùng cho máy chạy thử tự động): mã hóa / giải mã một tệp tạm, tạo các cửa sổ (không hiển thị),
    /// kiểm tra tài nguyên logo/biểu tượng và DPAPI. Kết quả ghi ra tệp; mã thoát 0 = đạt.
    /// </summary>
    private static int SelfTest(string? reportPath)
    {
        var log = new List<string>();
        int fails = 0;
        void Step(string name, Action a)
        {
            try { a(); log.Add("OK   " + name); }
            catch (Exception ex) { fails++; log.Add("FAIL " + name + ": " + ex); }
        }

        string dir = Path.Combine(Path.GetTempPath(), "ca05mh_selftest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Step("Mã hóa / giải mã", () =>
        {
            string src = Path.Combine(dir, "tài liệu mật.txt");
            File.WriteAllText(src, string.Concat(Enumerable.Repeat("Nội dung thử nghiệm CA05 ", 100000)));
            FileCrypto.EncryptFile(src, src + FileCrypto.Extension, "MậtKhẩu#Thử2026");
            var meta = FileCrypto.DecryptFile(src + FileCrypto.Extension, Path.Combine(dir, "out.txt"), "MậtKhẩu#Thử2026");
            if (meta.OriginalName != "tài liệu mật.txt" || File.ReadAllText(src) != File.ReadAllText(Path.Combine(dir, "out.txt")))
                throw new Exception("Nội dung giải mã không khớp");
        });
        Step("Logo & biểu tượng", () => { if (Theme.Logo == null || Theme.AppIcon == null) throw new Exception("Thiếu tài nguyên"); });
        Step("DPAPI gắn máy", () =>
        {
            byte[] e = Protection.MachineEntropy();
            byte[] p = System.Security.Cryptography.ProtectedData.Protect(new byte[] { 1, 2, 3 }, e, System.Security.Cryptography.DataProtectionScope.CurrentUser);
            byte[] u = System.Security.Cryptography.ProtectedData.Unprotect(p, e, System.Security.Cryptography.DataProtectionScope.CurrentUser);
            if (u.Length != 3) throw new Exception("DPAPI sai");
        });
        Step("Cửa sổ đăng nhập", () => { using var f = new LoginForm(); f.CreateControl(); _ = f.Handle; });
        Step("Cửa sổ chính", () => { using var f = new MainForm(); f.CreateControl(); _ = f.Handle; });
        Step("Hộp mật khẩu / tạo mật khẩu", () =>
        {
            using var a = new PasswordPromptForm(true, 2); _ = a.Handle;
            using var b = new PasswordPromptForm(false, 1); _ = b.Handle;
            using var c = new PasswordGenForm(); _ = c.Handle;
        });
        Step("Báo cáo HTML", () =>
        {
            var h = new OperationHistory(Path.Combine(dir, "h.jsonl"));
            h.Append(new HistoryEntry { Kind = OpKind.MaHoa, FileName = "a.docx", Size = 10 });
            OperationHistory.ExportHtml(Path.Combine(dir, "bc.html"), h.ReadAll());
        });
        try { Directory.Delete(dir, true); } catch { }

        log.Add(fails == 0 ? "KET QUA: DAT" : $"KET QUA: {fails} LOI");
        if (reportPath != null) File.WriteAllLines(reportPath, log);
        return fails == 0 ? 0 : 1;
    }
}
