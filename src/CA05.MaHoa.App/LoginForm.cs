using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>Màn hình đăng nhập: lần đầu đặt mật khẩu chính, các lần sau đăng nhập.</summary>
internal sealed class LoginForm : Form
{
    private bool _setup;
    private PasswordBox _pw = null!;
    private PasswordBox _confirm = null!;
    private Label _confirmLabel = null!;
    private ThemeButton _go = null!;
    private Label _hint = null!;
    private LinkLabel _reset = null!;
    private int _attempts;

    public LoginForm()
    {
        Text = "CA05 Mã hóa – Đăng nhập";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(760, 440);
        BackColor = Theme.Bg;
        Icon = Theme.AppIcon;
        Font = Theme.F(10f);
        BuildChrome();
        SetMode(!MasterPassword.IsConfigured);
        AcceptButton = _go;
    }

    private void BuildChrome()
    {
        // Cột trái màu navy có logo
        var left = new Panel { Dock = DockStyle.Left, Width = 300, BackColor = Theme.Navy };
        Controls.Add(left);
        // Logo An ninh mạng (nền đã tách trong suốt -> hòa vào nền navy)
        if (Theme.Logo != null)
            left.Controls.Add(new PictureBox { Image = Theme.Logo, SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(132, 172), Location = new Point(84, 26), BackColor = Theme.Navy });

        var brand = new Label
        {
            Text = "AN NINH MẠNG", Font = Theme.F(13f, FontStyle.Bold), ForeColor = Color.White,
            AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Height = 26, Width = 300, Location = new Point(0, 200), BackColor = Theme.Navy,
        };
        left.Controls.Add(brand);

        // Logo Cơ yếu + VGCA (nền trong suốt) đặt cạnh nhau
        if (Theme.CoYeuLogo != null)
            left.Controls.Add(new PictureBox { Image = Theme.CoYeuLogo, SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(78, 84), Location = new Point(40, 236), BackColor = Theme.Navy });
        if (Theme.VgcaLogo != null)
            left.Controls.Add(new PictureBox { Image = Theme.VgcaLogo, SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(150, 74), Location = new Point(126, 240), BackColor = Theme.Navy });
        left.Controls.Add(new Label
        {
            Text = "Ban Cơ yếu Chính phủ\nCục Chứng thực số và Bảo mật thông tin",
            Font = Theme.F(8f), ForeColor = Color.FromArgb(201, 216, 227), AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter, Width = 300, Height = 36, Location = new Point(0, 326), BackColor = Theme.Navy,
        });

        var brand2 = new Label
        {
            Text = "CA05 Mã hóa tệp đầu cuối", Font = Theme.F(9f), ForeColor = Color.FromArgb(201, 216, 227),
            AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Bottom, Height = 28, BackColor = Theme.Navy,
        };
        left.Controls.Add(brand2);
    }

