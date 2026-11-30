using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CollegeMS.Services;

public class ReportTable
{
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public List<string> Columns { get; set; } = new();
    public List<string[]> Rows { get; set; } = new();
    public List<(string Label, string Value)> Summary { get; set; } = new();
}

public class ReportService
{
    private readonly SiteService _site;
    public ReportService(SiteService site) { _site = site; QuestPDF.Settings.License = LicenseType.Community; }

    public byte[] ToExcel(ReportTable t)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(t.Title.Length > 30 ? t.Title[..30] : t.Title);
        ws.Cell(1, 1).Value = _site.Get("CollegeName", "College");
        ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = t.Title + (t.Subtitle != null ? " - " + t.Subtitle : "");
        int r = 4;
        for (int c = 0; c < t.Columns.Count; c++)
        {
            var cell = ws.Cell(r, c + 1); cell.Value = t.Columns[c];
            cell.Style.Font.Bold = true; cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1d3557"); cell.Style.Font.FontColor = XLColor.White;
        }
        foreach (var row in t.Rows)
        {
            r++;
            for (int c = 0; c < row.Length; c++)
            {
                if (decimal.TryParse(row[c], System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var d) && !row[c].StartsWith('0') || row[c] == "0")
                    ws.Cell(r, c + 1).Value = decimal.Parse(row[c], System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture);
                else ws.Cell(r, c + 1).Value = row[c];
            }
        }
        r += 2;
        foreach (var (l, v) in t.Summary) { ws.Cell(r, 1).Value = l; ws.Cell(r, 1).Style.Font.Bold = true; ws.Cell(r, 2).Value = v; r++; }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream(); wb.SaveAs(ms); return ms.ToArray();
    }

    public byte[] ToPdf(ReportTable t)
    {
        var college = _site.Get("CollegeName", "College");
        var cols = Math.Max(1, t.Columns.Count);
        var doc = Document.Create(c => c.Page(p =>
        {
            p.Size(cols > 6 ? PageSizes.A4.Landscape() : PageSizes.A4);
            p.Margin(30);
            p.DefaultTextStyle(x => x.FontSize(9));
            p.Header().Column(h =>
            {
                h.Item().Text(college).Bold().FontSize(16).FontColor("#1d3557");
                h.Item().Text(t.Title + (t.Subtitle != null ? " - " + t.Subtitle : "")).FontSize(11);
                h.Item().Text($"Generated: {DateTime.Now:dd MMM yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Medium);
                h.Item().PaddingBottom(6).LineHorizontal(1).LineColor("#1d3557");
            });
            p.Content().Column(col =>
            {
                col.Item().Table(tb =>
                {
                    tb.ColumnsDefinition(cd => { for (int i = 0; i < cols; i++) cd.RelativeColumn(); });
                    tb.Header(h =>
                    {
                        foreach (var name in t.Columns)
                            h.Cell().Background("#1d3557").Padding(4).Text(name).FontColor(Colors.White).Bold();
                    });
                    int i = 0;
                    foreach (var row in t.Rows)
                    {
                        var bg = i++ % 2 == 0 ? "#ffffff" : "#f1f4f9";
                        for (int k = 0; k < cols; k++)
                            tb.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(k < row.Length ? row[k] : "");
                    }
                });
                if (t.Summary.Count > 0)
                    col.Item().PaddingTop(10).Column(s => { foreach (var (l, v) in t.Summary) s.Item().Text($"{l}: {v}").Bold(); });
            });
            p.Footer().AlignCenter().Text(x => { x.Span("Page "); x.CurrentPageNumber(); x.Span(" / "); x.TotalPages(); });
        }));
        return doc.GeneratePdf();
    }

    public byte[] ReceiptPdf(string receiptNo, string student, string regNo, string invoice, string feeName, decimal amount, decimal balance, string method, DateOnly date, string? receivedBy)
    {
        var college = _site.Get("CollegeName", "College");
        var doc = Document.Create(c => c.Page(p =>
        {
            p.Size(PageSizes.A5.Landscape()); p.Margin(25); p.DefaultTextStyle(x => x.FontSize(11));
            p.Content().Border(1).BorderColor("#1d3557").Padding(15).Column(col =>
            {
                col.Item().AlignCenter().Text(college).Bold().FontSize(18).FontColor("#1d3557");
                col.Item().AlignCenter().Text("FEE PAYMENT RECEIPT").Bold().FontSize(12);
                col.Item().PaddingVertical(6).LineHorizontal(1);
                void Row(string l, string v) => col.Item().PaddingVertical(2).Row(r => { r.ConstantItem(130).Text(l).Bold(); r.RelativeItem().Text(v); });
                Row("Receipt No", receiptNo); Row("Date", date.ToString("dd MMM yyyy"));
                Row("Student", student); Row("Registration No", regNo);
                Row("Invoice", invoice); Row("Fee", feeName);
                Row("Payment Method", method);
                Row("Amount Paid", $"Rs {amount:N0}"); Row("Remaining Balance", $"Rs {balance:N0}");
                Row("Received By", receivedBy ?? "-");
                col.Item().PaddingTop(20).AlignRight().Text("Authorized Signature: ____________").FontSize(9);
            });
        }));
        return doc.GeneratePdf();
    }
}
