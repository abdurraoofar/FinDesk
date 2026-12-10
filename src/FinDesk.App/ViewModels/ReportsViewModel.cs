using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinDesk.App.Models;
using FinDesk.App.Services;

namespace FinDesk.App.ViewModels;

public partial class ReportsViewModel : ViewModelBase
{
    private readonly IFinDeskService _service;
    private readonly Func<string, string?>? _saveCsvPathPicker;
    private readonly Func<string, string?>? _savePdfPathPicker;
    private readonly Action<ReportsData, string>? _openPrintPreview;
    private bool _suppressAutoFilter;
    private CancellationTokenSource? _refreshCts;
    private ReportsData? _currentReportData;

    public ObservableCollection<FundBalanceSummary> FilterFunds { get; } = new();
    public ObservableCollection<CategoryExpenseReportItem> CategoryBreakdown { get; } = new();
    public ObservableCollection<MonthlySummaryReportItem> MonthlySummary { get; } = new();
    public ObservableCollection<FundBalanceSummary> CashBalanceStatement { get; } = new();
    public ObservableCollection<TransactionItem> TransactionStatement { get; } = new();

    [ObservableProperty] private FundBalanceSummary? _selectedFilterFund;
    [ObservableProperty] private DateTime? _fromDate;
    [ObservableProperty] private DateTime? _toDate;

    [ObservableProperty] private string _totalExpensesDisplay = "₹0.00";
    [ObservableProperty] private int _expenseCount;
    [ObservableProperty] private string _periodReplenishmentsDisplay = "₹0.00";
    [ObservableProperty] private int _replenishmentCount;
    [ObservableProperty] private string _averageExpenseDisplay = "₹0.00";
    [ObservableProperty] private string _highestCategoryName = "N/A";
    [ObservableProperty] private string _highestCategoryAmountDisplay = "₹0.00";
    [ObservableProperty] private int _statementTransactionCount;

    [ObservableProperty] private string _statementInitialDisplay = "₹0.00";
    [ObservableProperty] private string _statementReplenishmentsDisplay = "₹0.00";
    [ObservableProperty] private string _statementExpensesDisplay = "₹0.00";
    [ObservableProperty] private string _statementClosingBalanceDisplay = "₹0.00";

    public ReportsViewModel(
        IFinDeskService service,
        Func<string, string?>? saveCsvPathPicker = null,
        Func<string, string?>? savePdfPathPicker = null,
        Action<ReportsData, string>? openPrintPreview = null)
    {
        _service = service;
        _saveCsvPathPicker = saveCsvPathPicker;
        _savePdfPathPicker = savePdfPathPicker;
        _openPrintPreview = openPrintPreview;
        Title = "Financial Reports";
    }

    public override async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            _suppressAutoFilter = true;

            var prevFundId = SelectedFilterFund?.FundId ?? 0;
            var funds = await _service.GetFundsAsync();
            FilterFunds.Clear();
            FilterFunds.Add(new FundBalanceSummary { FundId = 0, Name = "All Imprest Funds", Code = "ALL" });
            foreach (var f in funds)
                FilterFunds.Add(f);

            SelectedFilterFund = FilterFunds.FirstOrDefault(f => f.FundId == prevFundId) ?? FilterFunds.FirstOrDefault();
            _suppressAutoFilter = false;

