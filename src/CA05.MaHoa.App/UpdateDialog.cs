using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

internal sealed class UpdateDialog : Form
{
    private readonly Label _message;
    private readonly ThemeButton _download;
    private ReleaseUpdates.Release? _release;
    private readonly CancellationTokenSource _closing = new();
    private readonly HttpClient _client = new() { Timeout = TimeSpan.FromMinutes(5) };

    public UpdateDialog()
    {
        DpiLayout.Begin(this);
        Text = "Cập nhật CA05 Mã hóa";
        Icon = Theme.AppIcon;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, 230);
        MinimumSize = new Size(360, 230);
        BackColor = Theme.Bg;
        Font = Theme.F(10f);
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(20) };
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.Controls.Add(new Label { Text = "Kiểm tra cập nhật", AutoSize = true, Font = Theme.F(16, FontStyle.Bold), ForeColor = Theme.Navy });
        _message = new Label { Text = "Đang kiểm tra bản phát hành mới…", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Text };
        body.Controls.Add(_message);
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = true };
        var close = ThemeButton.Make("Đóng", Theme.Navy, Theme.NavyDark, 90, 36);
        close.Click += (_, _) => Close();
        _download = ThemeButton.Make("Tải bản mới", Theme.Teal, Theme.TealDark, 120, 36);
        _download.Enabled = false;
        _download.Click += async (_, _) => await DownloadAsync();
        var releases = ThemeButton.Make("Trang phát hành", Color.White, Theme.Line, 140, 36);
        releases.ForeColor = Theme.Text;
        releases.Click += (_, _) => OpenReleases();
        buttons.Controls.Add(close);
        buttons.Controls.Add(_download);
        buttons.Controls.Add(releases);
        body.Controls.Add(buttons);
        Controls.Add(body);
        DpiLayout.End(this, scrollable: false);
        Shown += async (_, _) => await CheckAsync();
    }

    private async Task CheckAsync()
    {
        try
        {
            _release = await ReleaseUpdates.CheckAsync(_client, _closing.Token);
            var current = typeof(UpdateDialog).Assembly.GetName().Version ?? new Version(0, 0);
            if (_release.Version <= current)
                _message.Text = $"Bạn đang dùng bản mới nhất (v{current.ToString(3)}).";
            else
            {
                _message.Text = $"Đã có phiên bản v{_release.Version} (hiện tại: v{current.ToString(3)}). Tải tệp EXE đã xác minh SHA-256?";
                _download.Enabled = true;
            }
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested) { }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            _message.Text = "Không kiểm tra được cập nhật. Hãy thử lại hoặc mở trang phát hành.";
        }
    }

    private async Task DownloadAsync()
    {
        if (_release == null) return;
        _download.Enabled = false;
        _message.Text = "Đang tải và xác minh SHA-256…";
        try
        {
            string downloads = GetDownloadsDirectory();
            string path = await ReleaseUpdates.DownloadAsync(_client, _release, downloads, _closing.Token);
            _message.Text = "Đã tải và xác minh bản cập nhật. Thoát CA05 rồi chạy tệp EXE mới trong Downloads. Giữ bản cũ đến khi kiểm tra xong.";
            if (Ui.Ask(this, "Đã tải bản mới vào Downloads:\n" + path + "\n\nMở thư mục chứa bản cập nhật?"))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested) { }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            _message.Text = "Không thể tải hoặc xác minh bản cập nhật: " + ex.Message;
            _download.Enabled = true;
        }
    }

    private static string GetDownloadsDirectory()
    {
        var folderId = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(in folderId, 0, IntPtr.Zero, out var path) == 0)
        {
            try { return Marshal.PtrToStringUni(path)!; }
            finally { Marshal.FreeCoTaskMem(path); }
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(in Guid folderId, uint flags, IntPtr token, out IntPtr path);

    private void OpenReleases()
    {
        try { Process.Start(new ProcessStartInfo(ReleaseUpdates.ReleasesUrl) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { Ui.Warn(this, "Không mở được trình duyệt. Hãy truy cập trang phát hành GitHub của CA05."); }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _closing.Cancel();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _client.Dispose(); _closing.Dispose(); }
        base.Dispose(disposing);
    }
}
