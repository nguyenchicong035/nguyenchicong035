using System.Diagnostics;
using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>Trang "Dọn dung lượng": quét thư mục, phân loại theo dung lượng/định dạng, xóa tệp rác chiếm chỗ.</summary>
internal sealed class CleanupTab
{
    private readonly Form _owner;
    private ScanResult? _result;
    private string _folder = "";

    private TextBox _path = null!;
    private ComboBox _catFilter = null!;
    private ComboBox _extFilter = null!;
    private ComboBox _bucketFilter = null!;
    private CheckBox _onlyJunk = null!;
    private ListView _list = null!;
    private Label _summary = null!;
    private Label _barInfo = null!;
    private Panel _chart = null!;
    private readonly ImageList _icons;

    public CleanupTab(Form owner, ImageList icons) { _owner = owner; _icons = icons; }

    public void Build(Control tab)
    {
        var nav = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Bg, Padding = new Padding(8, 7, 8, 5) };
        var pick = ThemeButton.Make("Chọn thư mục", Theme.Navy, Theme.NavyDark, 130, 32);
        pick.Dock = DockStyle.Left;
        pick.Click += (_, _) => PickFolder();
        var scan = ThemeButton.Make("🔍 Quét dung lượng", Theme.Teal, Theme.TealDark, 170, 32);
        scan.Dock = DockStyle.Right;
        scan.Click += (_, _) => Scan();
        _path = new TextBox { Dock = DockStyle.Fill, Font = Theme.F(10f), BorderStyle = BorderStyle.FixedSingle };
        var holder = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 3, 8, 0) };
        holder.Controls.Add(_path);
        nav.Controls.Add(holder); nav.Controls.Add(pick); nav.Controls.Add(scan);

        // Biểu đồ cột dung lượng theo nhóm
        _chart = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Theme.Card };
        _chart.Paint += DrawChart;
        _barInfo = new Label { Dock = DockStyle.Top, Height = 24, AutoEllipsis = true, Font = Theme.F(9f), ForeColor = Theme.Muted, BackColor = Theme.Card, Padding = new Padding(10, 4, 0, 0) };

        // Bộ lọc
        var filter = DpiLayout.Toolbar(Theme.Bg, new Padding(8, 8, 8, 4));
        Label Lbl(string t) => new() { Text = t, AutoSize = true, Font = Theme.F(9f), Margin = new Padding(6, 8, 2, 0), ForeColor = Theme.Text };
        _catFilter = Combo(new[] { "Tất cả nhóm" }, 150);
        _extFilter = Combo(new[] { "Tất cả định dạng" }, 150);
        _bucketFilter = Combo(new[] { "Mọi dung lượng", "Trên 1 GB", "100 MB – 1 GB", "10 – 100 MB", "1 – 10 MB", "Dưới 1 MB" }, 150);
        _onlyJunk = new CheckBox { Text = "Chỉ tệp rác", AutoSize = true, Font = Theme.F(9f, FontStyle.Bold), ForeColor = Theme.Bad, Margin = new Padding(10, 7, 0, 0) };
        foreach (var cb in new[] { _catFilter, _extFilter, _bucketFilter }) cb.SelectedIndexChanged += (_, _) => Render();
        _onlyJunk.CheckedChanged += (_, _) => Render();
        filter.Controls.AddRange(new Control[] { Lbl("Nhóm:"), _catFilter, Lbl("Định dạng:"), _extFilter, Lbl("Dung lượng:"), _bucketFilter, _onlyJunk });

        // Thanh thao tác
        var actions = DpiLayout.Toolbar(Theme.Bg, new Padding(8, 6, 8, 4));
        void Act(string t, Color c, Color h, int w, Action a, Color? fore = null)
        {
            var b = ThemeButton.Make(t, c, h, w, 34);
            if (fore != null) b.ForeColor = fore.Value;
            b.Margin = new Padding(0, 0, 6, 4);
            b.Click += (_, _) => a();
            actions.Controls.Add(b);
        }
        Act("Chọn tất cả tệp rác", Theme.Gold, Theme.FromHex("#C99A2E"), 180, SelectJunk, Theme.Navy);
        Act("🗑 Xóa mục đã chọn", Theme.Red, Theme.FromHex("#B5372C"), 170, DeleteSelected);
        Act("Mở thư mục chứa", Color.White, Theme.FromHex("#EEF2F4"), 150, OpenContaining, Theme.Text);

        _list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, Font = Theme.F(10f), SmallImageList = _icons, CheckBoxes = true };
        _list.Columns.Add("Tên tệp", 300);
        _list.Columns.Add("Dung lượng", 100, HorizontalAlignment.Right);
        _list.Columns.Add("Nhóm", 110);
        _list.Columns.Add("Định dạng", 80);
        _list.Columns.Add("Thư mục", 340);
        _list.Columns.Add("Ngày sửa", 130);
        _list.Columns.Add("Ghi chú", 220);

        _summary = new Label { Dock = DockStyle.Bottom, Height = 28, AutoEllipsis = true, Font = Theme.F(9f), ForeColor = Theme.Text, BackColor = Theme.FromHex("#F7F9FA"), Padding = new Padding(10, 6, 0, 0) };

        tab.Controls.Add(_list);
        tab.Controls.Add(_summary);
        tab.Controls.Add(actions);
        tab.Controls.Add(filter);
        tab.Controls.Add(_barInfo);
        tab.Controls.Add(_chart);
        tab.Controls.Add(nav);
    }

    private static ComboBox Combo(string[] items, int w)
    {
        var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = w, Font = Theme.F(9f), Margin = new Padding(0, 5, 4, 0) };
        cb.Items.AddRange(items);
        cb.SelectedIndex = 0;
        return cb;
    }

    public void SetFolder(string folder)
    {
        _folder = folder;
        _path.Text = folder;
    }

    private void PickFolder()
    {
        using var fbd = new FolderBrowserDialog { SelectedPath = Directory.Exists(_path.Text) ? _path.Text : _folder };
        if (fbd.ShowDialog(_owner) == DialogResult.OK) { _folder = fbd.SelectedPath; _path.Text = _folder; }
    }

    private void Scan()
    {
        string root = _path.Text.Trim();
        if (!Directory.Exists(root)) { Ui.Warn(_owner, "Chưa chọn thư mục hợp lệ để quét."); return; }
        _folder = root;
        ScanResult? res = null;
        using var pf = new ProgressForm("Đang quét dung lượng", async (progress, token) =>
        {
            await Task.Run(() =>
            {
                res = DiskScanner.Scan(root, 0, new Progress<int>(n => progress.Report((1, 1, $"Đã quét {n:n0} tệp ...", n % 100000, 100000))), token);
            }, token);
        });
        pf.ShowDialog(_owner);
        if (pf.Error != null) { Ui.Error(_owner, pf.Error.Message); return; }
        if (res == null) return;
        _result = res;

        _catFilter.Items.Clear();
        _catFilter.Items.Add("Tất cả nhóm");
        foreach (var c in res.Files.Select(f => f.Category).Distinct().OrderBy(c => (int)c))
            _catFilter.Items.Add(DiskScanner.CategoryText(c));
        _catFilter.SelectedIndex = 0;
        _extFilter.Items.Clear();
        _extFilter.Items.Add("Tất cả định dạng");
        foreach (var e in res.Extensions) _extFilter.Items.Add(e);
        _extFilter.SelectedIndex = 0;
        _chart.Invalidate();
        Render();
    }

    private void Render()
    {
        if (_result == null) return;
        IEnumerable<ScannedFile> q = _result.Files;
        if (_catFilter.SelectedIndex > 0)
        {
            string c = (string)_catFilter.SelectedItem!;
            q = q.Where(f => DiskScanner.CategoryText(f.Category) == c);
        }
        if (_extFilter.SelectedIndex > 0)
        {
            string e = (string)_extFilter.SelectedItem!;
            q = q.Where(f => f.Extension.Equals(e, StringComparison.OrdinalIgnoreCase));
        }
        if (_bucketFilter.SelectedIndex > 0)
        {
            string b = (string)_bucketFilter.SelectedItem!;
            q = q.Where(f => DiskScanner.BucketText(f.Bucket) == b);
        }
        if (_onlyJunk.Checked) q = q.Where(f => f.IsJunk);

        var list = q.ToList();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var f in list.Take(5000))
        {
            var it = new ListViewItem(f.Name, f.IsJunk ? "lock" : "file") { Tag = f.Path };
            it.SubItems.Add(OperationHistory.HumanSize(f.Size));
            it.SubItems.Add(DiskScanner.CategoryText(f.Category));
            it.SubItems.Add(f.Extension);
            it.SubItems.Add(f.Folder);
            it.SubItems.Add(f.Modified.ToString("dd/MM/yyyy HH:mm"));
            it.SubItems.Add(f.JunkReason);
            if (f.IsJunk) it.ForeColor = Theme.Bad;
            _list.Items.Add(it);
        }
        _list.EndUpdate();

        long shown = list.Sum(f => f.Size);
        _summary.Text = $"Hiển thị {list.Count:n0} tệp ({OperationHistory.HumanSize(shown)})" +
                        (list.Count > 5000 ? " – chỉ hiện 5000 tệp lớn nhất" : "");
        _barInfo.Text = $"Tổng: {_result.Scanned:n0} tệp · {OperationHistory.HumanSize(_result.TotalSize)}" +
                        $"     |     Tệp rác: {_result.JunkCount:n0} tệp · {OperationHistory.HumanSize(_result.JunkSize)} (có thể xóa để giải phóng chỗ)";
    }

    private void DrawChart(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Card);
        int S(int n) => DpiLayout.Px(_chart, n);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        if (_result == null)
        {
            using var font = Theme.F(9f);
            var area = Rectangle.Inflate(_chart.ClientRectangle, -S(12), -S(6));
            if (area.Width > 0 && area.Height > 0)
                TextRenderer.DrawText(g, "Chọn thư mục và bấm \"Quét dung lượng\" để xem phân loại theo nhóm.", font, area, Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }
        var byCat = _result.SizeByCategory.OrderByDescending(kv => kv.Value).ToList();
        if (byCat.Count == 0) return;
        long max = byCat.Max(kv => kv.Value);
        int x = S(14), gap = S(8), top = S(10), maxH = S(46);
        int cell = (_chart.ClientSize.Width - 2 * x) / byCat.Count;
        if (cell <= 0) return;
        int w = Math.Max(1, cell - gap);
        foreach (var kv in byCat)
        {
            int h = max > 0 ? (int)(maxH * (double)kv.Value / max) : 0;
            var rect = new Rectangle(x, top + (maxH - h), w, Math.Max(h, S(2)));
            using var b = new SolidBrush(kv.Key == FileCategory.TepRac ? Theme.Bad : Theme.Teal);
            g.FillRectangle(b, rect);
            string label = DiskScanner.CategoryText(kv.Key);
            string value = OperationHistory.HumanSize(kv.Value);
            using var lf = Theme.FitFont(g, label, cell, 8f);
            using var vf = Theme.FitFont(g, value, cell, 8f, FontStyle.Bold);
            TextRenderer.DrawText(g, label, lf, new Rectangle(x, top + maxH + S(2), cell, S(14)), Theme.Text, flags);
            TextRenderer.DrawText(g, value, vf, new Rectangle(x, top + maxH + S(16), cell, S(14)), Theme.Navy, flags);
            x += cell;
        }
    }

    private void SelectJunk()
    {
        if (_result == null) { Ui.Info(_owner, "Hãy quét thư mục trước."); return; }
        _onlyJunk.Checked = true;
        Render();
        foreach (ListViewItem it in _list.Items) it.Checked = true;
    }

    private List<string> Checked() => _list.Items.Cast<ListViewItem>().Where(i => i.Checked).Select(i => (string)i.Tag!).ToList();

    private void DeleteSelected()
    {
        var sel = Checked();
        if (sel.Count == 0) { Ui.Info(_owner, "Tích chọn các tệp cần xóa (cột ô vuông bên trái)."); return; }
        long size = sel.Where(File.Exists).Sum(p => { try { return new FileInfo(p).Length; } catch { return 0L; } });
        if (!Ui.Ask(_owner, $"Xóa vĩnh viễn {sel.Count:n0} tệp, giải phóng khoảng {OperationHistory.HumanSize(size)}?\n\n" +
                            "Hãy chắc chắn đây là tệp không quan trọng (tạm, bộ đệm, nhật ký, bản sao lưu…)."))
            return;
        int ok = 0; long freed = 0;
        var errors = new List<string>();
        foreach (var p in sel)
        {
            try { long s = File.Exists(p) ? new FileInfo(p).Length : 0; File.Delete(p); ok++; freed += s; }
            catch (Exception ex) { errors.Add($"{Path.GetFileName(p)}: {ex.Message}"); }
        }
        if (_result != null)
        {
            var remaining = _result.Files.Where(f => File.Exists(f.Path)).ToList();
            _result = _result with { Files = remaining, TotalSize = remaining.Sum(f => f.Size) };
        }
        Render();
        Ui.Info(_owner, $"Đã xóa {ok:n0} tệp, giải phóng {OperationHistory.HumanSize(freed)}." +
                        (errors.Count > 0 ? "\n\nKhông xóa được:\n" + string.Join("\n", errors.Take(8)) : ""));
    }

    private void OpenContaining()
    {
        var sel = _list.SelectedItems.Cast<ListViewItem>().FirstOrDefault()?.Tag as string
                  ?? Checked().FirstOrDefault();
        if (sel == null) { Ui.Info(_owner, "Chọn một tệp."); return; }
        try { Process.Start("explorer.exe", "/select,\"" + sel + "\""); } catch { }
    }
}
