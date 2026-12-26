using System.Drawing.Drawing2D;
using System.Reflection;

namespace CA05.MaHoa.App;

/// <summary>Màu sắc, phông chữ và các điều khiển dùng chung – theo logo An ninh mạng (navy / teal / vàng).</summary>
internal static class Theme
{
    public static readonly Color Navy = FromHex("#1F3D55");
    public static readonly Color NavyDark = FromHex("#152F43");
    public static readonly Color Teal = FromHex("#13697A");
    public static readonly Color TealDark = FromHex("#0E5160");
    public static readonly Color Gold = FromHex("#E3B341");
    public static readonly Color Bg = FromHex("#EFF3F5");
    public static readonly Color Card = Color.White;
    public static readonly Color Line = FromHex("#D9E1E6");
    public static readonly Color Muted = FromHex("#6B7A86");
    public static readonly Color Text = FromHex("#1D2A33");
    public static readonly Color Sidebar = FromHex("#F7F9FA");
    public static readonly Color Ok = FromHex("#2E9E5B");
    public static readonly Color Warn = FromHex("#E08A1E");
    public static readonly Color Bad = FromHex("#C62828");
    public static readonly Color Red = FromHex("#D9473A");

    public const string FontName = "Segoe UI";
    public static Font F(float size, FontStyle style = FontStyle.Regular) => new(FontName, size, style);

    /// <summary>Chọn cỡ chữ lớn nhất (≤ <paramref name="startPt"/>) sao cho <paramref name="text"/>
    /// vừa trong bề ngang <paramref name="maxWidth"/> px – tránh chữ bị cắt. Người gọi tự giải phóng Font.</summary>
    public static Font FitFont(IDeviceContext dc, string text, int maxWidth, float startPt, FontStyle style = FontStyle.Regular, float minPt = 6f)
    {
        for (float pt = startPt; pt > minPt; pt -= 0.5f)
        {
            var f = F(pt, style);
            var sz = TextRenderer.MeasureText(dc, text, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            if (sz.Width <= maxWidth) return f;
            f.Dispose();
        }
        return F(minPt, style);
    }

    public static Color FromHex(string hex)
    {
        hex = hex.TrimStart('#');
        return Color.FromArgb(
            Convert.ToInt32(hex.Substring(0, 2), 16),
            Convert.ToInt32(hex.Substring(2, 2), 16),
            Convert.ToInt32(hex.Substring(4, 2), 16));
    }

    private static Image? _logo;
    public static Image? Logo => _logo ??= LoadEmbedded("logo.png");
    private static Icon? _icon;
    public static Icon? AppIcon => _icon ??= LoadIcon("app.ico");

    private static Image? _bg;
    private static bool _bgTried;
    /// <summary>Ảnh nền tùy chọn: đặt tệp nen.png / nen.jpg (hoặc background.*) cạnh CA05_MaHoa.exe để dùng ảnh riêng.</summary>
    public static Image? BackgroundImage
    {
        get
        {
            if (_bgTried) return _bg;
            _bgTried = true;
            try
            {
                string dir = Path.GetDirectoryName(Environment.ProcessPath ?? Application.ExecutablePath) ?? ".";
                foreach (var n in new[] { "nen.png", "nen.jpg", "background.png", "background.jpg" })
                {
                    string p = Path.Combine(dir, n);
                    if (File.Exists(p)) { _bg = Image.FromStream(new MemoryStream(File.ReadAllBytes(p))); break; }
                }
            }
            catch { _bg = null; }
            return _bg;
        }
    }

    /// <summary>Vẽ ảnh mờ (watermark) trong vùng cho trước.</summary>
    public static void DrawFaint(Graphics g, Image img, Rectangle rect, float alpha)
    {
        using var ia = new System.Drawing.Imaging.ImageAttributes();
        var m = new System.Drawing.Imaging.ColorMatrix { Matrix33 = alpha };
        ia.SetColorMatrix(m);
        g.DrawImage(img, rect, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
    }

    private static Image? _coYeu, _vgca, _drum;
    /// <summary>Huy hiệu Ban Cơ yếu Chính phủ.</summary>
    public static Image? CoYeuLogo => _coYeu ??= LoadEmbedded("logo_coyeu.png");
    /// <summary>Logo VGCA – Cục Chứng thực số và Bảo mật thông tin.</summary>
    public static Image? VgcaLogo => _vgca ??= LoadEmbedded("logo_gca.png");
    /// <summary>Họa tiết mặt trống đồng Đông Sơn (bản trắng nền trong suốt, tô màu khi vẽ).</summary>
    public static Image? Drum => _drum ??= LoadEmbedded("trongdong.png");

    /// <summary>Vẽ họa tiết (ảnh trắng) được tô màu <paramref name="color"/> với độ mờ <paramref name="alpha"/>.</summary>
    public static void DrawTinted(Graphics g, Image img, Rectangle rect, Color color, float alpha)
    {
        using var ia = new System.Drawing.Imaging.ImageAttributes();
        float r = color.R / 255f, gc = color.G / 255f, b = color.B / 255f;
        // Ảnh nguồn màu trắng, alpha = độ đậm nét -> nhân RGB thành màu đích, nhân alpha.
        var m = new System.Drawing.Imaging.ColorMatrix(new[]
        {
            new[] { 0f, 0f, 0f, 0f, 0f },
            new[] { 0f, 0f, 0f, 0f, 0f },
            new[] { 0f, 0f, 0f, 0f, 0f },
            new[] { 0f, 0f, 0f, alpha, 0f },
            new[] { r,  gc, b,  0f,    1f },
        });
        ia.SetColorMatrix(m);
        g.DrawImage(img, rect, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
    }

    // Tông xanh của cổng VGCA (dùng cho thanh tiêu đề kiểu VGCA)
    public static readonly Color VgcaBlue = FromHex("#1F4E95");
    public static readonly Color VgcaHeaderFrom = FromHex("#FFFFFF");
    public static readonly Color VgcaHeaderTo = FromHex("#CFE2F3");
    public static readonly Color VgcaBand = FromHex("#2C6BB3");

    private static Image? LoadEmbedded(string name)
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string? res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(name, StringComparison.OrdinalIgnoreCase));
            if (res == null) return null;
            using var s = asm.GetManifestResourceStream(res);
            return s == null ? null : Image.FromStream(s);
        }
        catch { return null; }
    }

