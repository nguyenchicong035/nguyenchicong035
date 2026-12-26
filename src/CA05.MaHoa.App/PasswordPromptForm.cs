using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>Hộp thoại nhập mật khẩu cho thao tác mã hóa (có nhập lại + tạo ngẫu nhiên) hoặc giải mã.</summary>
internal sealed class PasswordPromptForm : Form
{
    private readonly PasswordBox _pw;
    private readonly PasswordBox? _confirm;
    private readonly CheckBox? _shredOriginal;
    private readonly CheckBox? _compress;

    public string Password => _pw.Text.Text;
    public bool ShredOriginal => _shredOriginal?.Checked ?? false;
    public bool Compress => _compress?.Checked ?? false;

    public PasswordPromptForm(bool encrypt, int fileCount)
    {
        DpiLayout.Begin(this);
        Text = encrypt ? "Đặt mật khẩu mã hóa" : "Nhập mật khẩu giải mã";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        Icon = Theme.AppIcon;
        Font = Theme.F(10f);
        int w = 460;
        ClientSize = new Size(w, encrypt ? 426 : 220);

        var head = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Theme.Navy };
        head.Controls.Add(new Label
        {
            Text = encrypt ? "🔒  Mã hóa " + fileCount + " tệp" : "🔓  Giải mã " + fileCount + " tệp",
            Font = Theme.F(13f, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(16, 14),
            BackColor = Color.Transparent,
        });
        Controls.Add(head);

        int x = 24, y = 72;
        Controls.Add(new Label { Text = "Mật khẩu", Font = Theme.F(9f, FontStyle.Bold), AutoSize = true, Location = new Point(x, y), ForeColor = Theme.Text });
        y += 22;
        _pw = new PasswordBox(w - 48) { Location = new Point(x, y) };
        Controls.Add(_pw);
        y += 42;

        if (encrypt)
        {
            _pw.AttachStrength(this, new Point(x, y), w - 48);
            y += 32;
            Controls.Add(new Label { Text = "Nhập lại mật khẩu", Font = Theme.F(9f, FontStyle.Bold), AutoSize = true, Location = new Point(x, y), ForeColor = Theme.Text });
            y += 22;
            _confirm = new PasswordBox(w - 48) { Location = new Point(x, y) };
            Controls.Add(_confirm);
            y += 44;

            var gen = ThemeButton.Make("⚙ Tạo mật khẩu mạnh", Theme.Gold, Theme.FromHex("#C99A2E"), 180, 32);
            gen.ForeColor = Theme.Navy;
            gen.Location = new Point(x, y);
            gen.Click += (_, _) =>
            {
                string p = PasswordTools.Generate(20);
                _pw.Text.Text = p;
                if (_confirm != null) _confirm.Text.Text = p;
                _pw.Text.UseSystemPasswordChar = false;
                Clipboard.SetText(p);
                Ui.Info(this, "Đã tạo mật khẩu mạnh và sao chép vào bộ nhớ tạm:\n\n" + p +
                              "\n\n⚠ Hãy lưu lại mật khẩu này ở nơi an toàn. Quên mật khẩu sẽ KHÔNG mở lại được tệp.");
            };
            Controls.Add(gen);
            y += 40;

            _compress = new CheckBox
            {
                Text = "Nén trước khi mã hóa (giảm dung lượng – nên dùng cho tài liệu, không cần cho video/ảnh)",
                AutoSize = false, Size = new Size(w - 48, 46), Location = new Point(x, y),
                CheckAlign = ContentAlignment.TopLeft, TextAlign = ContentAlignment.TopLeft,
                Font = Theme.F(9f), ForeColor = Theme.Text,
            };
            Controls.Add(_compress);
            y += 48;
            _shredOriginal = new CheckBox
            {
                Text = "Xóa an toàn tệp gốc sau khi mã hóa (ghi đè nhiều lượt, khó khôi phục)",
                AutoSize = false, Size = new Size(w - 48, 42), Location = new Point(x, y),
                CheckAlign = ContentAlignment.TopLeft, TextAlign = ContentAlignment.TopLeft,
                Font = Theme.F(9f), ForeColor = Theme.Bad,
            };
            Controls.Add(_shredOriginal);
            y += 44;
        }
        else
        {
            y += 6;
        }

        var ok = ThemeButton.Make(encrypt ? "Mã hóa" : "Giải mã", Theme.Teal, Theme.TealDark, 130, 38);
        ok.Location = new Point(w - 24 - 130, ClientSize.Height - 54);
        ok.Click += OnOk;
        Controls.Add(ok);
        var cancel = ThemeButton.Make("Hủy", Color.White, Theme.FromHex("#EEF2F4"), 90, 38);
        cancel.ForeColor = Theme.Text;
        cancel.Location = new Point(w - 24 - 130 - 100, ClientSize.Height - 54);
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(cancel);

        AcceptButton = ok;
        CancelButton = cancel;
        DpiLayout.End(this);
        _pw.Text.Focus();
    }

    private void OnOk(object? sender, EventArgs e)
    {
        if (Password.Length == 0) { Ui.Warn(this, "Chưa nhập mật khẩu."); return; }
        if (_confirm != null)
        {
            if (Password.Length < 6) { Ui.Warn(this, "Mật khẩu cần ít nhất 6 ký tự."); return; }
            if (Password != _confirm.Text.Text) { Ui.Warn(this, "Hai lần nhập mật khẩu chưa khớp."); return; }
            var (level, _) = PasswordTools.Estimate(Password);
            if (level <= PasswordStrength.Yeu &&
                !Ui.Ask(this, $"Mật khẩu ở mức \"{PasswordTools.StrengthText(level)}\". Vẫn dùng?"))
                return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
