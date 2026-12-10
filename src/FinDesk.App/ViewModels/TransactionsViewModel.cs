using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinDesk.App.Models;
using FinDesk.App.Services;

namespace FinDesk.App.ViewModels;

public partial class TransactionsViewModel : ViewModelBase
{
    private readonly IFinDeskService _service;
    private bool _suppressAutoFilter;
    private CancellationTokenSource? _filterCts;

    public ObservableCollection<TransactionItem> Transactions { get; } = new();
    public ObservableCollection<FundBalanceSummary> FilterFunds { get; } = new();

    public IReadOnlyList<string> TypeOptions { get; } = new[] { "All", "Expense", "Replenishment" };

    [ObservableProperty] private FundBalanceSummary? _selectedFilterFund;
    [ObservableProperty] private string _selectedTypeOption = "All";
    [ObservableProperty] private DateTime? _fromDate;
    [ObservableProperty] private DateTime? _toDate;
    [ObservableProperty] private string _searchText = string.Empty;

    [ObservableProperty] private int _filteredCount;
    [ObservableProperty] private string _filteredExpensesDisplay = "₹0.00";
    [ObservableProperty] private string _filteredReplenishmentsDisplay = "₹0.00";

    public TransactionsViewModel(IFinDeskService service)
    {
        _service = service;
        Title = "Transactions Ledger";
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

            await ApplyFiltersInternalAsync();
        }
        catch (Exception ex)
        {
            _suppressAutoFilter = false;
            ErrorMessage = $"Failed to load transactions: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnSelectedFilterFundChanged(FundBalanceSummary? value) { if (!_suppressAutoFilter) _ = ApplyFiltersInternalAsync(); }
    partial void OnSelectedTypeOptionChanged(string value) { if (!_suppressAutoFilter) _ = ApplyFiltersInternalAsync(); }
    partial void OnFromDateChanged(DateTime? value) { if (!_suppressAutoFilter) _ = ApplyFiltersInternalAsync(); }
    partial void OnToDateChanged(DateTime? value) { if (!_suppressAutoFilter) _ = ApplyFiltersInternalAsync(); }
    partial void OnSearchTextChanged(string value) { if (!_suppressAutoFilter) _ = ApplyFiltersInternalAsync(); }

    [RelayCommand]
    private async Task RefreshAsync() => await LoadAsync();

    [RelayCommand]
    private async Task ApplyFiltersAsync() => await ApplyFiltersInternalAsync();

    [RelayCommand]
    private async Task ClearFiltersAsync()
    {
        _suppressAutoFilter = true;
        SelectedFilterFund = FilterFunds.FirstOrDefault();
        SelectedTypeOption = "All";
        FromDate = null;
        ToDate = null;
        SearchText = string.Empty;
        _suppressAutoFilter = false;

        await ApplyFiltersInternalAsync();
    }

    private async Task ApplyFiltersInternalAsync()
    {
        _filterCts?.Cancel();
        _filterCts?.Dispose();
        var cts = new CancellationTokenSource();
        _filterCts = cts;

        try
        {
            ClearMessages();
            TransactionKind? kind = SelectedTypeOption switch
            {
                "Expense" => TransactionKind.Expense,
                "Replenishment" => TransactionKind.Replenishment,
                _ => null
            };

            int? fundId = SelectedFilterFund is { FundId: > 0 } ? SelectedFilterFund.FundId : null;

            var items = await _service.GetTransactionsAsync(
                FromDate,
                ToDate,
                kind,
                fundId,
                SearchText,
                cts.Token);

            if (cts.IsCancellationRequested)
                return;

            Transactions.Clear();
            foreach (var item in items)
                Transactions.Add(item);

            FilteredCount = items.Count;
            FilteredExpensesDisplay = CurrencyFormatter.Format(items.Where(i => i.IsExpense).Sum(i => i.Amount));
            FilteredReplenishmentsDisplay = CurrencyFormatter.Format(items.Where(i => i.IsReplenishment).Sum(i => i.Amount));
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer filter change
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to filter transactions: {ex.Message}";
        }
    }
}
