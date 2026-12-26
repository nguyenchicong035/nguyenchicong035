using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>Tạo mật khẩu mạnh ngẫu nhiên (tùy chọn độ dài, nhóm ký tự) và sao chép.</summary>
internal sealed class PasswordGenForm : Form
{
    private readonly NumericUpDown _len;
    private readonly CheckBox _upper, _lower, _digit, _symbol;
    private readonly TextBox _out;

    public PasswordGenForm()
    {
        DpiLayout.Begin(this);
        Text = "Tạo mật khẩu mới";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        Icon = Theme.AppIcon;
        Font = Theme.F(10f);
        ClientSize = new Size(440, 260);

        var head = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Navy };
        head.Controls.Add(new Label { Text = "⚙  Tạo mật khẩu mạnh", Font = Theme.F(13f, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(16, 12), BackColor = Color.Transparent });
        Controls.Add(head);

        int x = 24, y = 64;
        Controls.Add(new Label { Text = "Độ dài:", AutoSize = true, Location = new Point(x, y + 2), Font = Theme.F(10f) });
        _len = new NumericUpDown { Minimum = 8, Maximum = 64, Value = 20, Location = new Point(x + 70, y), Width = 70, Font = Theme.F(10f) };
        _len.ValueChanged += (_, _) => Gen();
        Controls.Add(_len);

        _upper = Chk("Chữ hoa ABC", x + 170, y, true);
        _lower = Chk("Chữ thường abc", x + 170, y + 26, true);
        _digit = Chk("Chữ số 123", x, y + 40, true);
        _symbol = Chk("Ký hiệu !@#", x, y + 66, true);
        foreach (var c in new[] { _upper, _lower, _digit, _symbol }) c.CheckedChanged += (_, _) => Gen();

        _out = new TextBox { Location = new Point(x, y + 104), Width = 392, Font = new Font("Consolas", 13f, FontStyle.Bold), ReadOnly = true, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center };
        Controls.Add(_out);

        var copy = ThemeButton.Make("Sao chép", Theme.Teal, Theme.TealDark, 130, 36);
        copy.Location = new Point(x, y + 140);
        copy.Click += (_, _) => { if (_out.Text.Length > 0) { Clipboard.SetText(_out.Text); Ui.Info(this, "Đã sao chép mật khẩu."); } };
        var regen = ThemeButton.Make("Tạo lại", Theme.Gold, Theme.FromHex("#C99A2E"), 110, 36);
        regen.ForeColor = Theme.Navy;
        regen.Location = new Point(x + 140, y + 140);
        regen.Click += (_, _) => Gen();
        Controls.Add(copy); Controls.Add(regen);

        Gen();
        DpiLayout.End(this);
    }

    private CheckBox Chk(string text, int x, int y, bool on)
    {
        var c = new CheckBox { Text = text, AutoSize = true, Location = new Point(x, y), Checked = on, Font = Theme.F(10f) };
        Controls.Add(c);
        return c;
    }

    private void Gen()
    {
        if (!_upper.Checked && !_lower.Checked && !_digit.Checked && !_symbol.Checked) { _lower.Checked = true; return; }
        _out.Text = PasswordTools.Generate((int)_len.Value, _upper.Checked, _lower.Checked, _digit.Checked, _symbol.Checked);
    }
}
