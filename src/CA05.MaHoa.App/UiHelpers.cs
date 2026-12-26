using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>Ô nhập mật khẩu có nút hiện/ẩn và thanh đánh giá độ mạnh.</summary>
internal sealed class PasswordBox : Panel
{
    public new TextBox Text { get; }
    private readonly Button _eye;
    private readonly Label _strengthLabel;
    public bool ShowStrength { get; set; }

    public PasswordBox(int width = 320)
    {
        Width = width;
        Height = 34;
        BackColor = Color.White;
        BorderStyle = BorderStyle.FixedSingle;

        Padding = new Padding(8, 0, 2, 0);
        Text = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = Theme.F(11f),
            UseSystemPasswordChar = true,
            BackColor = Color.White,
        };
        _eye = MakeIcon("👁");
        _eye.Click += (_, _) => Text.UseSystemPasswordChar = !Text.UseSystemPasswordChar;
        _keyboard = MakeIcon("⌨");
        _keyboard.Click += (_, _) => OpenKeyboard();
        var holder = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        holder.Controls.Add(Text);
        void PositionText()
        {
            int h = Text.PreferredHeight;
            Text.SetBounds(0, Math.Max(0, (holder.ClientSize.Height - h) / 2),
                Math.Max(1, holder.ClientSize.Width), h);
        }
        holder.Layout += (_, _) => PositionText();
        Text.FontChanged += (_, _) => PositionText();
        Controls.Add(holder);
        Controls.Add(_eye);
        Controls.Add(_keyboard);
        PositionText();

        _strengthLabel = new Label { AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Fill, Font = Theme.F(8f), ForeColor = Theme.Muted };
        Text.TextChanged += (_, _) => UpdateStrength();
    }

    private readonly Button _keyboard;
    private VirtualKeyboard? _vk;

    private static Button MakeIcon(string glyph)
    {
        var b = new Button
        {
            Text = glyph, FlatStyle = FlatStyle.Flat, Width = 34, Height = 32, Dock = DockStyle.Right,
            TabStop = false, BackColor = Color.White, ForeColor = Theme.Muted, Cursor = Cursors.Hand,
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    private void OpenKeyboard()
    {
        if (_vk is { IsDisposed: false }) { _vk.BringToFront(); return; }
        var top = FindForm();
        if (top == null) return;
        _vk = new VirtualKeyboard(Text, top);
        _vk.Show(top);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _vk?.Dispose();
            if (_strengthLabel.Parent == null) _strengthLabel.Dispose();
        }
        base.Dispose(disposing);
    }

    public void AttachStrength(Control parent, Point barLocation, int barWidth)
    {
        ShowStrength = true;
        var holder = new Panel { Location = barLocation, Width = barWidth, Height = 24, BackColor = parent.BackColor };
        var bar = new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Theme.Line };
        var fill = new Panel { Dock = DockStyle.Left, Width = 0, BackColor = Theme.Ok };
        bar.Controls.Add(fill);
        holder.Controls.Add(_strengthLabel);
        holder.Controls.Add(bar);
        parent.Controls.Add(holder);
        _fill = fill;
        _bar = bar;
        bar.Resize += (_, _) => UpdateStrength();
        UpdateStrength();
    }

    private Panel? _fill;
    private Panel? _bar;

    private void UpdateStrength()
    {
        if (!ShowStrength || _fill == null || _bar == null) return;
        var (level, _) = PasswordTools.Estimate(Text.Text);
        int pct = level switch
        {
            PasswordStrength.RatYeu => 12,
            PasswordStrength.Yeu => 33,
            PasswordStrength.TrungBinh => 58,
            PasswordStrength.Manh => 80,
            _ => 100,
        };
        Color c = level switch
        {
            PasswordStrength.RatYeu or PasswordStrength.Yeu => Theme.Bad,
            PasswordStrength.TrungBinh => Theme.Warn,
            _ => Theme.Ok,
        };
        _fill.Width = _bar.ClientSize.Width * pct / 100;
        _fill.BackColor = c;
        _strengthLabel.Text = Text.Text.Length == 0 ? "" : "Độ mạnh: " + PasswordTools.StrengthText(level);
        _strengthLabel.ForeColor = c;
    }
}

internal static class Ui
{
    public static Label Title(string text, float size = 15f, Color? color = null) => new()
    {
        Text = text,
        Font = Theme.F(size, FontStyle.Bold),
        ForeColor = color ?? Theme.Text,
        AutoSize = true,
        BackColor = Color.Transparent,
    };

    public static Label Sub(string text, float size = 9f) => new()
    {
        Text = text,
        Font = Theme.F(size),
        ForeColor = Theme.Muted,
        AutoSize = true,
        BackColor = Color.Transparent,
    };

    public static void Info(IWin32Window? o, string m) =>
        MessageBox.Show(o, m, "CA05 Mã hóa", MessageBoxButtons.OK, MessageBoxIcon.Information);
    public static void Warn(IWin32Window? o, string m) =>
        MessageBox.Show(o, m, "CA05 Mã hóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    public static void Error(IWin32Window? o, string m) =>
        MessageBox.Show(o, m, "CA05 Mã hóa", MessageBoxButtons.OK, MessageBoxIcon.Error);
    public static bool Ask(IWin32Window? o, string m) =>
        MessageBox.Show(o, m, "CA05 Mã hóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}