    private void SetMode(bool setup)
    {
        _setup = setup;
        foreach (Control c in Controls.OfType<Control>().Where(c => c.Tag as string == "body").ToArray())
            Controls.Remove(c);

        var body = new Panel { Location = new Point(300, 0), Size = new Size(460, 440), BackColor = Theme.Bg, Tag = "body" };
        body.Paint += OnBodyPaint;
        Controls.Add(body);

        int x = 40, y = 46;
        body.Controls.Add(new Label
        {
            Text = setup ? "Đặt mật khẩu chính" : "Đăng nhập",
            Font = Theme.F(18f, FontStyle.Bold),
            ForeColor = Theme.Navy,
            AutoSize = true,
            Location = new Point(x, y),
        });
        y += 40;
        _hint = new Label
        {
            Text = setup
                ? "Lần đầu sử dụng: đặt mật khẩu để mở phần mềm. Mật khẩu này gắn với máy tính hiện tại."
                : "Nhập mật khẩu chính để mở phần mềm.",
            Font = Theme.F(9f),
            ForeColor = Theme.Muted,
            AutoSize = false,
            Size = new Size(380, 40),
            Location = new Point(x, y),
        };
        body.Controls.Add(_hint);
        y += 46;

        body.Controls.Add(new Label { Text = "Mật khẩu", Font = Theme.F(9f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = true, Location = new Point(x, y) });
        y += 22;
        _pw = new PasswordBox(380) { Location = new Point(x, y) };
        body.Controls.Add(_pw);
        y += 42;

        if (setup)
        {
            _pw.AttachStrength(body, new Point(x, y), 380);
            y += 24;
            _confirmLabel = new Label { Text = "Nhập lại mật khẩu", Font = Theme.F(9f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = true, Location = new Point(x, y) };
            body.Controls.Add(_confirmLabel);
            y += 22;
            _confirm = new PasswordBox(380) { Location = new Point(x, y) };
            body.Controls.Add(_confirm);
            y += 48;
        }
        else
        {
            y += 8;
        }

        _go = ThemeButton.Make(setup ? "Đặt mật khẩu & vào phần mềm" : "Đăng nhập", Theme.Teal, Theme.TealDark, 380, 42);
        _go.Location = new Point(x, y);
        _go.Click += OnGo;
        body.Controls.Add(_go);
        y += 54;

        _reset = new LinkLabel
        {
            Text = setup ? "" : "Quên mật khẩu? Đặt lại mật khẩu trên máy này",
            Font = Theme.F(9f),
            LinkColor = Theme.Teal,
            AutoSize = true,
            Location = new Point(x, y),
            Visible = !setup,
        };
        _reset.LinkClicked += (_, _) => OnReset();
        body.Controls.Add(_reset);

        AcceptButton = _go;
        _pw.Text.Focus();
        if (!setup && LoginGuard.LockedSeconds() > 0) StartLockCountdown();
    }

    private void OnGo(object? sender, EventArgs e)
    {
        string pw = _pw.Text.Text;
        if (_setup)
        {
            if (pw.Length < 6) { Ui.Warn(this, "Mật khẩu cần ít nhất 6 ký tự."); return; }
            if (pw != _confirm.Text.Text) { Ui.Warn(this, "Hai lần nhập mật khẩu chưa khớp."); return; }
            var (level, _) = PasswordTools.Estimate(pw);
            if (level <= PasswordStrength.Yeu &&
                !Ui.Ask(this, $"Mật khẩu hiện ở mức \"{PasswordTools.StrengthText(level)}\". Nên dùng mật khẩu dài hơn.\n\nVẫn dùng mật khẩu này?"))
                return;
            try { MasterPassword.Set(pw); }
            catch (Exception ex) { Ui.Error(this, "Không lưu được mật khẩu: " + ex.Message); return; }
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        int locked = LoginGuard.LockedSeconds();
        if (locked > 0) { StartLockCountdown(); return; }

        switch (MasterPassword.Verify(pw))
        {
            case MasterPassword.Result.Ok:
                LoginGuard.OnSuccess();
                DialogResult = DialogResult.OK;
                Close();
                break;
            case MasterPassword.Result.NotOnThisMachine:
                Ui.Warn(this, "Cấu hình đăng nhập này thuộc máy tính hoặc tài khoản Windows khác.\n\n" +
                               "Hãy đặt mật khẩu mới để dùng trên máy này. (Các tệp đã mã hóa vẫn mở được bằng mật khẩu của tệp.)");
                MasterPassword.Reset();
                SetMode(true);
                break;
            default:
                LoginGuard.OnWrong();
                _attempts++;
                _pw.Text.SelectAll();
                _pw.Text.Focus();
                if (LoginGuard.LockedSeconds() > 0) { StartLockCountdown(); break; }
                Ui.Warn(this, _attempts >= 3
                    ? "Sai mật khẩu. Nếu quên, dùng \"Đặt lại mật khẩu trên máy này\" (các tệp đã mã hóa không bị ảnh hưởng)."
                    : "Sai mật khẩu.");
                break;
        }
    }

    private System.Windows.Forms.Timer? _lockTimer;

    private void StartLockCountdown()
    {
        _go.Enabled = false;
        _lockTimer?.Stop();
        _lockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _lockTimer.Tick += (_, _) =>
        {
            int s = LoginGuard.LockedSeconds();
            if (s <= 0)
            {
                _lockTimer!.Stop();
                _go.Enabled = true;
                _hint.Text = "Nhập mật khẩu chính để mở phần mềm.";
                _hint.ForeColor = Theme.Muted;
            }
            else
            {
                _hint.Text = $"⛔ Nhập sai nhiều lần. Tạm khóa {s} giây để chống dò mật khẩu.";
                _hint.ForeColor = Theme.Bad;
            }
        };
        _lockTimer.Start();
        _hint.Text = $"⛔ Nhập sai nhiều lần. Tạm khóa {LoginGuard.LockedSeconds()} giây để chống dò mật khẩu.";
        _hint.ForeColor = Theme.Bad;
    }

    private void OnBodyPaint(object? sender, PaintEventArgs e)
    {
        var p = (Panel)sender!;
        var g = e.Graphics;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        var bg = Theme.BackgroundImage;
        if (bg != null)
        {
            // Ảnh nền của người dùng: phủ kín rồi phủ lớp trắng mờ để chữ dễ đọc
            float s = Math.Max(p.Width / (float)bg.Width, p.Height / (float)bg.Height);
            int w = (int)(bg.Width * s), h = (int)(bg.Height * s);
            g.DrawImage(bg, new Rectangle((p.Width - w) / 2, (p.Height - h) / 2, w, h));
            using var veil = new SolidBrush(Color.FromArgb(205, 239, 243, 245));
            g.FillRectangle(veil, p.ClientRectangle);
        }
        else
        {
            // Mặc định: huy hiệu Cơ yếu mờ ở góc dưới phải làm nền
            var emblem = Theme.CoYeuLogo;
            if (emblem != null)
            {
                int h = 230, w = (int)(emblem.Width * (h / (float)emblem.Height));
                Theme.DrawFaint(g, emblem, new Rectangle(p.Width - w + 30, p.Height - h + 20, w, h), 0.07f);
            }
        }
    }

    private void OnReset()
    {
        if (!Ui.Ask(this, "Đặt lại mật khẩu đăng nhập trên máy này?\n\n" +
                          "• Các TỆP ĐÃ MÃ HÓA KHÔNG bị ảnh hưởng – vẫn mở bằng mật khẩu của từng tệp.\n" +
                          "• Chỉ mật khẩu đăng nhập phần mềm được đặt lại."))
            return;
        MasterPassword.Reset();
        SetMode(true);
    }
}
