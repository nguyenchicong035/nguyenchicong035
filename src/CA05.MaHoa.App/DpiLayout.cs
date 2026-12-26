namespace CA05.MaHoa.App;

/// <summary>Thiết kế tại 96 DPI; WinForms tự co giãn điều khiển theo DPI của màn hình.</summary>
internal static class DpiLayout
{
    public static int Px(Control c, int logicalPixels) =>
        (int)Math.Round(logicalPixels * c.DeviceDpi / 96.0);

    // Gọi trước khi tạo các điều khiển để WinForms chỉ scale một lần.
    public static void Begin(Form form)
    {
        form.SuspendLayout();
        form.AutoScaleDimensions = new SizeF(96f, 96f);
        form.AutoScaleMode = AutoScaleMode.Dpi;
    }

    public static void End(Form form, bool scrollable = true, Size minimum = default)
    {
        form.AutoScroll = scrollable;
        form.Load += (_, _) => FitToScreen(form, minimum);
        form.DpiChanged += (_, _) =>
        {
            // Đợi WinForms áp dụng kích thước do Windows đề xuất trước.
            if (form.IsHandleCreated && !form.IsDisposed)
                form.BeginInvoke((Action)(() =>
                {
                    if (!form.IsDisposed) FitToScreen(form, minimum);
                }));
        };
        form.ResumeLayout(true);
    }

    private static void FitToScreen(Form form, Size minimum)
    {
        var area = Screen.FromControl(form).WorkingArea;
        if (area.Width <= 0 || area.Height <= 0) return;
        if (!minimum.IsEmpty)
            form.MinimumSize = new Size(
                Math.Min(Px(form, minimum.Width), area.Width),
                Math.Min(Px(form, minimum.Height), area.Height));

        // Không phá trạng thái phóng to/thu nhỏ hay Windows Snap.
        if (form.WindowState != FormWindowState.Normal) return;
        int w = Math.Min(form.Width, area.Width), h = Math.Min(form.Height, area.Height);
        int x = Math.Clamp(form.Left, area.Left, area.Right - w);
        int y = Math.Clamp(form.Top, area.Top, area.Bottom - h);
        if (form.Bounds != new Rectangle(x, y, w, h))
            form.SetBounds(x, y, w, h);
    }

    /// <summary>Giữ chiều cao tối thiểu cho vùng làm việc; ở màn hình thấp có thể cuộn tới danh sách.</summary>
    public static Panel TabBody(TabPage tab, int logicalMinHeight)
    {
        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
        var content = new Panel
        {
            Location = Point.Empty,
            Size = new Size(900, logicalMinHeight),
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            BackColor = Theme.Bg,
        };
        viewport.Controls.Add(content);
        tab.Controls.Add(viewport);

        void Fit()
        {
            int h = Px(viewport, logicalMinHeight);
            int w = Px(viewport, 520);
            var min = new Size(w, h);
            if (viewport.AutoScrollMinSize != min) viewport.AutoScrollMinSize = min;
            var size = new Size(Math.Max(w, viewport.ClientSize.Width), Math.Max(h, viewport.ClientSize.Height));
            if (content.Size != size) content.Size = size;
        }
        viewport.ClientSizeChanged += (_, _) => Fit();
        viewport.DpiChangedAfterParent += (_, _) => Fit();
        viewport.HandleCreated += (_, _) => Fit();
        Fit();
        return content;
    }

    /// <summary>Thanh công cụ tự xuống dòng và tăng chiều cao, không giấu nút khi cửa sổ hẹp.</summary>
    public static FlowLayoutPanel Toolbar(Color color, Padding padding)
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = color,
            Padding = padding,
        };
        void FitHeight()
        {
            if (flow.ClientSize.Width <= 0) return;
            int height = flow.GetPreferredSize(new Size(flow.ClientSize.Width, 0)).Height;
            if (flow.Height != height) flow.Height = height;
        }
        flow.Layout += (_, _) => FitHeight();
        flow.SizeChanged += (_, _) => FitHeight();
        flow.DpiChangedAfterParent += (_, _) => FitHeight();
        return flow;
    }
}
