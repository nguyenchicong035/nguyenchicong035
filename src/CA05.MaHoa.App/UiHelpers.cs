using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>Ô nhập mật khẩu có nút hiện/ẩn và thanh đánh giá độ mạnh.</summary>
internal sealed class PasswordBox : Panel
{
    public new TextBox Text { get; }
    private readonly Button _eye;
    private readonly Panel _strengthBar;
    private readonly Label _strengthLabel;
    public bool ShowStrength { get; set; }

    public PasswordBox(int width = 320)
    {
        Width = width;
        Height = 34;
        BackColor = Color.White;
        BorderStyle = BorderStyle.FixedSingle;

        Text = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = Theme.F(11f),
            UseSystemPasswordChar = true,
            Location = new Point(10, 8),
            Width = width - 84,
            BackColor = Color.White,
        };
        _eye = MakeIcon("👁");
        _eye.Click += (_, _) => Text.UseSystemPasswordChar = !Text.UseSystemPasswordChar;
        _keyboard = MakeIcon("⌨");
        _keyboard.Click += (_, _) => OpenKeyboard();
        Controls.Add(Text);
        Controls.Add(_eye);
        Controls.Add(_keyboard);

        _strengthBar = new Panel { Height = 5, Dock = DockStyle.Bottom, BackColor = Theme.Line, Visible = false };
        _strengthLabel = new Label { AutoSize = true, Font = Theme.F(8f), ForeColor = Theme.Muted };
        Text.TextChanged += (_, _) => UpdateStrength();
        Resize += (_, _) => Text.Width = Width - 84;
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

    public void AttachStrength(Control parent, Point barLocation, int barWidth)
    {
        ShowStrength = true;
        _strengthBar.Visible = false;
        var holder = new Panel { Location = barLocation, Width = barWidth, Height = 18, BackColor = parent.BackColor };
        var bar = new Panel { Location = new Point(0, 0), Width = barWidth, Height = 6, BackColor = Theme.Line };
        var fill = new Panel { Location = new Point(0, 0), Width = 0, Height = 6, BackColor = Theme.Ok };
        bar.Controls.Add(fill);
        _strengthLabel.Location = new Point(0, 9);
        holder.Controls.Add(bar);
        holder.Controls.Add(_strengthLabel);
        parent.Controls.Add(holder);
        _fill = fill;
        _barWidth = barWidth;
        UpdateStrength();
    }

    private Panel? _fill;
    private int _barWidth;

    private void UpdateStrength()
    {
        if (!ShowStrength || _fill == null) return;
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
        _fill.Width = _barWidth * pct / 100;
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
