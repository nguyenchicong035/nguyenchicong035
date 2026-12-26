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

        // Tham số là đường dẫn (từ menu chuột phải) -> mở app và mã hóa ngay các mục đó
        string[] initial = args.Where(a => !a.StartsWith("--") && (File.Exists(a) || Directory.Exists(a))).ToArray();

        using (var login = new LoginForm())
        {
            if (login.ShowDialog() != DialogResult.OK) return 0;
        }
        Application.Run(new MainForm(initial));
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
        Step("Nén + đóng gói thư mục + xóa an toàn", () =>
        {
            string f1 = Path.Combine(dir, "doc.txt");
            File.WriteAllText(f1, string.Concat(Enumerable.Repeat("Lặp lại để nén. ", 20000)));
            FileTask.EncryptPath(f1, Path.Combine(dir, "c" + FileCrypto.Extension), "pw", compress: true);
            var r1 = FileTask.DecryptPath(Path.Combine(dir, "c" + FileCrypto.Extension), Path.Combine(dir, "o1"), "pw");
            if (r1.Meta.Codec != Codec.GZip || File.ReadAllText(f1) != File.ReadAllText(r1.OutputPath)) throw new Exception("Nén sai");

            string fold = Path.Combine(dir, "HoSo");
            Directory.CreateDirectory(fold);
            File.WriteAllText(Path.Combine(fold, "a.txt"), "A");
            FileTask.EncryptPath(fold, Path.Combine(dir, "f" + FileCrypto.Extension), "pw", compress: false);
            var r2 = FileTask.DecryptPath(Path.Combine(dir, "f" + FileCrypto.Extension), Path.Combine(dir, "o2"), "pw");
            if (!r2.IsFolder || File.ReadAllText(Path.Combine(r2.OutputPath, "a.txt")) != "A") throw new Exception("Đóng gói thư mục sai");

            string toWipe = Path.Combine(dir, "wipe.bin");
            File.WriteAllBytes(toWipe, new byte[50000]);
            if (!SecureShred.Wipe(toWipe) || File.Exists(toWipe)) throw new Exception("Xóa an toàn sai");
        });
        Step("Logo & biểu tượng", () => { if (Theme.Logo == null || Theme.AppIcon == null) throw new Exception("Thiếu tài nguyên"); });
        Step("DPAPI gắn máy", () =>
        {
            byte[] e = Protection.MachineEntropy();
            byte[] p = System.Security.Cryptography.ProtectedData.Protect(new byte[] { 1, 2, 3 }, e, System.Security.Cryptography.DataProtectionScope.CurrentUser);
            byte[] u = System.Security.Cryptography.ProtectedData.Unprotect(p, e, System.Security.Cryptography.DataProtectionScope.CurrentUser);
            if (u.Length != 3) throw new Exception("DPAPI sai");
        });
        Step("DPI PerMonitorV2", () =>
        {
            if (Application.HighDpiMode != HighDpiMode.PerMonitorV2)
                throw new Exception("Ứng dụng chưa sử dụng PerMonitorV2.");
        });
        Step("Cửa sổ đăng nhập", () =>
        {
            using var form = new LoginForm();
            _ = form.Handle;
            var columns = form.Controls.OfType<TableLayoutPanel>().Single();
            var brand = columns.GetControlFromPosition(0, 0)!;
            var body = columns.GetControlFromPosition(1, 0)!;
            var password = body.Controls.OfType<PasswordBox>().First();

            form.ClientSize = new Size(DpiLayout.Px(form, 760), DpiLayout.Px(form, 440));
            form.PerformLayout();
            columns.PerformLayout();
            if (columns.ColumnStyles[0].Width <= 0 || brand.Right > body.Left ||
                body.ClientSize.Width < password.Right)
                throw new Exception("Cột logo che khuất vùng nhập mật khẩu.");

            form.ClientSize = new Size(DpiLayout.Px(form, 600), DpiLayout.Px(form, 440));
            form.PerformLayout();
            columns.PerformLayout();
            if (columns.ColumnStyles[0].Width != 0 || body.Left != 0 || body.ClientSize.Width < password.Right)
                throw new Exception("Vùng nhập mật khẩu không hiển thị đủ khi cửa sổ hẹp.");
        });
        Step("Cửa sổ chính", () => { using var f = new MainForm(); f.CreateControl(); _ = f.Handle; });
        Step("Hộp mật khẩu / tạo mật khẩu", () =>
        {
            using var a = new PasswordPromptForm(true, 2); _ = a.Handle;
            using var b = new PasswordPromptForm(false, 1); _ = b.Handle;
            using var c = new PasswordGenForm(); _ = c.Handle;
        });
        Step("Bố cục thanh công cụ tự xuống dòng", () =>
        {
            using var host = new Form();
            DpiLayout.Begin(host);
            host.ClientSize = new Size(220, 240);
            var flow = DpiLayout.Toolbar(Theme.Bg, new Padding(8, 4, 8, 4));
            var a = ThemeButton.Make("Nút 1", Theme.Teal, Theme.TealDark, 120, 38);
            var b = ThemeButton.Make("Nút 2", Theme.Teal, Theme.TealDark, 120, 38);
            flow.Controls.AddRange(new Control[] { a, b });
            host.Controls.Add(flow);
            DpiLayout.End(host, scrollable: false);
            _ = host.Handle;
            host.PerformLayout();
            flow.PerformLayout();
            if (b.Top <= a.Top || b.Bottom > flow.ClientSize.Height)
                throw new Exception("Thanh công cụ không đủ chỗ cho hàng thứ hai.");
        });
        Step("Hai tùy chọn mã hóa không bị đè lên nhau", () =>
        {
            using var prompt = new PasswordPromptForm(true, 1);
            _ = prompt.Handle;
            prompt.PerformLayout();
            var boxes = prompt.Controls.OfType<CheckBox>().OrderBy(c => c.Top).ToArray();
            if (boxes.Length != 2 || boxes[0].Bounds.IntersectsWith(boxes[1].Bounds) ||
                boxes.Any(c => c.Right > prompt.ClientSize.Width))
                throw new Exception("Tùy chọn nén/xóa bị chồng lấn hoặc cắt.");
            var ok = (Control)prompt.AcceptButton!;
            if (boxes[1].Bottom > ok.Top || ok.Bottom > prompt.ClientSize.Height)
                throw new Exception("Nút Mã hóa bị cắt hoặc đè lên tùy chọn.");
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
