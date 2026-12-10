using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinDesk.App.Models;
using FinDesk.App.Services;

namespace FinDesk.App.ViewModels;

public partial class ImprestViewModel : ViewModelBase
{
    private readonly IFinDeskService _service;
    private readonly Action? _onDataChanged;
    private bool _suppressSelectionReload;

    public ObservableCollection<FundBalanceSummary> Funds { get; } = new();
    public ObservableCollection<ExpenseCategory> Categories { get; } = new();
    public ObservableCollection<ImprestLedgerEntry> SelectedFundTransactions { get; } = new();
    public ObservableCollection<TransactionItem> SelectedFundExpenses { get; } = new();
    public ObservableCollection<TransactionItem> SelectedFundReplenishments { get; } = new();

    [ObservableProperty] private FundBalanceSummary? _selectedFund;

    // Consolidated totals calculated from SQLite funds
    [ObservableProperty] private string _totalInitialAllocationDisplay = "₹0.00";
    [ObservableProperty] private string _totalReplenishmentsDisplay = "₹0.00";
    [ObservableProperty] private string _totalExpensesDisplay = "₹0.00";
    [ObservableProperty] private string _totalAvailableBalanceDisplay = "₹0.00";

    // Create Fund form
    [ObservableProperty] private string _newFundName = string.Empty;
    [ObservableProperty] private string _newFundCode = string.Empty;
    [ObservableProperty] private string _newInitialBalanceText = string.Empty;
    [ObservableProperty] private string _newFundDescription = string.Empty;

    // Record Initial Allocation (for zero-balance funds)
    [ObservableProperty] private string _allocationAmountText = string.Empty;

    // Add Expense form (for SelectedFund)
    [ObservableProperty] private ExpenseCategory? _selectedExpenseCategory;
    [ObservableProperty] private string _expenseAmountText = string.Empty;
    [ObservableProperty] private DateTime _expenseDate = DateTime.Today;
    [ObservableProperty] private string _expenseVoucherNumber = string.Empty;
    [ObservableProperty] private string _expenseDescription = string.Empty;

    // Add Replenishment form (for SelectedFund)
    [ObservableProperty] private string _replenishmentAmountText = string.Empty;
    [ObservableProperty] private DateTime _replenishmentDate = DateTime.Today;
    [ObservableProperty] private string _replenishmentReferenceNumber = string.Empty;
    [ObservableProperty] private string _replenishmentNotes = string.Empty;

    public bool CanRecordInitialAllocation => SelectedFund is { InitialBalance: 0m };

    public bool IsExpenseOverBalance
    {
        get
        {
            if (SelectedFund is null) return false;
            return TryParsePositiveOrZero(ExpenseAmountText, out var amt) && amt > SelectedFund.AvailableBalance;
        }
    }

    public string ProjectedBalanceAfterExpenseDisplay
    {
        get
        {
            if (SelectedFund is null) return CurrencyFormatter.Format(0);
            if (!TryParsePositiveOrZero(ExpenseAmountText, out var amt) || amt <= 0)
                return SelectedFund.AvailableBalanceDisplay;

            return CurrencyFormatter.Format(SelectedFund.AvailableBalance - amt);
        }
    }

    public string ProjectedBalanceAfterReplenishmentDisplay
    {
        get
        {
            if (SelectedFund is null) return CurrencyFormatter.Format(0);
            if (!TryParsePositiveOrZero(ReplenishmentAmountText, out var amt) || amt <= 0)
                return SelectedFund.AvailableBalanceDisplay;

            return CurrencyFormatter.Format(SelectedFund.AvailableBalance + amt);
        }
    }

    public ImprestViewModel(IFinDeskService service, Action? onDataChanged = null)
    {
        _service = service;
        _onDataChanged = onDataChanged;
        Title = "Imprest Management";
    }

    public override async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            _suppressSelectionReload = true;

            var previousSelectedId = SelectedFund?.FundId;
            var previousCategoryId = SelectedExpenseCategory?.Id;

            var funds = await _service.GetFundsAsync();
            Funds.Clear();
            foreach (var f in funds)
                Funds.Add(f);

            TotalInitialAllocationDisplay = CurrencyFormatter.Format(funds.Sum(f => f.InitialBalance));
            TotalReplenishmentsDisplay = CurrencyFormatter.Format(funds.Sum(f => f.TotalReplenishments));
            TotalExpensesDisplay = CurrencyFormatter.Format(funds.Sum(f => f.TotalExpenses));
            TotalAvailableBalanceDisplay = CurrencyFormatter.Format(funds.Sum(f => f.AvailableBalance));

