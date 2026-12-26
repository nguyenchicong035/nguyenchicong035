using System.Diagnostics;
using CA05.MaHoa.Core;

namespace CA05.MaHoa.App;

/// <summary>Hộp tiến độ cho thao tác nhiều tệp: % hoàn thành, tốc độ, thời gian còn lại, nút Hủy.</summary>
internal sealed class ProgressForm : Form
{
    private readonly ProgressBar _bar;
    private readonly Label _title;
    private readonly Label _detail;
    private readonly Label _speed;
    private readonly CancellationTokenSource _cts = new();
    public CancellationToken Token => _cts.Token;
    public Exception? Error { get; private set; }
    public bool Completed { get; private set; }

    private readonly Func<IProgress<(int fileIndex, int fileCount, string name, long done, long total)>, CancellationToken, Task> _work;
    private readonly Stopwatch _sw = new();
    private int _curFile = -1;
    private long _fileStartBytes;
    private long _fileStartMs;

    public ProgressForm(string caption,
        Func<IProgress<(int, int, string, long, long)>, CancellationToken, Task> work)
    {
        DpiLayout.Begin(this);
        _work = work;
        Text = caption;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ControlBox = false;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Card;
        Icon = Theme.AppIcon;
        Font = Theme.F(10f);
        ClientSize = new Size(470, 168);

        _title = new Label { Text = caption, Font = Theme.F(11f, FontStyle.Bold), ForeColor = Theme.Navy, AutoSize = false, AutoEllipsis = true, Size = new Size(430, 24), Location = new Point(20, 16) };
        _detail = new Label { Text = "Đang chuẩn bị ...", Font = Theme.F(9f), ForeColor = Theme.Muted, AutoSize = false, AutoEllipsis = true, Size = new Size(430, 18), Location = new Point(20, 44) };
        _bar = new ProgressBar { Location = new Point(20, 68), Size = new Size(430, 18), Style = ProgressBarStyle.Continuous, Maximum = 1000 };
        _speed = new Label { Text = "", Font = Theme.F(9f), ForeColor = Theme.Teal, AutoSize = false, AutoEllipsis = true, Size = new Size(430, 18), Location = new Point(20, 92) };
        var cancel = ThemeButton.Make("Hủy", Color.White, Theme.FromHex("#EEF2F4"), 90, 32);
        cancel.ForeColor = Theme.Text;
        cancel.Location = new Point(360, 120);
        cancel.Click += (_, _) => { _cts.Cancel(); cancel.Enabled = false; _detail.Text = "Đang hủy ..."; };
        Controls.AddRange(new Control[] { _title, _detail, _bar, _speed, cancel });

        Shown += async (_, _) => await RunAsync();
        DpiLayout.End(this);
    }

    private async Task RunAsync()
    {
        _sw.Start();
        var progress = new Progress<(int fi, int fc, string name, long done, long total)>(p =>
        {
            _title.Text = p.fc > 1 ? $"{Text} ({p.fi}/{p.fc})" : (string)Text;
            _detail.Text = p.name;
            _bar.Value = p.total > 0 ? (int)Math.Clamp(p.done * 1000 / p.total, 0, 1000) : 0;

            long nowMs = _sw.ElapsedMilliseconds;
            if (p.fi != _curFile) { _curFile = p.fi; _fileStartBytes = p.done; _fileStartMs = nowMs; }
            long dMs = nowMs - _fileStartMs;
            long dBytes = p.done - _fileStartBytes;
            if (dMs > 300 && dBytes > 0)
            {
                double bps = dBytes * 1000.0 / dMs;
                string sp = OperationHistory.HumanSize((long)bps) + "/giây";
                long remain = Math.Max(0, p.total - p.done);
                string eta = bps > 1 ? FormatTime(remain / bps) : "...";
                _speed.Text = $"{sp}   ·   còn khoảng {eta}";
            }
        });
        try
        {
            await _work(progress, _cts.Token);
            Completed = true;
        }
        catch (OperationCanceledException) { Completed = false; }
        catch (Exception ex) { Error = ex; }
        DialogResult = Error != null ? DialogResult.Abort : (Completed ? DialogResult.OK : DialogResult.Cancel);
        Close();
    }

    private static string FormatTime(double seconds)
    {
        if (seconds < 1) return "dưới 1 giây";
        if (seconds < 60) return $"{seconds:0} giây";
        if (seconds < 3600) return $"{seconds / 60:0} phút {seconds % 60:0} giây";
        return $"{seconds / 3600:0} giờ {seconds % 3600 / 60:0} phút";
    }
}
