using System.Diagnostics;
using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>Màn hình chính: quản lý tệp (kiểu File Explorer) + mã hóa / giải mã + lịch sử & báo cáo.</summary>
internal sealed class MainForm : Form
{
    private readonly OperationHistory _history = new(AppPaths.History);
    private string _current = "";
    private readonly List<string> _clip = new();
    private bool _cutMode;

    private TextBox _address = null!;
    private TreeView _tree = null!;
    private ListView _list = null!;
    private Label _status = null!;
    private ListView _histList = null!;
    private CleanupTab _cleanup = null!;
    private Label _histSummary = null!;
    private TextBox _histSearch = null!;
    private readonly ImageList _icons = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(20, 20) };

    private readonly string[] _initialFiles;

    public MainForm(string[]? initialFiles = null)
    {
        DpiLayout.Begin(this);
        _initialFiles = initialFiles ?? Array.Empty<string>();
        Text = "CA05 Mã hóa – Mã hóa tệp đầu cuối";
        Icon = Theme.AppIcon;
        BackColor = Theme.Bg;
        Font = Theme.F(9.5f);
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1280, 800);
        AllowDrop = true;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        Shown += (_, _) => { if (_initialFiles.Length > 0) HandleDropped(_initialFiles); };
        BuildIcons();

        var tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.F(10f, FontStyle.Bold), Padding = new Point(12, 6), Multiline = true };
        var tFiles = new TabPage("  🗂  Tệp & Mã hóa  ") { BackColor = Theme.Bg };
        var tClean = new TabPage("  🧹  Dọn dung lượng  ") { BackColor = Theme.Bg };
        var tHist = new TabPage("  🕘  Lịch sử & Báo cáo  ") { BackColor = Theme.Bg };
        tabs.TabPages.Add(tFiles);
        tabs.TabPages.Add(tClean);
        tabs.TabPages.Add(tHist);
        _cleanup = new CleanupTab(this, _icons);
        tabs.SelectedIndexChanged += (_, _) =>
        {
            if (tabs.SelectedTab == tHist) RefreshHistory();
            else if (tabs.SelectedTab == tClean) _cleanup.SetFolder(_current);
        };
        BuildFileTab(DpiLayout.TabBody(tFiles, 310));
        _cleanup.Build(DpiLayout.TabBody(tClean, 440));
        BuildHistoryTab(DpiLayout.TabBody(tHist, 270));
        Controls.Add(tabs);
        Controls.Add(BuildHeader());      // thanh công cụ (tên phần mềm + nút)
        var brandHeader = new VgcaHeader();
        Controls.Add(brandHeader);       // thanh VGCA trên cùng
        void AdaptHeader() => brandHeader.Visible = ClientSize.Height >= DpiLayout.Px(this, 440);
        ClientSizeChanged += (_, _) => AdaptHeader();
        Load += (_, _) => AdaptHeader();

        LoadDrives();
        Navigate(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        DpiLayout.End(this, scrollable: false, minimum: new Size(480, 340));
    }

    // ================================================================== khung
    private Control BuildHeader()
    {
        var flow = DpiLayout.Toolbar(Theme.Navy, new Padding(8, 4, 8, 4));
        var title = new Panel { Width = 320, Height = 48, BackColor = Theme.Navy, Margin = new Padding(0, 0, 10, 0) };
        if (Theme.Logo != null)
            title.Controls.Add(new PictureBox { Image = Theme.Logo, SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(34, 44), Location = new Point(4, 2), BackColor = Theme.Navy });
        title.Controls.Add(new Label { Text = "CA05 MÃ HÓA", Font = Theme.F(14f, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(46, 4), BackColor = Theme.Navy });
        title.Controls.Add(new Label { Text = "Mã hóa tệp đầu cuối · AES-256-GCM", Font = Theme.F(8.5f), ForeColor = Color.FromArgb(201, 216, 227), AutoSize = true, Location = new Point(48, 28), BackColor = Theme.Navy });
        flow.Controls.Add(title);
        flow.SizeChanged += (_, _) => title.Width = Math.Min(DpiLayout.Px(this, 320),
            Math.Max(DpiLayout.Px(this, 240), flow.ClientSize.Width - flow.Padding.Horizontal));

        var update = ThemeButton.Make("↻ Cập nhật", Theme.Teal, Theme.TealDark, 115, 36);
        update.Click += (_, _) => { using var dialog = new UpdateDialog(); dialog.ShowDialog(this); };
        var lockBtn = ThemeButton.Make("🔒 Khóa", Theme.Red, Theme.FromHex("#B5372C"), 92, 36);
        lockBtn.Click += (_, _) => LockApp();
        var chg = ThemeButton.Make("Đổi mật khẩu", Theme.Teal, Theme.TealDark, 120, 36);
        chg.Click += (_, _) => ChangeMaster();
        var gen = ThemeButton.Make("⚙ Tạo mật khẩu", Theme.Gold, Theme.FromHex("#C99A2E"), 140, 36);
        gen.ForeColor = Theme.Navy;
        gen.Click += (_, _) => { using var f = new PasswordGenForm(); f.ShowDialog(this); };
        var shell = ThemeButton.Make(ShellIntegration.IsInstalled() ? "✓ Menu chuột phải" : "Menu chuột phải", Theme.Navy, Theme.NavyDark, 160, 36);
        shell.FlatAppearance.BorderColor = Color.White; shell.FlatAppearance.BorderSize = 1;
        shell.Click += (_, _) => ToggleShell(shell);
        foreach (var b in new[] { update, shell, gen, chg, lockBtn })
        {
            b.Margin = new Padding(0, 6, 6, 6);
            flow.Controls.Add(b);
        }
        return flow;
    }

    private void BuildIcons()
    {
        _icons.Images.Add("folder", Draw(g =>
        {
            using var b = new SolidBrush(Theme.Gold);
            g.FillRectangle(b, 2, 6, 16, 11);
            g.FillRectangle(b, 2, 4, 7, 3);
        }));
        _icons.Images.Add("file", Draw(g =>
        {
            using var b = new SolidBrush(Color.White);
            using var p = new Pen(Theme.Muted);
            g.FillRectangle(b, 4, 2, 12, 16);
            g.DrawRectangle(p, 4, 2, 12, 16);
            g.DrawLine(p, 7, 7, 13, 7); g.DrawLine(p, 7, 10, 13, 10); g.DrawLine(p, 7, 13, 11, 13);
        }));
        _icons.Images.Add("lock", Draw(g =>
        {
            using var b = new SolidBrush(Theme.Teal);
            using var p = new Pen(Theme.Teal, 2);
            g.DrawArc(p, 6, 2, 8, 9, 180, 180);
            g.FillRectangle(b, 4, 8, 12, 10);
            using var w = new SolidBrush(Color.White);
            g.FillEllipse(w, 9, 11, 3, 3);
        }));
        _icons.Images.Add("drive", Draw(g =>
        {
            using var b = new SolidBrush(Theme.Navy);
            g.FillRectangle(b, 2, 7, 16, 8);
            using var o = new SolidBrush(Theme.Ok);
            g.FillEllipse(o, 14, 10, 3, 3);
        }));
    }

    private static Bitmap Draw(Action<Graphics> paint)
    {
        var bmp = new Bitmap(20, 20);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        paint(g);
        return bmp;
    }

    // ================================================================== Trang tệp
    private void BuildFileTab(Control tab)
    {
        // Thanh thao tác
        var actions = DpiLayout.Toolbar(Theme.Bg, new Padding(8, 8, 8, 4));
        void Add(string text, Color c, Color hover, int w, Action act, Color? fore = null)
        {
            var b = ThemeButton.Make(text, c, hover, w, 38);
            if (fore != null) b.ForeColor = fore.Value;
            b.Margin = new Padding(0, 0, 6, 4);
            b.Click += (_, _) => act();
            actions.Controls.Add(b);
        }
        Add("🔒 Mã hóa", Theme.Teal, Theme.TealDark, 120, EncryptSelected);
        Add("🔓 Giải mã", Theme.Navy, Theme.NavyDark, 120, DecryptSelected);
        Add("Sao chép", Color.White, Theme.FromHex("#EEF2F4"), 96, () => SetClip(false), Theme.Text);
        Add("Cắt", Color.White, Theme.FromHex("#EEF2F4"), 70, () => SetClip(true), Theme.Text);
        Add("Dán", Color.White, Theme.FromHex("#EEF2F4"), 70, Paste, Theme.Text);
        Add("Đổi tên", Color.White, Theme.FromHex("#EEF2F4"), 86, RenameSelected, Theme.Text);
        Add("Thư mục mới", Color.White, Theme.FromHex("#EEF2F4"), 110, NewFolder, Theme.Text);
        Add("Xóa", Theme.Red, Theme.FromHex("#B5372C"), 70, DeleteSelected);

        // Thanh địa chỉ
        var nav = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Bg, Padding = new Padding(8, 6, 8, 6) };
        var up = ThemeButton.Make("⬆ Lên", Theme.Navy, Theme.NavyDark, 76, 30);
        up.Dock = DockStyle.Left;
        up.Click += (_, _) => { var p = Directory.GetParent(_current); if (p != null) Navigate(p.FullName); };
        var refresh = ThemeButton.Make("⟳", Theme.Navy, Theme.NavyDark, 42, 30);
        refresh.Dock = DockStyle.Right;
        refresh.Click += (_, _) => RefreshList();
        _address = new TextBox { Dock = DockStyle.Fill, Font = Theme.F(11f), BorderStyle = BorderStyle.FixedSingle };
        _address.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Navigate(_address.Text.Trim()); } };
        var addrHolder = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 2, 8, 0) };
        addrHolder.Controls.Add(_address);
        nav.Controls.Add(addrHolder);
        nav.Controls.Add(up);
        nav.Controls.Add(refresh);

        // Cây thư mục + danh sách tệp
        var split = new SplitContainer { Dock = DockStyle.Fill, Size = new Size(800, 400), SplitterDistance = 240, BackColor = Theme.Line };
        _tree = new TreeView { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Font = Theme.F(10f), ImageList = _icons, HideSelection = false, FullRowSelect = true, ShowLines = false };
        _tree.BeforeExpand += (_, e) => ExpandNode(e.Node!);
        _tree.NodeMouseClick += (_, e) => { if (e.Node?.Tag is string p) Navigate(p); };
        split.Panel1.Controls.Add(_tree);

        _list = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None,
            SmallImageList = _icons, Font = Theme.F(10f), AllowColumnReorder = true, HideSelection = false,
        };
        _list.Columns.Add("Tên", 380);
        _list.Columns.Add("Dung lượng", 110, HorizontalAlignment.Right);
        _list.Columns.Add("Loại", 150);
        _list.Columns.Add("Ngày sửa đổi", 150);
        _list.DoubleClick += (_, _) => OpenSelected();
        _list.SelectedIndexChanged += (_, _) => UpdateStatus();
        _list.KeyDown += OnListKey;
        _list.ColumnClick += (_, e) => SortBy(e.Column);
        _list.ContextMenuStrip = BuildContextMenu();
        split.Panel2.Controls.Add(_list);

        _status = new Label { Dock = DockStyle.Bottom, Height = 28, Font = Theme.F(9f), AutoEllipsis = true, ForeColor = Theme.Text, BackColor = Theme.FromHex("#F7F9FA"), Padding = new Padding(10, 6, 0, 0) };

        tab.Controls.Add(split);
        tab.Controls.Add(_status);
        tab.Controls.Add(nav);
        tab.Controls.Add(actions);
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var m = new ContextMenuStrip { Font = Theme.F(10f) };
        m.Items.Add("🔒 Mã hóa", null, (_, _) => EncryptSelected());
        m.Items.Add("🔓 Giải mã", null, (_, _) => DecryptSelected());
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Sao chép  (Ctrl+C)", null, (_, _) => SetClip(false));
        m.Items.Add("Cắt  (Ctrl+X)", null, (_, _) => SetClip(true));
        m.Items.Add("Dán  (Ctrl+V)", null, (_, _) => Paste());
        m.Items.Add("Đổi tên  (F2)", null, (_, _) => RenameSelected());
        m.Items.Add("Xóa  (Delete)", null, (_, _) => DeleteSelected());
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Mở thư mục trong Windows", null, (_, _) => { try { Process.Start("explorer.exe", _current); } catch { } });
        return m;
    }

    private void OnListKey(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.C) SetClip(false);
        else if (e.Control && e.KeyCode == Keys.X) SetClip(true);
        else if (e.Control && e.KeyCode == Keys.V) Paste();
        else if (e.Control && e.KeyCode == Keys.A) { foreach (ListViewItem i in _list.Items) i.Selected = true; }
        else if (e.KeyCode == Keys.Delete) DeleteSelected();
        else if (e.KeyCode == Keys.F2) RenameSelected();
        else if (e.KeyCode == Keys.F5) RefreshList();
        else if (e.KeyCode == Keys.Enter) OpenSelected();
        else if (e.KeyCode == Keys.Back) { var p = Directory.GetParent(_current); if (p != null) Navigate(p.FullName); }
        else return;
        e.Handled = true;
    }

    // ================================================================== duyệt thư mục
    private void LoadDrives()
    {
        _tree.Nodes.Clear();
        AddRoot("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "folder");
        AddRoot("Tài liệu", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "folder");
        string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(dl)) AddRoot("Tải xuống", dl, "folder");
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady) continue;
                string label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Ổ đĩa" : d.VolumeLabel;
                string kind = d.DriveType == DriveType.Removable ? " (USB)" : "";
                AddRoot($"{label}{kind} ({d.Name.TrimEnd('\\')}) – trống {OperationHistory.HumanSize(d.AvailableFreeSpace)}", d.RootDirectory.FullName, "drive");
            }
            catch { /* ổ không sẵn sàng */ }
        }
    }

    private void AddRoot(string text, string path, string icon)
    {
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
        var n = new TreeNode(text) { Tag = path, ImageKey = icon, SelectedImageKey = icon };
        n.Nodes.Add(new TreeNode("…"));
        _tree.Nodes.Add(n);
    }

    private void ExpandNode(TreeNode node)
    {
        if (node.Nodes.Count != 1 || node.Nodes[0].Tag != null) return;
        node.Nodes.Clear();
        try
        {
            foreach (var d in new DirectoryInfo((string)node.Tag!).EnumerateDirectories().OrderBy(x => x.Name))
            {
                if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                var c = new TreeNode(d.Name) { Tag = d.FullName, ImageKey = "folder", SelectedImageKey = "folder" };
                c.Nodes.Add(new TreeNode("…"));
                node.Nodes.Add(c);
            }
        }
        catch { /* không có quyền đọc */ }
    }

    private void Navigate(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path));
            if (!Directory.Exists(path)) { Ui.Warn(this, "Không tìm thấy thư mục:\n" + path); _address.Text = _current; return; }
            _current = path;
            _address.Text = path;
            RefreshList();
        }
        catch (Exception ex) { Ui.Error(this, ex.Message); }
    }

    private int _sortCol;
    private bool _sortDesc;

    private void SortBy(int col)
    {
        _sortDesc = _sortCol == col && !_sortDesc;
        _sortCol = col;
        RefreshList();
    }

    private void RefreshList()
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        try
        {
            var di = new DirectoryInfo(_current);
            var dirs = di.EnumerateDirectories().Where(d => (d.Attributes & FileAttributes.Hidden) == 0).ToList();
            var files = di.EnumerateFiles().Where(f => (f.Attributes & FileAttributes.Hidden) == 0).ToList();
            IEnumerable<FileInfo> fs = _sortCol switch
            {
                1 => files.OrderBy(f => f.Length),
                2 => files.OrderBy(f => f.Extension),
                3 => files.OrderBy(f => f.LastWriteTime),
                _ => files.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase),
            };
            IEnumerable<DirectoryInfo> ds = _sortCol == 3 ? dirs.OrderBy(d => d.LastWriteTime) : dirs.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase);
            if (_sortDesc) { fs = fs.Reverse(); ds = ds.Reverse(); }

            foreach (var d in ds)
            {
                var it = new ListViewItem(d.Name, "folder") { Tag = d.FullName };
                it.SubItems.Add("");
                it.SubItems.Add("Thư mục");
                it.SubItems.Add(d.LastWriteTime.ToString("dd/MM/yyyy HH:mm"));
                _list.Items.Add(it);
            }
            foreach (var f in fs)
            {
                bool enc = f.Name.EndsWith(FileCrypto.Extension, StringComparison.OrdinalIgnoreCase);
                var it = new ListViewItem(f.Name, enc ? "lock" : "file") { Tag = f.FullName };
                it.SubItems.Add(OperationHistory.HumanSize(f.Length));
                it.SubItems.Add(enc ? "Tệp đã mã hóa" : (f.Extension.Length > 0 ? "Tệp " + f.Extension.TrimStart('.').ToUpperInvariant() : "Tệp"));
                it.SubItems.Add(f.LastWriteTime.ToString("dd/MM/yyyy HH:mm"));
                if (enc) it.ForeColor = Theme.Teal;
                _list.Items.Add(it);
            }
        }
        catch (UnauthorizedAccessException) { Ui.Warn(this, "Không có quyền đọc thư mục này."); }
        catch (Exception ex) { Ui.Error(this, ex.Message); }
        finally { _list.EndUpdate(); }
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        int n = _list.Items.Count;
        var sel = SelectedPaths();
        long size = sel.Where(File.Exists).Sum(p => { try { return new FileInfo(p).Length; } catch { return 0L; } });
        string clip = _clip.Count > 0 ? $"   •   Bộ nhớ tạm: {_clip.Count} mục ({(_cutMode ? "cắt" : "sao chép")})" : "";
        _status.Text = sel.Count > 0
            ? $"{n} mục   •   Đã chọn {sel.Count} ({OperationHistory.HumanSize(size)}){clip}"
            : $"{n} mục{clip}";
    }

    private List<string> SelectedPaths() => _list.SelectedItems.Cast<ListViewItem>().Select(i => (string)i.Tag!).ToList();

    private void OpenSelected()
    {
        var sel = SelectedPaths();
        if (sel.Count != 1) return;
        string p = sel[0];
        if (Directory.Exists(p)) Navigate(p);
        else if (p.EndsWith(FileCrypto.Extension, StringComparison.OrdinalIgnoreCase)) DecryptSelected();
    }

    // ================================================================== sao chép / cắt / dán / xóa / đổi tên
    private void SetClip(bool cut)
    {
        var sel = SelectedPaths();
        if (sel.Count == 0) { Ui.Info(this, "Chọn tệp hoặc thư mục trước."); return; }
        _clip.Clear();
        _clip.AddRange(sel);
        _cutMode = cut;
        UpdateStatus();
    }

    private void Paste()
    {
        if (_clip.Count == 0) { Ui.Info(this, "Bộ nhớ tạm đang trống – chọn mục rồi bấm Sao chép hoặc Cắt."); return; }
        int ok = 0;
        var errors = new List<string>();
        foreach (var src in _clip.ToList())
        {
            try
            {
                string name = Path.GetFileName(src.TrimEnd(Path.DirectorySeparatorChar));
                string dst = UniquePath(Path.Combine(_current, name));
                if (Directory.Exists(src))
                {
                    if (IsSubPath(_current, src)) throw new IOException("Không thể dán thư mục vào chính nó.");
                    if (_cutMode) Directory.Move(src, dst); else CopyDir(src, dst);
                }
                else if (File.Exists(src))
                {
                    if (_cutMode) File.Move(src, dst); else File.Copy(src, dst);
                }
                ok++;
            }
            catch (Exception ex) { errors.Add($"{Path.GetFileName(src)}: {ex.Message}"); }
        }
        if (_cutMode) _clip.Clear();
        RefreshList();
        if (errors.Count > 0) Ui.Warn(this, $"Đã dán {ok} mục. Lỗi:\n" + string.Join("\n", errors.Take(10)));
    }

    private static bool IsSubPath(string child, string parent)
    {
        var c = Path.GetFullPath(child).TrimEnd('\\') + "\\";
        var p = Path.GetFullPath(parent).TrimEnd('\\') + "\\";
        return c.StartsWith(p, StringComparison.OrdinalIgnoreCase);
    }

    private static void CopyDir(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
    }

    private static string UniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path)!;
        string name = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        if (name.EndsWith(".ca05enc", StringComparison.OrdinalIgnoreCase) || path.EndsWith(FileCrypto.Extension, StringComparison.OrdinalIgnoreCase))
        {
            // "a.docx.ca05enc" -> "a (1).docx.ca05enc"
            string inner = Path.GetFileNameWithoutExtension(path);
            name = Path.GetFileNameWithoutExtension(inner);
            ext = Path.GetExtension(inner) + ext;
        }
        for (int i = 1; ; i++)
        {
            string p = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
    }

    private void DeleteSelected()
    {
        var sel = SelectedPaths();
        if (sel.Count == 0) return;
        if (!Ui.Ask(this, $"Xóa vĩnh viễn {sel.Count} mục đã chọn?\n\n" + string.Join("\n", sel.Take(8).Select(Path.GetFileName)) + (sel.Count > 8 ? "\n…" : "")))
            return;
        var errors = new List<string>();
        foreach (var p in sel)
        {
            try
            {
                if (Directory.Exists(p)) Directory.Delete(p, true);
                else File.Delete(p);
            }
            catch (Exception ex) { errors.Add($"{Path.GetFileName(p)}: {ex.Message}"); }
        }
        RefreshList();
        if (errors.Count > 0) Ui.Warn(this, "Không xóa được:\n" + string.Join("\n", errors.Take(10)));
    }

    private void RenameSelected()
    {
        var sel = SelectedPaths();
        if (sel.Count != 1) { Ui.Info(this, "Chọn một mục để đổi tên."); return; }
        string p = sel[0];
        string old = Path.GetFileName(p);
        string? nw = InputBox("Đổi tên", "Tên mới:", old);
        if (string.IsNullOrWhiteSpace(nw) || nw == old) return;
        if (nw.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Ui.Warn(this, "Tên chứa ký tự không hợp lệ."); return; }
        try
        {
            string dst = Path.Combine(Path.GetDirectoryName(p)!, nw);
            if (Directory.Exists(p)) Directory.Move(p, dst); else File.Move(p, dst);
            RefreshList();
        }
        catch (Exception ex) { Ui.Error(this, ex.Message); }
    }

    private void NewFolder()
    {
        string? name = InputBox("Thư mục mới", "Tên thư mục:", "Thư mục mới");
        if (string.IsNullOrWhiteSpace(name)) return;
        try { Directory.CreateDirectory(UniquePath(Path.Combine(_current, name.Trim()))); RefreshList(); }
        catch (Exception ex) { Ui.Error(this, ex.Message); }
    }

    private string? InputBox(string title, string label, string value)
    {
        using var f = new Form();
        DpiLayout.Begin(f);
        f.Text = title;
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.StartPosition = FormStartPosition.CenterParent;
        f.ClientSize = new Size(420, 130);
        f.MaximizeBox = f.MinimizeBox = false;
        f.BackColor = Theme.Bg;
        f.Font = Theme.F(10f);
        f.Icon = Theme.AppIcon;
        f.Controls.Add(new Label { Text = label, AutoSize = true, Location = new Point(16, 14) });
        var tb = new TextBox { Text = value, Location = new Point(16, 38), Width = 388, Font = Theme.F(11f) };
        var ok = ThemeButton.Make("Đồng ý", Theme.Teal, Theme.TealDark, 100, 34);
        ok.Location = new Point(304, 82);
        ok.DialogResult = DialogResult.OK;
        f.Controls.Add(tb);
        f.Controls.Add(ok);
        f.AcceptButton = ok;
        DpiLayout.End(f);
        f.Shown += (_, _) => { tb.Focus(); tb.SelectAll(); };
        return f.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
    }

    // ================================================================== mã hóa / giải mã
    private void EncryptSelected() => EncryptPaths(SelectedPaths());

    private void EncryptPaths(List<string> paths)
    {
        var items = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (items.Count == 0) { Ui.Info(this, "Chọn tệp hoặc thư mục để mã hóa."); return; }
        var already = items.Where(p => File.Exists(p) && p.EndsWith(FileCrypto.Extension, StringComparison.OrdinalIgnoreCase)).ToList();
        if (already.Count > 0 && !Ui.Ask(this, $"{already.Count} tệp đã ở dạng mã hóa. Vẫn mã hóa thêm một lớp?"))
            items = items.Except(already).ToList();
        if (items.Count == 0) return;

        using var dlg = new PasswordPromptForm(encrypt: true, items.Count);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        string pw = dlg.Password;
        bool shred = dlg.ShredOriginal;
        bool compress = dlg.Compress;
        string keyId = PasswordTools.Fingerprint(pw);
        int done = 0;

        RunWork("Đang mã hóa", items, (path, i, report, token) =>
        {
            bool isDir = Directory.Exists(path);
            string baseName = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar));
            string folder = Path.GetDirectoryName(path.TrimEnd(Path.DirectorySeparatorChar))!;
            string output = UniquePath(Path.Combine(folder, baseName + FileCrypto.Extension));
            long size = isDir ? DirSize(path) : new FileInfo(path).Length;
            try
            {
                FileTask.EncryptPath(path, output, pw, compress, progress: (d, t) => report(baseName, d, t), token: token);
                string note = string.Join(" · ", new[] { isDir ? "Thư mục" : "", compress ? "nén" : "" }.Where(s => s.Length > 0));
                if (shred)
                {
                    if (isDir)
                    {
                        foreach (var f in Directory.GetFiles(path, "*", SearchOption.AllDirectories)) SecureShred.Wipe(f, 3, token: token);
                        try { Directory.Delete(path, true); } catch { }
                    }
                    else SecureShred.Wipe(path, 3, token: token);
                    note = (note.Length > 0 ? note + " · " : "") + "đã xóa an toàn tệp gốc";
                }
                _history.Append(new HistoryEntry { Kind = OpKind.MaHoa, FileName = baseName, Size = size, OutputName = Path.GetFileName(output), KeyId = keyId, Note = note });
                done++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _history.Append(new HistoryEntry { Kind = OpKind.MaHoa, FileName = baseName, Size = size, Success = false, Note = ex.Message });
                throw;
            }
        });
        if (done > 0)
            Ui.Info(this, $"✓ Đã mã hóa {done}/{items.Count} mục (đuôi {FileCrypto.Extension}).\n\n" +
                          "⚠ Hãy nhớ mật khẩu: quên mật khẩu sẽ KHÔNG mở lại được.");
    }

    private static long DirSize(string dir)
    {
        try { return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum(f => { try { return new FileInfo(f).Length; } catch { return 0L; } }); }
        catch { return 0; }
    }

    private void DecryptSelected() => DecryptPaths(SelectedPaths());

    private void DecryptPaths(List<string> paths)
    {
        var files = paths.Where(f => File.Exists(f) && FileCrypto.IsEncryptedFile(f)).ToList();
        if (files.Count == 0) { Ui.Info(this, $"Chọn tệp đã mã hóa ({FileCrypto.Extension}) để giải mã."); return; }

        using var dlg = new PasswordPromptForm(encrypt: false, files.Count);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        string pw = dlg.Password;
        int done = 0;

        RunWork("Đang giải mã", files, (file, i, report, token) =>
        {
            string folder = Path.GetDirectoryName(file)!;
            long size = new FileInfo(file).Length;
            try
            {
                var r = FileTask.DecryptPath(file, folder, pw, (d, t) => report(Path.GetFileName(file), d, t), token);
                _history.Append(new HistoryEntry { Kind = OpKind.GiaiMa, FileName = Path.GetFileName(file), Size = size, OutputName = Path.GetFileName(r.OutputPath.TrimEnd(Path.DirectorySeparatorChar)), KeyId = PasswordTools.Fingerprint(pw), Note = r.IsFolder ? "Thư mục" : "" });
                done++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _history.Append(new HistoryEntry { Kind = OpKind.GiaiMa, FileName = Path.GetFileName(file), Size = size, Success = false, Note = ex.Message });
                throw;
            }
        });
        if (done > 0) Ui.Info(this, $"✓ Đã giải mã {done}/{files.Count} tệp.");
    }

    // ================================================================== kéo - thả & menu chuột phải
    private static void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths) HandleDropped(paths);
    }

    private void HandleDropped(string[] paths)
    {
        var list = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (list.Count == 0) return;
        bool allEnc = list.All(p => File.Exists(p) && FileCrypto.IsEncryptedFile(p));
        try
        {
            string first = list[0];
            Navigate(Directory.Exists(first) ? Path.GetDirectoryName(first.TrimEnd(Path.DirectorySeparatorChar))! : Path.GetDirectoryName(first)!);
        }
        catch { }
        if (allEnc) DecryptPaths(list); else EncryptPaths(list);
    }

    private void ToggleShell(Button b)
    {
        try
        {
            if (ShellIntegration.IsInstalled())
            {
                ShellIntegration.Uninstall();
                b.Text = "Menu chuột phải";
                Ui.Info(this, "Đã gỡ mục \"Mã hóa bằng CA05\" khỏi menu chuột phải.");
            }
            else
            {
                ShellIntegration.Install();
                b.Text = "✓ Menu chuột phải";
                Ui.Info(this, "Đã thêm \"Mã hóa bằng CA05\" vào menu chuột phải của tệp và thư mục.");
            }
        }
        catch (Exception ex) { Ui.Error(this, ex.Message); }
    }

    private delegate void Reporter(string name, long done, long total);

    private void RunWork(string caption, List<string> files, Action<string, int, Reporter, CancellationToken> perFile)
    {
        using var pf = new ProgressForm(caption, async (progress, token) =>
        {
            await Task.Run(() =>
            {
                for (int i = 0; i < files.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    int idx = i;
                    perFile(files[i], i, (n, d, t) => progress.Report((idx + 1, files.Count, n, d, t)), token);
                }
            }, token);
        });
        pf.ShowDialog(this);
        if (pf.Error != null)
        {
            string msg = pf.Error switch
            {
                CryptoAuthException => "Sai mật khẩu, hoặc tệp đã bị sửa đổi / hỏng.",
                CryptoFormatException f => f.Message,
                _ => pf.Error.Message,
            };
            Ui.Error(this, msg);
        }
        RefreshList();
    }

    // ================================================================== Lịch sử & báo cáo
    private void BuildHistoryTab(Control tab)
    {
        var bar = DpiLayout.Toolbar(Theme.Bg, new Padding(8, 8, 8, 4));
        void Add(string text, Color c, Color hover, int w, Action act, Color? fore = null)
        {
            var b = ThemeButton.Make(text, c, hover, w, 38);
            if (fore != null) b.ForeColor = fore.Value;
            b.Margin = new Padding(0, 0, 6, 4);
            b.Click += (_, _) => act();
            bar.Controls.Add(b);
        }
        Add("⟳ Làm mới", Theme.Navy, Theme.NavyDark, 110, RefreshHistory);
        Add("📄 Xuất báo cáo HTML", Theme.Teal, Theme.TealDark, 180, () => Export(html: true));
        Add("📊 Xuất Excel (CSV)", Theme.Teal, Theme.TealDark, 170, () => Export(html: false));
        Add("Mở thư mục báo cáo", Color.White, Theme.FromHex("#EEF2F4"), 170, () => { try { Process.Start("explorer.exe", AppPaths.ReportsDir); } catch { } }, Theme.Text);
        Add("Xóa nhật ký", Theme.Red, Theme.FromHex("#B5372C"), 120, ClearHistory);

        var top = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Bg, Padding = new Padding(10, 6, 10, 4) };
        _histSummary = new Label { Dock = DockStyle.Fill, AutoSize = false, AutoEllipsis = true, Font = Theme.F(10f, FontStyle.Bold), ForeColor = Theme.Navy, TextAlign = ContentAlignment.MiddleLeft };
        _histSearch = new TextBox { Dock = DockStyle.Right, Width = 190, Font = Theme.F(10f), PlaceholderText = "Tìm theo tên tệp ..." };
        _histSearch.TextChanged += (_, _) => RefreshHistory();
        top.Controls.Add(_histSummary);
        top.Controls.Add(_histSearch);

        _histList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, Font = Theme.F(10f), SmallImageList = _icons };
        _histList.Columns.Add("Thời gian", 160);
        _histList.Columns.Add("Thao tác", 100);
        _histList.Columns.Add("Tệp", 300);
        _histList.Columns.Add("Dung lượng", 100, HorizontalAlignment.Right);
        _histList.Columns.Add("Tệp kết quả", 280);
        _histList.Columns.Add("Kết quả", 110);
        _histList.Columns.Add("Người dùng", 120);

        tab.Controls.Add(_histList);
        tab.Controls.Add(top);
        tab.Controls.Add(bar);
    }

    private List<HistoryEntry> FilteredHistory()
    {
        string q = _histSearch?.Text.Trim() ?? "";
        return _history.ReadAll()
            .Where(e => q.Length == 0 || e.FileName.Contains(q, StringComparison.CurrentCultureIgnoreCase) || e.OutputName.Contains(q, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(e => e.TimeUtc).ToList();
    }

    private void RefreshHistory()
    {
        var all = FilteredHistory();
        _histList.BeginUpdate();
        _histList.Items.Clear();
        foreach (var e in all)
        {
            var it = new ListViewItem(e.TimeLocal.ToString("dd/MM/yyyy HH:mm:ss"), e.Kind == OpKind.MaHoa ? "lock" : "file");
            it.SubItems.Add(e.KindText);
            it.SubItems.Add(e.FileName);
            it.SubItems.Add(OperationHistory.HumanSize(e.Size));
            it.SubItems.Add(e.OutputName);
            it.SubItems.Add(e.Success ? "Thành công" : "Thất bại");
            it.SubItems.Add(e.User);
            if (!e.Success) it.ForeColor = Theme.Bad;
            else if (e.Kind == OpKind.MaHoa) it.ForeColor = Theme.Teal;
            _histList.Items.Add(it);
        }
        _histList.EndUpdate();
        int enc = all.Count(e => e.Kind == OpKind.MaHoa && e.Success);
        int dec = all.Count(e => e.Kind == OpKind.GiaiMa && e.Success);
        int fail = all.Count(e => !e.Success);
        _histSummary.Text = $"Đã mã hóa: {enc} tệp     Đã giải mã: {dec}     Thất bại: {fail}";
    }

    private void Export(bool html)
    {
        var entries = FilteredHistory();
        if (entries.Count == 0) { Ui.Info(this, "Chưa có thao tác nào để xuất báo cáo."); return; }
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        using var sfd = new SaveFileDialog
        {
            InitialDirectory = AppPaths.ReportsDir,
            FileName = $"BaoCao_MaHoa_{Environment.MachineName}_{stamp}" + (html ? ".html" : ".csv"),
            Filter = html ? "Báo cáo HTML (*.html)|*.html" : "Excel CSV (*.csv)|*.csv",
        };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (html) OperationHistory.ExportHtml(sfd.FileName, entries);
            else OperationHistory.ExportCsv(sfd.FileName, entries);
            if (Ui.Ask(this, "Đã xuất báo cáo:\n" + sfd.FileName + "\n\nMở báo cáo ngay?"))
                Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
        }
        catch (Exception ex) { Ui.Error(this, ex.Message); }
    }

    private void ClearHistory()
    {
        if (!Ui.Ask(this, "Xóa toàn bộ nhật ký mã hóa / giải mã trên máy này?\n(Không ảnh hưởng tới các tệp.)")) return;
        _history.Clear();
        RefreshHistory();
    }

    // ================================================================== tài khoản
    private void ChangeMaster()
    {
        string? old = InputPassword("Đổi mật khẩu đăng nhập", "Mật khẩu hiện tại:");
        if (old == null) return;
        if (MasterPassword.Verify(old) != MasterPassword.Result.Ok) { Ui.Warn(this, "Mật khẩu hiện tại không đúng."); return; }
        string? n1 = InputPassword("Đổi mật khẩu đăng nhập", "Mật khẩu mới (ít nhất 6 ký tự):");
        if (n1 == null) return;
        if (n1.Length < 6) { Ui.Warn(this, "Mật khẩu cần ít nhất 6 ký tự."); return; }
        string? n2 = InputPassword("Đổi mật khẩu đăng nhập", "Nhập lại mật khẩu mới:");
        if (n2 != n1) { Ui.Warn(this, "Hai lần nhập không khớp."); return; }
        MasterPassword.Change(old, n1);
        Ui.Info(this, "✓ Đã đổi mật khẩu đăng nhập.");
    }

    private string? InputPassword(string title, string label)
    {
        using var f = new Form();
        DpiLayout.Begin(f);
        f.Text = title;
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.StartPosition = FormStartPosition.CenterParent;
        f.ClientSize = new Size(420, 136);
        f.MaximizeBox = f.MinimizeBox = false;
        f.BackColor = Theme.Bg;
        f.Font = Theme.F(10f);
        f.Icon = Theme.AppIcon;
        f.Controls.Add(new Label { Text = label, AutoSize = true, Location = new Point(16, 14) });
        var pb = new PasswordBox(388) { Location = new Point(16, 38) };
        var ok = ThemeButton.Make("Đồng ý", Theme.Teal, Theme.TealDark, 100, 34);
        ok.Location = new Point(304, 88);
        ok.DialogResult = DialogResult.OK;
        f.Controls.Add(pb);
        f.Controls.Add(ok);
        f.AcceptButton = ok;
        DpiLayout.End(f);
        f.Shown += (_, _) => pb.Text.Focus();
        return f.ShowDialog(this) == DialogResult.OK ? pb.Text.Text : null;
    }

    private void LockApp()
    {
        Hide();
        using var login = new LoginForm();
        if (login.ShowDialog() == DialogResult.OK) { Show(); Activate(); }
        else Close();
    }
}
