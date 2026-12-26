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
    private Panel _brand = null!;
    private TableLayoutPanel _columns = null!;

    public LoginForm()
    {
        DpiLayout.Begin(this);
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
        DpiLayout.End(this, scrollable: false);
        ClientSizeChanged += (_, _) => AdaptBrand();
        Load += (_, _) => AdaptBrand();
    }

    private void AdaptBrand()
    {
        // Trên màn hình nhỏ, ưu tiên để toàn bộ vùng nhập mật khẩu có thể sử dụng.
        bool showBrand = ClientSize.Width >= DpiLayout.Px(this, 750) &&
                         ClientSize.Height >= DpiLayout.Px(this, 430);
        _brand.Visible = showBrand;
        _columns.ColumnStyles[0].Width = showBrand ? DpiLayout.Px(this, 300) : 0;
    }

    private void BuildChrome()
    {
        // Cột trái màu navy, nền họa tiết trống đồng Đông Sơn – logo Ban Cơ yếu đặt lớn ở giữa.
        _columns = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        _columns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        _columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _brand = new BufferedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Navy };
        _brand.Paint += OnBrandPaint;
        _columns.Controls.Add(_brand, 0, 0);
        Controls.Add(_columns);
    }

    /// <summary>Panel có double-buffer để vẽ nền họa tiết mượt, không nhấp nháy.</summary>
    private sealed class BufferedPanel : Panel
    {
        public BufferedPanel() => SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    private static void OnBrandPaint(object? sender, PaintEventArgs e)
    {
        var p = (Panel)sender!;
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        var rect = p.ClientRectangle;
        if (rect.Width <= 0 || rect.Height <= 0) return;
        int S(int pixels) => DpiLayout.Px(p, pixels);

        // Nền chuyển sắc navy (trên sáng hơn, dưới trầm)
        using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(
            rect, Color.FromArgb(37, 72, 100), Theme.NavyDark, System.Drawing.Drawing2D.LinearGradientMode.Vertical))
            g.FillRectangle(bg, rect);

        // Họa tiết mặt trống đồng mờ, phủ gần kín, lệch tâm tạo chiều sâu
        var drum = Theme.Drum;
        if (drum != null)
        {
            int dh = S(360), dw = (int)(drum.Width * (dh / (float)drum.Height));
            var dr = new Rectangle((p.Width - dw) / 2, S(54), dw, dh);
            Theme.DrawTinted(g, drum, dr, Color.FromArgb(150, 185, 214), 0.11f);
        }

        int cx = p.Width / 2;
        int maxW = Math.Max(1, p.Width - S(28));            // chừa lề hai bên để chữ không chạm mép
        const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        void DrawFit(string text, int top, int h, Color color, float startPt, FontStyle style)
        {
            using var f = Theme.FitFont(g, text, maxW, startPt, style);
            TextRenderer.DrawText(g, text, f, new Rectangle(0, top, p.Width, h), color, Center);
        }
        // Canh giữa chữ quanh một tâm x cho trước (để nhãn nằm chính giữa logo tương ứng)
        void DrawFitAt(string text, int centerX, int top, int h, int boxW, Color color, float startPt, FontStyle style)
        {
            using var f = Theme.FitFont(g, text, boxW, startPt, style);
            TextRenderer.DrawText(g, text, f, new Rectangle(centerX - boxW / 2, top, boxW, h), color, Center);
        }

        // Huy hiệu Ban Cơ yếu Chính phủ – lớn, ở giữa phía trên
        var coyeu = Theme.CoYeuLogo;
        int y = S(22);
        if (coyeu != null)
        {
            int h = S(150), w = (int)(coyeu.Width * (h / (float)coyeu.Height));
            g.DrawImage(coyeu, cx - w / 2, y, w, h);
            y += h + S(8);
        }
        DrawFit("BAN CƠ YẾU CHÍNH PHỦ", y, S(24), Color.White, 13f, FontStyle.Bold);
        y += S(26);
        DrawFit("Cục Chứng thực số và Bảo mật thông tin", y, S(18), Color.FromArgb(188, 208, 224), 9.5f, FontStyle.Regular);
        y += S(26);

        // Vạch ngăn mảnh
        using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255)))
            g.DrawLine(pen, S(40), y, p.Width - S(40), y);
        y += S(16);

        // Hàng dưới: HAI đơn vị riêng biệt – mỗi logo một nhãn canh giữa ngay dưới.
        var anm = Theme.Logo;
        var vgca = Theme.VgcaLogo;
        int anmH = S(76), anmW = anm != null ? (int)(anm.Width * (anmH / (float)anm.Height)) : 0;
        int vgcaH = S(44), vgcaW = vgca != null ? (int)(vgca.Width * (vgcaH / (float)vgca.Height)) : 0;
        int half = S(124);                 // khoảng cách giữa tâm hai nhóm logo
        int lx = cx - half / 2;         // tâm nhóm An ninh mạng
        int rCx = cx + half / 2;        // tâm nhóm VGCA
        int rowTop = y;
        if (anm != null) g.DrawImage(anm, lx - anmW / 2, rowTop, anmW, anmH);
        if (vgca != null) g.DrawImage(vgca, rCx - vgcaW / 2, rowTop + (anmH - vgcaH) / 2, vgcaW, vgcaH);
        int capY = rowTop + anmH + S(6);
        int boxW = half - S(6);            // mỗi nhãn gói trong nửa phần, không chạm nhau
        DrawFitAt("Cục An ninh mạng", lx, capY, S(18), boxW, Color.FromArgb(188, 208, 224), 9f, FontStyle.Regular);
        DrawFitAt("VGCA", rCx, capY, S(18), boxW, Color.FromArgb(188, 208, 224), 9f, FontStyle.Regular);

        // Dòng cuối panel
        DrawFit("CA05 – Mã hóa tệp đầu cuối", p.Height - S(30), S(22), Color.FromArgb(150, 185, 214), 9.5f, FontStyle.Bold);
    }

    private void SetMode(bool setup)
    {
        _setup = setup;
        _lockTimer?.Dispose();
        _lockTimer = null;
        foreach (Control c in _columns.Controls.OfType<Control>().Where(c => c.Tag as string == "body").ToArray())
        {
            _columns.Controls.Remove(c);
            c.Dispose();
        }

        // Tạo lại phần nội dung ở kích thước thiết kế, dù chuyển chế độ sau khi đã đăng nhập.
        var body = new Panel { Size = new Size(460, 440), AutoScroll = true, BackColor = Theme.Bg, Tag = "body" };
        body.SuspendLayout();
        body.Paint += OnBodyPaint;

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
            y += 32;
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

        body.ResumeLayout(false);
        // WinForms đã scale Form nếu đổi chế độ sau khi cửa sổ được tạo.
        // Chỉ scale panel mới, không scale lại toàn bộ Form.
        if (IsHandleCreated && DeviceDpi != 96)
        {
            float factor = DeviceDpi / 96f;
            body.Scale(new SizeF(factor, factor));
        }
        body.Dock = DockStyle.Fill;
        body.Margin = Padding.Empty;
        _columns.Controls.Add(body, 1, 0);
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
        _lockTimer?.Dispose();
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
        if (p.Width <= 0 || p.Height <= 0) return;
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
            // Mặc định: họa tiết mặt trống đồng mờ ở góc dưới phải (tông teal) làm nền, gợi bản sắc Việt.
            var drum = Theme.Drum;
            if (drum != null)
            {
                int h = DpiLayout.Px(p, 300), w = (int)(drum.Width * (h / (float)drum.Height));
                Theme.DrawTinted(g, drum, new Rectangle(p.Width - w + DpiLayout.Px(p, 120), p.Height - h + DpiLayout.Px(p, 90), w, h), Theme.Teal, 0.06f);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _lockTimer?.Dispose();
        base.Dispose(disposing);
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