            var categories = await _service.GetCategoriesAsync();
            Categories.Clear();
            foreach (var c in categories)
                Categories.Add(c);

            SelectedFund = previousSelectedId.HasValue
                ? Funds.FirstOrDefault(f => f.FundId == previousSelectedId.Value) ?? Funds.FirstOrDefault()
                : Funds.FirstOrDefault();

            SelectedExpenseCategory = previousCategoryId.HasValue
                ? Categories.FirstOrDefault(c => c.Id == previousCategoryId.Value) ?? Categories.FirstOrDefault()
                : Categories.FirstOrDefault();

            if (string.IsNullOrWhiteSpace(NewFundCode))
                NewFundCode = await _service.GenerateNextFundCodeAsync();

            if (string.IsNullOrWhiteSpace(ExpenseVoucherNumber))
                ExpenseVoucherNumber = await _service.GenerateNextVoucherNumberAsync();

            if (string.IsNullOrWhiteSpace(ReplenishmentReferenceNumber))
                ReplenishmentReferenceNumber = await _service.GenerateNextReferenceNumberAsync();

            _suppressSelectionReload = false;

            await LoadSelectedFundDetailsAsync(SelectedFund);
            NotifyComputedProperties();
        }
        catch (Exception ex)
        {
            _suppressSelectionReload = false;
            ErrorMessage = $"Failed to load imprest funds: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnSelectedFundChanged(FundBalanceSummary? value)
    {
        NotifyComputedProperties();
        if (!_suppressSelectionReload)
            _ = LoadSelectedFundDetailsAsync(value);
    }

    partial void OnExpenseAmountTextChanged(string value) => NotifyComputedProperties();
    partial void OnReplenishmentAmountTextChanged(string value) => NotifyComputedProperties();

    private void NotifyComputedProperties()
    {
        OnPropertyChanged(nameof(CanRecordInitialAllocation));
        OnPropertyChanged(nameof(IsExpenseOverBalance));
        OnPropertyChanged(nameof(ProjectedBalanceAfterExpenseDisplay));
        OnPropertyChanged(nameof(ProjectedBalanceAfterReplenishmentDisplay));
    }

    private async Task LoadSelectedFundDetailsAsync(FundBalanceSummary? fund)
    {
        SelectedFundTransactions.Clear();
        SelectedFundExpenses.Clear();
        SelectedFundReplenishments.Clear();

        if (fund is null) return;

        try
        {
            var ledger = await _service.GetFundLedgerAsync(fund.FundId);
            foreach (var entry in ledger)
                SelectedFundTransactions.Add(entry);

            var txItems = await _service.GetTransactionsAsync(fundId: fund.FundId);
            foreach (var item in txItems)
            {
                if (item.IsExpense)
                    SelectedFundExpenses.Add(item);
                else
                    SelectedFundReplenishments.Add(item);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load fund ledger: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task CreateFundAsync()
    {
        ClearMessages();

        if (string.IsNullOrWhiteSpace(NewFundName))
        {
            ErrorMessage = "Please enter an imprest fund name.";
            return;
        }

        if (string.IsNullOrWhiteSpace(NewFundCode))
        {
            ErrorMessage = "Please enter a unique fund code.";
            return;
        }

        if (!TryParsePositiveOrZero(NewInitialBalanceText, out var initialBalance) || initialBalance < 0)
        {
            ErrorMessage = "Please enter a valid non-negative numeric initial cash allocation.";
            return;
        }

        try
        {
            IsBusy = true;
            var created = await _service.CreateImprestFundAsync(
                NewFundName,
                NewFundCode,
                initialBalance,
                NewFundDescription);

            NewFundName = string.Empty;
            NewInitialBalanceText = string.Empty;
            NewFundDescription = string.Empty;
            NewFundCode = await _service.GenerateNextFundCodeAsync();

            await LoadAsync();
            SelectedFund = Funds.FirstOrDefault(f => f.FundId == created.Id);
            await LoadSelectedFundDetailsAsync(SelectedFund);
            _onDataChanged?.Invoke();

            SuccessMessage = $"Imprest fund '{created.Name}' ({created.Code}) created with initial allocation {CurrencyFormatter.Format(created.InitialBalance)}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RecordInitialAllocationAsync()
    {
        ClearMessages();

        if (SelectedFund is null)
        {
            ErrorMessage = "Please select an imprest fund first.";
            return;
        }

        if (!TryParsePositiveOrZero(AllocationAmountText, out var amount) || amount <= 0)
        {
            ErrorMessage = "Initial cash allocation must be greater than ₹0.00.";
            return;
        }

        try
        {
            IsBusy = true;
            var updated = await _service.RecordInitialAllocationAsync(SelectedFund.FundId, amount);
            AllocationAmountText = string.Empty;

            await LoadAsync();
            _onDataChanged?.Invoke();
            SuccessMessage = $"Initial cash allocation of {CurrencyFormatter.Format(updated.InitialBalance)} recorded for '{updated.Name}'.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddExpenseAsync()
    {
        ClearMessages();

        if (SelectedFund is null)
        {
            ErrorMessage = "Please select an imprest fund.";
            return;
        }

        if (SelectedExpenseCategory is null)
        {
            ErrorMessage = "Please select an expense category.";
            return;
        }

        if (!TryParsePositiveOrZero(ExpenseAmountText, out var amount) || amount <= 0)
        {
            ErrorMessage = "Please enter a valid expense amount greater than ₹0.00.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ExpenseVoucherNumber))
        {
            ErrorMessage = "Please enter a voucher / reference number.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ExpenseDescription))
        {
            ErrorMessage = "Please enter an expense description.";
            return;
        }

        if (amount > SelectedFund.AvailableBalance)
        {
            ErrorMessage = $"Expense amount ({CurrencyFormatter.Format(amount)}) exceeds available balance ({SelectedFund.AvailableBalanceDisplay}) in '{SelectedFund.Name}'.";
            return;
        }

        try
        {
            IsBusy = true;
            var saved = await _service.AddExpenseAsync(
                SelectedFund.FundId,
                SelectedExpenseCategory.Id,
                amount,
                ExpenseDescription,
                ExpenseDate,
                ExpenseVoucherNumber);

            ExpenseAmountText = string.Empty;
            ExpenseDescription = string.Empty;
            ExpenseDate = DateTime.Today;
            ExpenseVoucherNumber = await _service.GenerateNextVoucherNumberAsync();

            await LoadAsync();
            _onDataChanged?.Invoke();

            SuccessMessage = $"Expense '{saved.VoucherNumber}' ({CurrencyFormatter.Format(saved.Amount)}) saved. Recalculated balance: {SelectedFund?.AvailableBalanceDisplay}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task GenerateExpenseVoucherAsync()
    {
        ExpenseVoucherNumber = await _service.GenerateNextVoucherNumberAsync();
    }

    [RelayCommand]
    private async Task AddReplenishmentAsync()
    {
        ClearMessages();

        if (SelectedFund is null)
        {
            ErrorMessage = "Please select an imprest fund.";
            return;
        }

        if (!TryParsePositiveOrZero(ReplenishmentAmountText, out var amount) || amount <= 0)
        {
            ErrorMessage = "Please enter a valid replenishment amount greater than ₹0.00.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ReplenishmentReferenceNumber))
        {
            ErrorMessage = "Please enter or generate a reference number.";
            return;
        }

        try
        {
            IsBusy = true;
            var saved = await _service.AddReplenishmentAsync(
                SelectedFund.FundId,
                amount,
                ReplenishmentDate,
                ReplenishmentReferenceNumber,
                ReplenishmentNotes);

            ReplenishmentAmountText = string.Empty;
            ReplenishmentNotes = string.Empty;
            ReplenishmentDate = DateTime.Today;
            ReplenishmentReferenceNumber = await _service.GenerateNextReferenceNumberAsync();

            await LoadAsync();
            _onDataChanged?.Invoke();

            SuccessMessage = $"Replenishment '{saved.ReferenceNumber}' (+{CurrencyFormatter.Format(saved.Amount)}) saved. New available balance: {SelectedFund?.AvailableBalanceDisplay}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task GenerateReplenishmentReferenceAsync()
    {
        ReplenishmentReferenceNumber = await _service.GenerateNextReferenceNumberAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        ClearMessages();
        await LoadAsync();
    }

    private static bool TryParsePositiveOrZero(string? text, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(text)) return false;

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out amount) ||
               decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out amount);
    }
}
