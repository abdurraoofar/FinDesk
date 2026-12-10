using System.Globalization;
using System.IO;
using System.Text;
using FinDesk.App.Models;

namespace FinDesk.App.Services;

/// <summary>
/// Generates a standalone, multi-page PDF 1.4 financial report directly from SQLite-backed ReportsData.
/// </summary>
public static class PdfReportExporter
{
    private static readonly CultureInfo IndianCulture = new("en-IN");

    public static void Export(ReportsData data, string filterSummary, string outputPath)
    {
        var lines = BuildReportLines(data, filterSummary);
        var pdfBytes = RenderLinesToPdf(lines);
        File.WriteAllBytes(outputPath, pdfBytes);
    }

    private static List<PdfLine> BuildReportLines(ReportsData data, string filterSummary)
    {
        var lines = new List<PdfLine>();
        string Money(decimal amt) => $"{data.CurrencyCode} {amt.ToString("#,##0.00", IndianCulture)}";

        lines.Add(new PdfLine($"{Sanitize(data.CompanyName)} - Financial & Imprest Report", true, 13));
        lines.Add(new PdfLine($"Generated: {data.GeneratedAt:dd MMM yyyy HH:mm} | Filter: {Sanitize(filterSummary)}", false, 9));
        lines.Add(new PdfLine(new string('-', 95), false, 9));
        lines.Add(new PdfLine("", false, 9));

        lines.Add(new PdfLine("1. CASH BALANCE STATEMENT", true, 11));
        lines.Add(new PdfLine($"Initial Allocation: {Money(data.TotalInitialAllocation)}   |   Total Replenishments: {Money(data.TotalReplenishments)}", false, 9.5));
        lines.Add(new PdfLine($"Total Expenses:     {Money(data.TotalCumulativeExpenses)}   |   Available Balance:    {Money(data.ClosingCashBalance)}", true, 9.5));
        lines.Add(new PdfLine("", false, 8));
        lines.Add(new PdfLine(FormatCols(("Code", 12), ("Fund Name", 28), ("Initial", 14), ("Replenished", 14), ("Expenses", 13), ("Available", 14)), true, 8.5));
        foreach (var f in data.CashBalanceStatement)
        {
            lines.Add(new PdfLine(FormatCols(
                (f.Code, 12),
                (f.Name, 28),
                (Money(f.InitialBalance), 14),
                (Money(f.TotalReplenishments), 14),
                (Money(f.TotalExpenses), 13),
                (Money(f.AvailableBalance), 14)), false, 8.5));
        }

        lines.Add(new PdfLine("", false, 9));
        lines.Add(new PdfLine("2. PERIOD EXPENSE & CATEGORY SUMMARY", true, 11));
        lines.Add(new PdfLine($"Period Expenses: {Money(data.TotalExpenses)} ({data.ExpenseCount} vouchers)  |  Period Replenishments: {Money(data.PeriodReplenishments)} ({data.ReplenishmentCount})", false, 9));
        lines.Add(new PdfLine("", false, 8));
        lines.Add(new PdfLine(FormatCols(("Category", 32), ("Vouchers", 12), ("Share %", 14), ("Total Amount", 20)), true, 8.5));
        if (data.CategoryBreakdown.Count == 0)
        {
            lines.Add(new PdfLine("No expense records in selected period.", false, 8.5));
        }
        else
        {
            foreach (var c in data.CategoryBreakdown)
            {
                lines.Add(new PdfLine(FormatCols(
                    (c.CategoryName, 32),
                    (c.TransactionCount.ToString(), 12),
                    ($"{c.SharePercentage:F1}%", 14),
                    (Money(c.TotalAmount), 20)), false, 8.5));
            }
        }

        lines.Add(new PdfLine("", false, 9));
        lines.Add(new PdfLine("3. MONTHLY EXPENSE & CASH FLOW SUMMARY", true, 11));
        lines.Add(new PdfLine(FormatCols(("Month", 20), ("Exp #", 8), ("Expenses", 18), ("Replenished", 18), ("Net Change", 18)), true, 8.5));
        if (data.MonthlySummary.Count == 0)
        {
            lines.Add(new PdfLine("No monthly activity in selected period.", false, 8.5));
        }
        else
        {
            foreach (var m in data.MonthlySummary)
            {
                var net = m.NetCashChange >= 0 ? $"+{Money(m.NetCashChange)}" : $"-{Money(Math.Abs(m.NetCashChange))}";
                lines.Add(new PdfLine(FormatCols(
                    (m.MonthLabel, 20),
                    (m.ExpenseCount.ToString(), 8),
                    (Money(m.TotalExpenses), 18),
                    (Money(m.TotalReplenishments), 18),
                    (net, 18)), false, 8.5));
            }
        }

        lines.Add(new PdfLine("", false, 9));
        lines.Add(new PdfLine("4. TRANSACTION STATEMENT", true, 11));
        lines.Add(new PdfLine(FormatCols(("Date", 12), ("Ref / Voucher", 16), ("Type", 14), ("Category", 18), ("Description", 24), ("Amount", 14)), true, 8));
        if (data.TransactionStatement.Count == 0)
        {
            lines.Add(new PdfLine("No transactions in selected period.", false, 8.5));
        }
        else
        {
            foreach (var t in data.TransactionStatement)
            {
                var signed = t.IsExpense ? $"-{Money(t.Amount)}" : $"+{Money(t.Amount)}";
                lines.Add(new PdfLine(FormatCols(
                    (t.Date.ToString("dd-MMM-yyyy"), 12),
                    (t.ReferenceOrVoucher, 16),
                    (t.TypeLabel, 14),
                    (t.CategoryName, 18),
                    (t.Description, 24),
                    (signed, 14)), false, 8));
            }
        }

        return lines;
    }

