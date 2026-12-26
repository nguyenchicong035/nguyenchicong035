namespace CA05.MaHoa.App;

/// <summary>Bàn phím ảo: nhập mật khẩu bằng chuột để tránh phần mềm ghi phím (keylogger) ghi lại thao tác gõ.</summary>
internal sealed class VirtualKeyboard : Form
{
    private readonly TextBox _target;
    private bool _shift;
    private readonly List<(Button btn, string lower, string upper)> _keys = new();

    private static readonly string[] Rows =
    {
        "1234567890-=",
        "qwertyuiop[]",
        "asdfghjkl;'",
        "zxcvbnm,./",
        "!@#$%^&*()_+",
    };

    public VirtualKeyboard(TextBox target, IWin32Window owner)
    {
        DpiLayout.Begin(this);
        _target = target;
        Text = "Bàn phím ảo";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Navy;
        Icon = Theme.AppIcon;
        ShowInTaskbar = false;
        Font = Theme.F(11f);
        int keyW = 44, keyH = 40, gap = 4, x0 = 12, y0 = 12;
        int maxCols = Rows.Max(r => r.Length);
        ClientSize = new Size(x0 * 2 + maxCols * (keyW + gap), y0 * 2 + (Rows.Length + 1) * (keyH + gap));

        for (int r = 0; r < Rows.Length; r++)
        {
            int x = x0;
            foreach (char c in Rows[r])
            {
                var b = MakeKey(c.ToString(), keyW, keyH);
                b.Location = new Point(x, y0 + r * (keyH + gap));
                string lower = c.ToString();
                string upper = ShiftOf(c);
                _keys.Add((b, lower, upper));
                b.Click += (_, _) => { Type(_shift ? upper : lower); if (_shift) { _shift = false; Repaint(); } };
                Controls.Add(b);
                x += keyW + gap;
            }
        }

        int by = y0 + Rows.Length * (keyH + gap);
        var shift = MakeKey("⇧ Shift", keyW * 2 + gap, keyH);
        shift.BackColor = Theme.Gold; shift.ForeColor = Theme.Navy;
        shift.Location = new Point(x0, by);
        shift.Click += (_, _) => { _shift = !_shift; Repaint(); };
        Controls.Add(shift);

        var space = MakeKey("Dấu cách", keyW * 5, keyH);
        space.Location = new Point(x0 + (keyW * 2 + gap) + gap, by);
        space.Click += (_, _) => Type(" ");
        Controls.Add(space);

        var back = MakeKey("⌫ Xóa", keyW * 2 + gap, keyH);
        back.BackColor = Theme.Red;
        back.Location = new Point(x0 + (keyW * 2 + gap) + gap + keyW * 5 + gap, by);
        back.Click += (_, _) => { if (_target.Text.Length > 0) _target.Text = _target.Text[..^1]; _target.SelectionStart = _target.Text.Length; };
        Controls.Add(back);

        var done = MakeKey("Xong", keyW * 2, keyH);
        done.BackColor = Theme.Teal;
        done.Location = new Point(ClientSize.Width - x0 - keyW * 2, by);
        done.Click += (_, _) => Close();
        Controls.Add(done);
        DpiLayout.End(this);
    }

    private static Button MakeKey(string text, int w, int h)
    {
        var b = new Button
        {
            Text = text, Width = w, Height = h, FlatStyle = FlatStyle.Flat, BackColor = Color.White,
            ForeColor = Theme.Text, Font = Theme.F(10f, FontStyle.Bold), TabStop = false, Cursor = Cursors.Hand,
        };
        b.FlatAppearance.BorderColor = Theme.Line;
        return b;
    }

    private void Type(string s)
    {
        int pos = _target.SelectionStart;
        _target.Text = _target.Text.Insert(pos, s);
        _target.SelectionStart = pos + s.Length;
    }

    private void Repaint()
    {
        foreach (var (btn, lower, upper) in _keys) btn.Text = _shift ? upper : lower;
    }

    private static string ShiftOf(char c)
    {
        int i = "1234567890-=[];',./".IndexOf(c);
        if (i >= 0) return "!@#$%^&*()_+{}:\"<>?"[i].ToString();
        if (char.IsLetter(c)) return c.ToString().ToUpperInvariant();
        return c.ToString();
    }

    protected override bool ShowWithoutActivation => true; // không cướp tiêu điểm của ô mật khẩu
}
