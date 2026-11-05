using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CA05.MaHoa.Core;

public enum OpKind { MaHoa, GiaiMa }

/// <summary>Một dòng nhật ký thao tác mã hóa / giải mã.</summary>
public sealed record HistoryEntry
{
    public DateTime TimeUtc { get; init; } = DateTime.UtcNow;
    public OpKind Kind { get; init; }
    public string FileName { get; init; } = "";
    public long Size { get; init; }
    public string OutputName { get; init; } = "";
    public bool Success { get; init; } = true;
    public string Note { get; init; } = "";
    public string Machine { get; init; } = Environment.MachineName;
    public string User { get; init; } = Environment.UserName;
    public string KeyId { get; init; } = "";

    public string KindText => Kind == OpKind.MaHoa ? "Mã hóa" : "Giải mã";
    public DateTime TimeLocal => TimeUtc.ToLocalTime();
}

/// <summary>
/// Nhật ký thao tác: ghi mỗi lần mã hóa / giải mã (tệp nào, lúc nào, kết quả) vào một tệp JSON-lines,
/// và xuất báo cáo ra CSV hoặc HTML. KHÔNG lưu mật khẩu hay nội dung tệp.
/// </summary>
public sealed class OperationHistory
{
    private readonly string _path;
    private readonly object _lock = new();
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = false };

    public OperationHistory(string path) => _path = path;

    public string Path => _path;

    public void Append(HistoryEntry entry)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
            using var w = new StreamWriter(_path, append: true, Encoding.UTF8);
            w.WriteLine(JsonSerializer.Serialize(entry, JsonOpts));
        }
    }

    public IReadOnlyList<HistoryEntry> ReadAll()
    {
        lock (_lock)
        {
            var list = new List<HistoryEntry>();
            if (!File.Exists(_path)) return list;
            foreach (var line in File.ReadLines(_path, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    var e = JsonSerializer.Deserialize<HistoryEntry>(line);
                    if (e != null) list.Add(e);
                }
                catch (JsonException) { /* bỏ qua dòng hỏng */ }
            }
            return list;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            if (File.Exists(_path)) File.Delete(_path);
        }
    }

    // ------------------------------------------------------------------ xuất báo cáo
    public static string HumanSize(long bytes)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double n = bytes;
        int i = 0;
        while (n >= 1024 && i < u.Length - 1) { n /= 1024; i++; }
        return i == 0 ? $"{bytes} B" : $"{n:0.0} {u[i]}";
    }

    private static string Csv(string s)
    {
        if (s.Contains('"') || s.Contains(',') || s.Contains('\n'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    public static void ExportCsv(string path, IEnumerable<HistoryEntry> entries)
    {
        var sb = new StringBuilder();
        sb.Append('﻿'); // BOM để Excel đọc đúng tiếng Việt
        sb.AppendLine("Thời gian,Thao tác,Tệp,Dung lượng,Tệp kết quả,Kết quả,Ghi chú,Máy,Người dùng");
        foreach (var e in entries)
            sb.AppendLine(string.Join(",",
                Csv(e.TimeLocal.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)),
                Csv(e.KindText), Csv(e.FileName), Csv(HumanSize(e.Size)), Csv(e.OutputName),
                Csv(e.Success ? "Thành công" : "Thất bại"), Csv(e.Note), Csv(e.Machine), Csv(e.User)));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    public static void ExportHtml(string path, IReadOnlyList<HistoryEntry> entries, string? title = null)
    {
        title ??= "Báo cáo nhật ký mã hóa – CA05";
        int enc = entries.Count(e => e.Kind == OpKind.MaHoa && e.Success);
        int dec = entries.Count(e => e.Kind == OpKind.GiaiMa && e.Success);
        int fail = entries.Count(e => !e.Success);
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\">");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.Append($"<title>{Html(title)}</title><style>");
        sb.Append("body{font-family:Segoe UI,Arial,sans-serif;margin:0;background:#EFF3F5;color:#1D2A33}");
        sb.Append(".wrap{max-width:1000px;margin:0 auto;padding:24px 16px}");
        sb.Append("h1{color:#1F3D55;font-size:22px;margin:0 0 4px}.sub{color:#6B7A86;font-size:13px;margin-bottom:16px}");
        sb.Append(".cards{display:flex;gap:12px;flex-wrap:wrap;margin-bottom:18px}");
        sb.Append(".card{flex:1;min-width:140px;background:#fff;border:1px solid #D9E1E6;border-radius:10px;padding:14px 16px}");
        sb.Append(".card .n{font-size:26px;font-weight:700;color:#13697A}.card.f .n{color:#C62828}.card .l{font-size:12px;color:#6B7A86}");
        sb.Append("table{width:100%;border-collapse:collapse;background:#fff;border-radius:10px;overflow:hidden;font-size:13px}");
        sb.Append("th{background:#1F3D55;color:#fff;text-align:left;padding:9px 10px;font-weight:600}");
        sb.Append("td{padding:8px 10px;border-top:1px solid #EAEFF1}tr:nth-child(even) td{background:#F7FAFB}");
        sb.Append(".ok{color:#2E7D32;font-weight:600}.bad{color:#C62828;font-weight:600}");
        sb.Append(".enc{color:#13697A}.dec{color:#8A5300}");
        sb.Append("</style></head><body><div class=\"wrap\">");
        sb.Append($"<h1>{Html(title)}</h1><div class=\"sub\">Lập lúc {Html(DateTime.Now.ToString("HH:mm dd/MM/yyyy"))}");
        sb.Append($" · Máy {Html(Environment.MachineName)} · Tổng {entries.Count} thao tác</div>");
        sb.Append("<div class=\"cards\">");
        sb.Append($"<div class=\"card\"><div class=\"n\">{enc}</div><div class=\"l\">Tệp đã mã hóa</div></div>");
        sb.Append($"<div class=\"card\"><div class=\"n\">{dec}</div><div class=\"l\">Lần giải mã</div></div>");
        sb.Append($"<div class=\"card f\"><div class=\"n\">{fail}</div><div class=\"l\">Thất bại</div></div>");
        sb.Append("</div>");
        sb.Append("<table><thead><tr><th>Thời gian</th><th>Thao tác</th><th>Tệp</th><th>Dung lượng</th>");
        sb.Append("<th>Tệp kết quả</th><th>Kết quả</th><th>Người dùng</th></tr></thead><tbody>");
        foreach (var e in entries.OrderByDescending(e => e.TimeUtc))
        {
            string kc = e.Kind == OpKind.MaHoa ? "enc" : "dec";
            sb.Append("<tr>");
            sb.Append($"<td>{Html(e.TimeLocal.ToString("dd/MM/yyyy HH:mm:ss"))}</td>");
            sb.Append($"<td class=\"{kc}\">{Html(e.KindText)}</td>");
            sb.Append($"<td>{Html(e.FileName)}</td><td>{Html(HumanSize(e.Size))}</td><td>{Html(e.OutputName)}</td>");
            sb.Append(e.Success ? "<td class=\"ok\">Thành công</td>" : $"<td class=\"bad\">Thất bại</td>");
            sb.Append($"<td>{Html(e.User)}</td></tr>");
        }
        sb.Append("</tbody></table></div></body></html>");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static string Html(string s) => s
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