    private static string FormatCols(params (string Text, int Width)[] cols)
    {
        var sb = new StringBuilder();
        foreach (var (text, width) in cols)
        {
            var clean = Sanitize(text);
            if (clean.Length > width - 1)
                clean = clean[..(width - 2)] + ".";
            sb.Append(clean.PadRight(width));
        }
        return sb.ToString();
    }

    private static string Sanitize(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var replaced = input.Replace("₹", "INR ").Replace("\r", " ").Replace("\n", " ");
        var sb = new StringBuilder(replaced.Length);
        foreach (var ch in replaced)
        {
            sb.Append(ch >= 32 && ch <= 126 ? ch : ' ');
        }
        return sb.ToString();
    }

    private static byte[] RenderLinesToPdf(List<PdfLine> lines)
    {
        const int linesPerPage = 52;
        var pages = new List<List<PdfLine>>();
        for (var i = 0; i < lines.Count; i += linesPerPage)
            pages.Add(lines.Skip(i).Take(linesPerPage).ToList());
        if (pages.Count == 0)
            pages.Add(new List<PdfLine>());

        var objects = new List<string>();

        // 1: Catalog, 2: Pages, 3: Regular Font (Courier), 4: Bold Font (Courier-Bold)
        // Monospace Courier ensures crisp aligned columns in table statements.
        var pageObjectNumbers = new List<int>();
        var nextObjId = 5;
        var pageEntries = new List<(int PageObj, int ContentObj, string Stream)>();

        for (var p = 0; p < pages.Count; p++)
        {
            var pageObj = nextObjId++;
            var contentObj = nextObjId++;
            pageObjectNumbers.Add(pageObj);

            var streamSb = new StringBuilder();
            streamSb.AppendLine("BT");
            var y = 758.0;
            foreach (var line in pages[p])
            {
                var fontName = line.Bold ? "/F2" : "/F1";
                var escaped = EscapePdfString(line.Text);
                streamSb.AppendLine($"{fontName} {line.FontSize.ToString("F1", CultureInfo.InvariantCulture)} Tf");
                streamSb.AppendLine($"1 0 0 1 36 {y.ToString("F1", CultureInfo.InvariantCulture)} Tm");
                streamSb.AppendLine($"({escaped}) Tj");
                y -= 13.5;
            }
            streamSb.AppendLine($"/F1 8.0 Tf 1 0 0 1 36 28 Tm (FinDesk Report - Page {p + 1} of {pages.Count}) Tj");
            streamSb.AppendLine("ET");

            pageEntries.Add((pageObj, contentObj, streamSb.ToString()));
        }

        objects.Add("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        var kids = string.Join(" ", pageObjectNumbers.Select(id => $"{id} 0 R"));
        objects.Add($"2 0 obj\n<< /Type /Pages /Kids [ {kids} ] /Count {pageObjectNumbers.Count} >>\nendobj\n");
        objects.Add("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>\nendobj\n");
        objects.Add("4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier-Bold /Encoding /WinAnsiEncoding >>\nendobj\n");

        foreach (var (pageObj, contentObj, stream) in pageEntries)
        {
            var streamBytes = Encoding.ASCII.GetByteCount(stream);
            objects.Add($"{pageObj} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObj} 0 R >>\nendobj\n");
            objects.Add($"{contentObj} 0 obj\n<< /Length {streamBytes} >>\nstream\n{stream}endstream\nendobj\n");
        }

        using var ms = new MemoryStream();
        var header = Encoding.ASCII.GetBytes("%PDF-1.4\n");
        ms.Write(header);

        var offsets = new List<long> { 0 };
        foreach (var obj in objects)
        {
            offsets.Add(ms.Position);
            var bytes = Encoding.ASCII.GetBytes(obj);
            ms.Write(bytes);
        }

        var xrefStart = ms.Position;
        var xrefSb = new StringBuilder();
        xrefSb.AppendLine("xref");
        xrefSb.AppendLine($"0 {objects.Count + 1}");
        xrefSb.AppendLine("0000000000 65535 f ");
        for (var i = 1; i < offsets.Count; i++)
        {
            xrefSb.AppendLine($"{offsets[i]:D10} 00000 n ");
        }
        xrefSb.AppendLine("trailer");
        xrefSb.AppendLine($"<< /Size {objects.Count + 1} /Root 1 0 R >>");
        xrefSb.AppendLine("startxref");
        xrefSb.AppendLine(xrefStart.ToString());
        xrefSb.AppendLine("%%EOF");

        ms.Write(Encoding.ASCII.GetBytes(xrefSb.ToString()));
        return ms.ToArray();
    }

    private static string EscapePdfString(string text)
        => text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private sealed record PdfLine(string Text, bool Bold, double FontSize);
}