    private static Icon? LoadIcon(string name)
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string? res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(name, StringComparison.OrdinalIgnoreCase));
            if (res == null) return null;
            using var s = asm.GetManifestResourceStream(res);
            return s == null ? null : new Icon(s);
        }
        catch { return null; }
    }
}

/// <summary>Nút bo góc, phẳng, đổi màu khi rê chuột – kiểu hiện đại.</summary>
internal sealed class ThemeButton : Button
{
    public Color BaseColor { get; set; } = Theme.Teal;
    public Color HoverColor { get; set; } = Theme.TealDark;
    public int Radius { get; set; } = 8;
    private bool _hover;

    public ThemeButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        ForeColor = Color.White;
        BackColor = Theme.Teal;
        Font = Theme.F(10f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        MouseEnter += (_, _) => { _hover = true; Invalidate(); };
        MouseLeave += (_, _) => { _hover = false; Invalidate(); };
    }

    public static ThemeButton Make(string text, Color baseColor, Color hover, int w = 0, int h = 38)
    {
        var b = new ThemeButton { Text = text, BaseColor = baseColor, HoverColor = hover, Height = h };
        if (w > 0) b.Width = w;
        return b;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        Color fill = !Enabled ? Color.FromArgb(180, BaseColor) : _hover ? HoverColor : BaseColor;
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        using var path = Rounded(ClientRectangle, DpiLayout.Px(this, Radius));
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues && ClientSize.Width > 8 && ClientSize.Height > 8)
        {
            var focus = Rectangle.Inflate(ClientRectangle, -DpiLayout.Px(this, 3), -DpiLayout.Px(this, 3));
            if (focus.Width > 0 && focus.Height > 0) ControlPaint.DrawFocusRectangle(g, focus, ForeColor, fill);
        }
    }

    public static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        if (r.Width <= 0 || r.Height <= 0) return p;
        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height) - 1);
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>Tấm nền bo góc có viền nhẹ (thẻ "card").</summary>
internal sealed class CardPanel : Panel
{
    public int Radius { get; set; } = 10;
    public CardPanel()
    {
        BackColor = Theme.Card;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        if (r.Width <= 0 || r.Height <= 0) return;
        using var path = ThemeButton.Rounded(r, DpiLayout.Px(this, Radius));
        using var fill = new SolidBrush(BackColor);
        using var pen = new Pen(Theme.Line);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }
}
