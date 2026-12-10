using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinDesk.App.Models;
using FinDesk.App.Services;

namespace FinDesk.App.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private readonly IFinDeskService _service;
    private readonly Action<string> _navigate;

    [ObservableProperty] private string _companyName = string.Empty;
    [ObservableProperty] private string _totalImprestAllocationDisplay = "₹0.00";
    [ObservableProperty] private string _availablePettyCashDisplay = "₹0.00";
    [ObservableProperty] private string _totalExpensesDisplay = "₹0.00";
    [ObservableProperty] private string _totalReplenishmentsDisplay = "₹0.00";
    [ObservableProperty] private int _totalExpenseCount;
    [ObservableProperty] private int _totalReplenishmentCount;
    [ObservableProperty] private int _activeFundsCount;
    [ObservableProperty] private bool _hasDemoData;

    public ObservableCollection<TransactionItem> RecentTransactions { get; } = new();
    public ObservableCollection<CategoryExpenseReportItem> TopCategories { get; } = new();
    public ObservableCollection<FundBalanceSummary> Funds { get; } = new();

    public DashboardViewModel(IFinDeskService service, Action<string> navigate)
    {
        _service = service;
        _navigate = navigate;
        Title = "Dashboard";
    }

    public override async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            ClearMessages();

            var summary = await _service.GetDashboardSummaryAsync();
            CompanyName = summary.CompanyName;
            TotalImprestAllocationDisplay = CurrencyFormatter.Format(summary.TotalImprestAllocation);
            AvailablePettyCashDisplay = CurrencyFormatter.Format(summary.AvailablePettyCash);
            TotalExpensesDisplay = CurrencyFormatter.Format(summary.TotalExpenses);
            TotalReplenishmentsDisplay = CurrencyFormatter.Format(summary.TotalReplenishments);
            TotalExpenseCount = summary.TotalExpenseCount;
            TotalReplenishmentCount = summary.TotalReplenishmentCount;
            ActiveFundsCount = summary.ActiveFundsCount;
            HasDemoData = summary.HasDemoData;

            RecentTransactions.Clear();
            foreach (var item in summary.RecentTransactions)
                RecentTransactions.Add(item);

            TopCategories.Clear();
            foreach (var cat in summary.TopCategories)
                TopCategories.Add(cat);

            Funds.Clear();
            foreach (var fund in summary.Funds)
                Funds.Add(fund);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load dashboard: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync() => await LoadAsync();

    [RelayCommand]
    private void GoToAddExpense() => _navigate("AddExpense");

    [RelayCommand]
    private void GoToReplenishment() => _navigate("Replenishment");

    [RelayCommand]
    private void GoToTransactions() => _navigate("Transactions");

    [RelayCommand]
    private void GoToImprest() => _navigate("Imprest");
}
