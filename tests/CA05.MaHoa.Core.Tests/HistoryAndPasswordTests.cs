using CA05.MaHoa.Core;
using Xunit;

namespace CA05.MaHoa.Core.Tests;

public class PasswordToolsTests
{
    [Fact]
    public void Generate_has_requested_length_and_all_groups()
    {
        string pw = PasswordTools.Generate(24);
        Assert.Equal(24, pw.Length);
        Assert.Contains(pw, char.IsLower);
        Assert.Contains(pw, char.IsUpper);
        Assert.Contains(pw, char.IsDigit);
        Assert.Contains(pw, c => !char.IsLetterOrDigit(c));
    }

    [Fact]
    public void Generate_is_random()
    {
        var set = new HashSet<string>();
        for (int i = 0; i < 50; i++) set.Add(PasswordTools.Generate(16));
        Assert.True(set.Count >= 49);
    }

    [Theory]
    [InlineData("", PasswordStrength.RatYeu)]
    [InlineData("123456", PasswordStrength.RatYeu)]
    [InlineData("password", PasswordStrength.Yeu)]
    [InlineData("MK#2026ab", PasswordStrength.TrungBinh)]
    public void Estimate_classifies(string pw, PasswordStrength expected)
    {
        Assert.Equal(expected, PasswordTools.Estimate(pw).level);
    }

    [Fact]
    public void Long_random_is_very_strong()
    {
        Assert.Equal(PasswordStrength.RatManh, PasswordTools.Estimate(PasswordTools.Generate(24)).level);
    }
}

public class OperationHistoryTests : IDisposable
{
    private readonly string _dir;
    public OperationHistoryTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ca05hist_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Append_and_read_roundtrip()
    {
        var h = new OperationHistory(Path.Combine(_dir, "log.jsonl"));
        h.Append(new HistoryEntry { Kind = OpKind.MaHoa, FileName = "tài liệu mật.docx", Size = 123456, OutputName = "tài liệu mật.docx.ca05enc" });
        h.Append(new HistoryEntry { Kind = OpKind.GiaiMa, FileName = "a.ca05enc", Size = 10, Success = false, Note = "Sai mật khẩu" });
        var all = h.ReadAll();
        Assert.Equal(2, all.Count);
        Assert.Equal("Mã hóa", all[0].KindText);
        Assert.Equal("tài liệu mật.docx", all[0].FileName);
        Assert.False(all[1].Success);
    }

    [Fact]
    public void Corrupt_line_is_skipped()
    {
        string p = Path.Combine(_dir, "log.jsonl");
        var h = new OperationHistory(p);
        h.Append(new HistoryEntry { FileName = "ok.txt" });
        File.AppendAllText(p, "{ dòng hỏng không phải json\n");
        h.Append(new HistoryEntry { FileName = "ok2.txt" });
        Assert.Equal(2, h.ReadAll().Count);
    }

    [Fact]
    public void Export_csv_and_html()
    {
        var h = new OperationHistory(Path.Combine(_dir, "log.jsonl"));
        h.Append(new HistoryEntry { Kind = OpKind.MaHoa, FileName = "a,b \"mật\".docx", Size = 2048 });
        h.Append(new HistoryEntry { Kind = OpKind.GiaiMa, FileName = "c.ca05enc", Size = 1 << 20, Success = false });
        var entries = h.ReadAll();

        string csv = Path.Combine(_dir, "bc.csv");
        OperationHistory.ExportCsv(csv, entries);
        string text = File.ReadAllText(csv);
        Assert.Contains("Thao tác", text);
        Assert.Contains("\"a,b \"\"mật\"\".docx\"", text); // dấu phẩy & nháy được bọc đúng
        Assert.Contains("2.0 KB", text);

        string html = Path.Combine(_dir, "bc.html");
        OperationHistory.ExportHtml(html, entries);
        string doc = File.ReadAllText(html);
        Assert.Contains("<table", doc);
        Assert.Contains("Tệp đã mã hóa", doc);
        Assert.DoesNotContain("<script", doc);
        Assert.Contains("&quot;mật&quot;", doc); // đã thoát HTML
    }

    [Fact]
    public void HumanSize_formats()
    {
        Assert.Equal("0 B", OperationHistory.HumanSize(0));
        Assert.Equal("1.0 KB", OperationHistory.HumanSize(1024));
        Assert.Equal("1.0 MB", OperationHistory.HumanSize(1024 * 1024));
    }
}
