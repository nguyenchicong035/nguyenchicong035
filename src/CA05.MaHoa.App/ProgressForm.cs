namespace CA05.MaHoa.App;

/// <summary>Hộp tiến độ cho thao tác mã hóa / giải mã nhiều tệp, có nút Hủy.</summary>
internal sealed class ProgressForm : Form
{
    private readonly ProgressBar _bar;
    private readonly Label _title;
    private readonly Label _detail;
    private readonly CancellationTokenSource _cts = new();
    public CancellationToken Token => _cts.Token;
    public Exception? Error { get; private set; }
    public bool Completed { get; private set; }

    private readonly Func<IProgress<(int fileIndex, int fileCount, string name, long done, long total)>, CancellationToken, Task> _work;

    public ProgressForm(string caption,
        Func<IProgress<(int, int, string, long, long)>, CancellationToken, Task> work)
    {
        _work = work;
        Text = caption;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ControlBox = false;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Card;
        Icon = Theme.AppIcon;
        Font = Theme.F(10f);
        ClientSize = new Size(460, 150);

        _title = new Label { Text = caption, Font = Theme.F(11f, FontStyle.Bold), ForeColor = Theme.Navy, AutoSize = true, Location = new Point(20, 18) };
        _detail = new Label { Text = "Đang chuẩn bị ...", Font = Theme.F(9f), ForeColor = Theme.Muted, AutoSize = false, Size = new Size(420, 20), Location = new Point(20, 46) };
        _bar = new ProgressBar { Location = new Point(20, 72), Size = new Size(420, 18), Style = ProgressBarStyle.Continuous, Maximum = 1000 };
        var cancel = ThemeButton.Make("Hủy", Color.White, Theme.FromHex("#EEF2F4"), 90, 32);
        cancel.ForeColor = Theme.Text;
        cancel.Location = new Point(350, 104);
        cancel.Click += (_, _) => { _cts.Cancel(); cancel.Enabled = false; _detail.Text = "Đang hủy ..."; };
        Controls.AddRange(new Control[] { _title, _detail, _bar, cancel });

        Shown += async (_, _) => await RunAsync();
    }

    private async Task RunAsync()
    {
        var progress = new Progress<(int fi, int fc, string name, long done, long total)>(p =>
        {
            _title.Text = p.fc > 1 ? $"{Text} ({p.fi}/{p.fc})" : (string)Text;
            _detail.Text = p.name;
            _bar.Value = p.total > 0 ? (int)Math.Clamp(p.done * 1000 / p.total, 0, 1000) : 0;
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
}
