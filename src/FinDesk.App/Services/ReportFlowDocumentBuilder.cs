using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using FinDesk.App.Models;

namespace FinDesk.App.Services;

/// <summary>
/// Builds a print-friendly WPF FlowDocument for previewing and printing FinDesk financial reports.
/// </summary>
public static class ReportFlowDocumentBuilder
{
    public static FlowDocument Build(ReportsData data, string filterSummary)
    {
        var doc = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            PagePadding = new Thickness(42),
            ColumnWidth = double.PositiveInfinity,
            Background = Brushes.White,
            Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42))
        };

        // Header
        doc.Blocks.Add(new Paragraph(new Run(data.CompanyName))
        {
            FontSize = 19,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 2)
        });
        doc.Blocks.Add(new Paragraph(new Run("Imprest & Petty Cash Financial Report"))
        {
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(5, 150, 105)),
            Margin = new Thickness(0, 0, 0, 4)
        });
        doc.Blocks.Add(new Paragraph(new Run($"Generated: {data.GeneratedAt:dd MMM yyyy, hh:mm tt}   •   Scope: {filterSummary}"))
        {
            FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
            Margin = new Thickness(0, 0, 0, 16)
        });

        // 1. Cash Balance Statement
        doc.Blocks.Add(SectionHeading("1. Cash Balance Statement"));
        var summaryPara = new Paragraph { Margin = new Thickness(0, 0, 0, 10) };
        summaryPara.Inlines.Add(new Run($"Initial Allocation: {data.TotalInitialAllocationDisplay}   |   "));
        summaryPara.Inlines.Add(new Run($"Replenishments: {data.TotalReplenishmentsDisplay}   |   "));
        summaryPara.Inlines.Add(new Run($"Expenses: {data.TotalCumulativeExpensesDisplay}   |   "));
        summaryPara.Inlines.Add(new Bold(new Run($"Available Cash Balance: {data.ClosingCashBalanceDisplay}")));
        doc.Blocks.Add(summaryPara);

        var fundTable = CreateStyledTable(new[] { ("Code", 90d), ("Imprest Fund", 180d), ("Initial", 100d), ("Replenished", 100d), ("Expenses", 95d), ("Available", 105d) });
        foreach (var f in data.CashBalanceStatement)
        {
            AddRow(fundTable, f.Code, f.Name, f.InitialBalanceDisplay, f.TotalReplenishmentsDisplay, f.TotalExpensesDisplay, f.AvailableBalanceDisplay);
        }
        doc.Blocks.Add(fundTable);

        // 2. Category-Wise Expense Summary
        doc.Blocks.Add(SectionHeading("2. Category-Wise Expense Summary"));
        doc.Blocks.Add(new Paragraph(new Run($"Period Expenses: {data.TotalExpensesDisplay} ({data.ExpenseCount} vouchers)   |   Period Replenishments: {data.PeriodReplenishmentsDisplay} ({data.ReplenishmentCount} top-ups)"))
        {
            FontSize = 10.5,
            Margin = new Thickness(0, 0, 0, 8)
        });

        var catTable = CreateStyledTable(new[] { ("Category", 260d), ("Vouchers", 90d), ("Share %", 100d), ("Total Amount", 150d) });
        foreach (var c in data.CategoryBreakdown)
        {
            AddRow(catTable, c.CategoryName, c.TransactionCount.ToString(), c.ShareDisplay, c.TotalAmountDisplay);
        }
        doc.Blocks.Add(catTable);

        // 3. Monthly Summary
        doc.Blocks.Add(SectionHeading("3. Monthly Expense & Cash Flow Summary"));
        var monthTable = CreateStyledTable(new[] { ("Month", 180d), ("Exp #", 70d), ("Expenses", 120d), ("Replenished", 120d), ("Net Change", 120d) });
        foreach (var m in data.MonthlySummary)
        {
            AddRow(monthTable, m.MonthLabel, m.ExpenseCount.ToString(), m.TotalExpensesDisplay, m.TotalReplenishmentsDisplay, m.NetCashChangeDisplay);
        }
        doc.Blocks.Add(monthTable);

        // 4. Transaction Statement
        doc.Blocks.Add(SectionHeading("4. Transaction Statement"));
        var txTable = CreateStyledTable(new[] { ("Date", 90d), ("Voucher / Ref", 115d), ("Type", 90d), ("Category", 115d), ("Description", 160d), ("Amount", 100d) });
        foreach (var t in data.TransactionStatement)
        {
            AddRow(txTable, t.Date.ToString("dd MMM yyyy"), t.ReferenceOrVoucher, t.TypeLabel, t.CategoryName, t.Description, t.SignedAmountDisplay);
        }
        doc.Blocks.Add(txTable);

        return doc;
    }

    private static Paragraph SectionHeading(string title) => new(new Run(title))
    {
        FontSize = 13,
        FontWeight = FontWeights.Bold,
        Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
        Margin = new Thickness(0, 14, 0, 6)
    };

    private static Table CreateStyledTable((string Header, double Width)[] columns)
    {
        var table = new Table
        {
            CellSpacing = 0,
            BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            BorderThickness = new Thickness(0.75),
            Margin = new Thickness(0, 0, 0, 12)
        };

        foreach (var (_, width) in columns)
            table.Columns.Add(new TableColumn { Width = new GridLength(width) });

        var headerGroup = new TableRowGroup();
        var headerRow = new TableRow { Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)) };
        foreach (var (header, _) in columns)
        {
            headerRow.Cells.Add(new TableCell(new Paragraph(new Run(header))
            {
                FontWeight = FontWeights.Bold,
                FontSize = 10,
                Margin = new Thickness(6, 5, 6, 5)
            })
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                BorderThickness = new Thickness(0, 0, 0, 1)
            });
        }
        headerGroup.Rows.Add(headerRow);
        table.RowGroups.Add(headerGroup);

        table.RowGroups.Add(new TableRowGroup());
        return table;
    }

    private static void AddRow(Table table, params string[] values)
    {
        var bodyGroup = table.RowGroups[1];
        var row = new TableRow();
        foreach (var val in values)
        {
            row.Cells.Add(new TableCell(new Paragraph(new Run(val))
            {
                FontSize = 10,
                Margin = new Thickness(6, 4, 6, 4)
            })
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                BorderThickness = new Thickness(0, 0, 0, 0.5)
            });
        }
        bodyGroup.Rows.Add(row);
    }
}
