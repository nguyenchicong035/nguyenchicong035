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

        using (var br = new LinearGradientBrush(rect, Theme.VgcaHeaderFrom, Theme.VgcaHeaderTo, LinearGradientMode.Horizontal))
            g.FillRectangle(br, rect);

        // Họa tiết mặt trống đồng mờ phía sau, đặt giữa thanh – tăng chiều sâu & ý nghĩa.
        var drum = Theme.Drum;
        if (drum != null)
        {
            int dh = 150, dw = (int)(drum.Width * (dh / (float)drum.Height));
            Theme.DrawTinted(g, drum, new Rectangle(Width / 2 - dw / 2, Height / 2 - dh / 2, dw, dh), Theme.VgcaBand, 0.08f);
        }

        using (var band = new SolidBrush(Theme.VgcaBand))
            g.FillRectangle(band, 0, Height - 4, Width, 4);

        int pad = 14;
        // Logo VGCA (trái)
        var vgca = Theme.VgcaLogo;
        int textX = pad;
        if (vgca != null)
        {
            int h = Height - 24, w = (int)(vgca.Width * (h / (float)vgca.Height));
            g.DrawImage(vgca, pad, 12, w, h);
            textX = pad + w + 14;
        }

        // Huy hiệu Ban Cơ yếu (phải)
        var coyeu = Theme.CoYeuLogo;
        int rightLimit = Width - pad;
        if (coyeu != null)
        {
            int h = Height - 14, w = (int)(coyeu.Width * (h / (float)coyeu.Height));
            g.DrawImage(coyeu, Width - pad - w, 7, w, h);
            rightLimit = Width - pad - w - 14;
        }

        // Chữ hai dòng
        var r1 = new Rectangle(textX, 14, Math.Max(10, rightLimit - textX), 28);
        var r2 = new Rectangle(textX, 42, Math.Max(10, rightLimit - textX), 24);
        TextRenderer.DrawText(g, "BAN CƠ YẾU CHÍNH PHỦ", Theme.F(15f, FontStyle.Bold), r1, Theme.VgcaBlue,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, "CỤC CHỨNG THỰC SỐ VÀ BẢO MẬT THÔNG TIN", Theme.F(13f, FontStyle.Bold), r2, Theme.VgcaBand,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