            await RefreshReportInternalAsync();
        }
        catch (Exception ex)
        {
            _suppressAutoFilter = false;
            ErrorMessage = $"Failed to load reports: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnSelectedFilterFundChanged(FundBalanceSummary? value) { if (!_suppressAutoFilter) _ = RefreshReportInternalAsync(); }
    partial void OnFromDateChanged(DateTime? value) { if (!_suppressAutoFilter) _ = RefreshReportInternalAsync(); }
    partial void OnToDateChanged(DateTime? value) { if (!_suppressAutoFilter) _ = RefreshReportInternalAsync(); }

    [RelayCommand]
    private async Task RefreshAsync() => await LoadAsync();

    [RelayCommand]
    private async Task ApplyFiltersAsync() => await RefreshReportInternalAsync();

    [RelayCommand]
    private async Task ClearFiltersAsync()
    {
        _suppressAutoFilter = true;
        SelectedFilterFund = FilterFunds.FirstOrDefault();
        FromDate = null;
        ToDate = null;
        _suppressAutoFilter = false;
        await RefreshReportInternalAsync();
    }

    [RelayCommand]
    private async Task PrintPreviewAsync()
    {
        ClearMessages();
        try
        {
            if (_currentReportData is null)
                await RefreshReportInternalAsync();

            if (_currentReportData is not null)
                _openPrintPreview?.Invoke(_currentReportData, BuildFilterSummary());
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to open print preview: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        ClearMessages();
        try
        {
            if (_currentReportData is null)
                await RefreshReportInternalAsync();

            if (_currentReportData is null)
                return;

            var defaultName = $"FinDesk_Report_{DateTime.Now:yyyyMMdd_HHmm}.pdf";
            var path = _savePdfPathPicker?.Invoke(defaultName);
            if (string.IsNullOrWhiteSpace(path))
                return;

            PdfReportExporter.Export(_currentReportData, BuildFilterSummary(), path);
            SuccessMessage = $"PDF report exported to {path}";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"PDF export failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        ClearMessages();
        try
        {
            var defaultName = $"FinDesk_Report_{DateTime.Now:yyyyMMdd_HHmm}.csv";
            var path = _saveCsvPathPicker?.Invoke(defaultName);
            if (string.IsNullOrWhiteSpace(path))
                return;

            var sb = new StringBuilder();
            sb.AppendLine("FinDesk Imprest & Petty Cash Report");
            sb.AppendLine($"Generated,{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Filter,\"{BuildFilterSummary()}\"");
            sb.AppendLine();
            sb.AppendLine("CASH BALANCE STATEMENT");
            sb.AppendLine("Code,Fund Name,Initial Allocation,Replenishments,Expenses,Available Balance");
            foreach (var f in CashBalanceStatement)
            {
                sb.AppendLine($"\"{f.Code}\",\"{f.Name.Replace("\"", "\"\"")}\",{f.InitialBalance:F2},{f.TotalReplenishments:F2},{f.TotalExpenses:F2},{f.AvailableBalance:F2}");
            }

            sb.AppendLine();
            sb.AppendLine("CATEGORY-WISE EXPENSE BREAKDOWN");
            sb.AppendLine("Category,Transactions,Total Amount,Share %");
            foreach (var c in CategoryBreakdown)
            {
                sb.AppendLine($"\"{c.CategoryName.Replace("\"", "\"\"")}\",{c.TransactionCount},{c.TotalAmount:F2},{c.SharePercentage:F1}%");
            }

            sb.AppendLine();
            sb.AppendLine("MONTHLY SUMMARY");
            sb.AppendLine("Month,Expense Count,Total Expenses,Replenishment Count,Total Replenishments,Net Cash Change");
            foreach (var m in MonthlySummary)
            {
                sb.AppendLine($"\"{m.MonthLabel}\",{m.ExpenseCount},{m.TotalExpenses:F2},{m.ReplenishmentCount},{m.TotalReplenishments:F2},{m.NetCashChange:F2}");
            }

            sb.AppendLine();
            sb.AppendLine("TRANSACTION STATEMENT");
            sb.AppendLine("Date,Reference/Voucher,Type,Imprest Fund,Category,Description,Amount");
            foreach (var t in TransactionStatement)
            {
                var signed = t.IsExpense ? -t.Amount : t.Amount;
                sb.AppendLine($"{t.Date:yyyy-MM-dd},\"{t.ReferenceOrVoucher}\",\"{t.TypeLabel}\",\"{t.ImprestFundName.Replace("\"", "\"\"")}\",\"{t.CategoryName.Replace("\"", "\"\"")}\",\"{t.Description.Replace("\"", "\"\"")}\",{signed:F2}");
            }

            await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8);
            SuccessMessage = $"CSV report exported to {path}";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Export failed: {ex.Message}";
        }
    }

    private string BuildFilterSummary()
    {
        var fundLabel = SelectedFilterFund is { FundId: > 0 } ? SelectedFilterFund.Name : "All Imprest Funds";
        var fromLabel = FromDate.HasValue ? FromDate.Value.ToString("dd MMM yyyy") : "Start";
        var toLabel = ToDate.HasValue ? ToDate.Value.ToString("dd MMM yyyy") : "Present";
        return $"{fundLabel} | {fromLabel} to {toLabel}";
    }

    private async Task RefreshReportInternalAsync()
    {
        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
        var cts = new CancellationTokenSource();
        _refreshCts = cts;

        try
        {
            ClearMessages();
            int? fundId = SelectedFilterFund is { FundId: > 0 } ? SelectedFilterFund.FundId : null;
            var data = await _service.GetReportsAsync(FromDate, ToDate, fundId, cts.Token);

            if (cts.IsCancellationRequested)
                return;

            _currentReportData = data;

            TotalExpensesDisplay = data.TotalExpensesDisplay;
            ExpenseCount = data.ExpenseCount;
            PeriodReplenishmentsDisplay = data.PeriodReplenishmentsDisplay;
            ReplenishmentCount = data.ReplenishmentCount;
            AverageExpenseDisplay = data.AverageExpenseDisplay;
            HighestCategoryName = data.HighestCategoryName;
            HighestCategoryAmountDisplay = data.HighestCategoryAmountDisplay;
            StatementTransactionCount = data.TransactionStatement.Count;

            StatementInitialDisplay = data.TotalInitialAllocationDisplay;
            StatementReplenishmentsDisplay = data.TotalReplenishmentsDisplay;
            StatementExpensesDisplay = data.TotalCumulativeExpensesDisplay;
            StatementClosingBalanceDisplay = data.ClosingCashBalanceDisplay;

            CategoryBreakdown.Clear();
            foreach (var c in data.CategoryBreakdown)
                CategoryBreakdown.Add(c);

            MonthlySummary.Clear();
            foreach (var m in data.MonthlySummary)
                MonthlySummary.Add(m);

            CashBalanceStatement.Clear();
            foreach (var f in data.CashBalanceStatement)
                CashBalanceStatement.Add(f);

            TransactionStatement.Clear();
            foreach (var t in data.TransactionStatement)
                TransactionStatement.Add(t);
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer filter selection
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to generate reports: {ex.Message}";
        }
    }
}
