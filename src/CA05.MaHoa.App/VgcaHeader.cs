using System.Drawing.Drawing2D;

namespace CA05.MaHoa.App;

/// <summary>
/// Thanh tiêu đề kiểu cổng VGCA: logo VGCA bên trái + "BAN CƠ YẾU CHÍNH PHỦ /
/// CỤC CHỨNG THỰC SỐ VÀ BẢO MẬT THÔNG TIN", huy hiệu Ban Cơ yếu bên phải, nền xanh nhạt chuyển sắc.
/// </summary>
internal sealed class VgcaHeader : Panel
{
    public VgcaHeader()
    {
        Dock = DockStyle.Top;
        Height = 76;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var rect = ClientRectangle;
        if (rect.Width <= 0 || rect.Height <= 0) return;
        int S(int n) => DpiLayout.Px(this, n);

        using (var br = new LinearGradientBrush(rect, Theme.VgcaHeaderFrom, Theme.VgcaHeaderTo, LinearGradientMode.Horizontal))
            g.FillRectangle(br, rect);

        // Họa tiết mặt trống đồng mờ phía sau, đặt giữa thanh – tăng chiều sâu & ý nghĩa.
        var drum = Theme.Drum;
        if (drum != null)
        {
            int dh = S(150), dw = (int)(drum.Width * (dh / (float)drum.Height));
            Theme.DrawTinted(g, drum, new Rectangle(Width / 2 - dw / 2, Height / 2 - dh / 2, dw, dh), Theme.VgcaBand, 0.08f);
        }

        using (var band = new SolidBrush(Theme.VgcaBand))
            g.FillRectangle(band, 0, Height - S(4), Width, S(4));

        int pad = S(14);
        // Logo VGCA (trái)
        var vgca = Theme.VgcaLogo;
        int textX = pad;
        if (vgca != null)
        {
            int h = Math.Max(1, Height - S(24)), w = (int)(vgca.Width * (h / (float)vgca.Height));
            g.DrawImage(vgca, pad, S(12), w, h);
            textX = pad + w + S(14);
        }

        // Huy hiệu Ban Cơ yếu (phải)
        var coyeu = Theme.CoYeuLogo;
        int rightLimit = Width - pad;
        if (coyeu != null)
        {
            int h = Math.Max(1, Height - S(14)), w = (int)(coyeu.Width * (h / (float)coyeu.Height));
            g.DrawImage(coyeu, Width - pad - w, S(7), w, h);
            rightLimit = Width - pad - w - S(14);
        }

        // Chữ hai dòng
        int textWidth = rightLimit - textX;
        if (textWidth <= S(8)) return;
        var r1 = new Rectangle(textX, S(14), textWidth, S(28));
        var r2 = new Rectangle(textX, S(42), textWidth, S(24));
        const string name1 = "BAN CƠ YẾU CHÍNH PHỦ";
        const string name2 = "CỤC CHỨNG THỰC SỐ VÀ BẢO MẬT THÔNG TIN";
        using var f1 = Theme.FitFont(g, name1, textWidth, 15f, FontStyle.Bold, 8f);
        using var f2 = Theme.FitFont(g, name2, textWidth, 13f, FontStyle.Bold, 8f);
        TextRenderer.DrawText(g, name1, f1, r1, Theme.VgcaBlue,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, name2, f2, r2, Theme.VgcaBand,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}
