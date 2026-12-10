using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinDesk.App.Models;
using FinDesk.App.Services;

namespace FinDesk.App.ViewModels;

public partial class AddExpenseViewModel : ViewModelBase
{
    private readonly IFinDeskService _service;
    private readonly Action? _onDataChanged;

    public ObservableCollection<FundBalanceSummary> Funds { get; } = new();
    public ObservableCollection<ExpenseCategory> Categories { get; } = new();

    [ObservableProperty] private FundBalanceSummary? _selectedFund;
    [ObservableProperty] private ExpenseCategory? _selectedCategory;
    [ObservableProperty] private string _amountText = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private DateTime _expenseDate = DateTime.Today;
    [ObservableProperty] private string _voucherNumber = string.Empty;

    public string AvailableCashDisplay => SelectedFund is null
        ? CurrencyFormatter.Format(0)
        : SelectedFund.AvailableBalanceDisplay;

    public bool IsOverBalance
    {
        get
        {
            if (SelectedFund is null) return false;
            return TryParseAmount(out var amt) && amt > SelectedFund.AvailableBalance;
        }
    }

    public string ProjectedBalanceDisplay
    {
        get
        {
            if (SelectedFund is null) return CurrencyFormatter.Format(0);
            if (!TryParseAmount(out var amt) || amt <= 0)
                return SelectedFund.AvailableBalanceDisplay;

            var projected = SelectedFund.AvailableBalance - amt;
            return CurrencyFormatter.Format(projected);
        }
    }

    public AddExpenseViewModel(IFinDeskService service, Action? onDataChanged = null)
    {
        _service = service;
        _onDataChanged = onDataChanged;
        Title = "Add Expense";
    }

    public override async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            var prevFundId = SelectedFund?.FundId;
            var prevCatId = SelectedCategory?.Id;

            var funds = await _service.GetFundsAsync();
            Funds.Clear();
            foreach (var f in funds)
                Funds.Add(f);

            var categories = await _service.GetCategoriesAsync();
            Categories.Clear();
            foreach (var c in categories)
                Categories.Add(c);

            SelectedFund = prevFundId.HasValue
                ? Funds.FirstOrDefault(f => f.FundId == prevFundId.Value) ?? Funds.FirstOrDefault()
                : Funds.FirstOrDefault();

            SelectedCategory = prevCatId.HasValue
                ? Categories.FirstOrDefault(c => c.Id == prevCatId.Value) ?? Categories.FirstOrDefault()
                : Categories.FirstOrDefault();

            if (string.IsNullOrWhiteSpace(VoucherNumber))
                VoucherNumber = await _service.GenerateNextVoucherNumberAsync();

            NotifyBalanceProperties();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load expense form: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnSelectedFundChanged(FundBalanceSummary? value) => NotifyBalanceProperties();
    partial void OnAmountTextChanged(string value) => NotifyBalanceProperties();

    private void NotifyBalanceProperties()
    {
        OnPropertyChanged(nameof(AvailableCashDisplay));
        OnPropertyChanged(nameof(ProjectedBalanceDisplay));
        OnPropertyChanged(nameof(IsOverBalance));
    }

    private bool TryParseAmount(out decimal amount)
    {
        return decimal.TryParse(AmountText, NumberStyles.Number, CultureInfo.InvariantCulture, out amount) ||
               decimal.TryParse(AmountText, NumberStyles.Number, CultureInfo.CurrentCulture, out amount);
    }

    [RelayCommand]
    private async Task GenerateVoucherAsync()
    {
        VoucherNumber = await _service.GenerateNextVoucherNumberAsync();
    }

    [RelayCommand]
    private void ClearForm()
    {
        ClearMessages();
        AmountText = string.Empty;
        Description = string.Empty;
        ExpenseDate = DateTime.Today;
    }

    [RelayCommand]
    private async Task SaveExpenseAsync()
    {
        ClearMessages();

        if (SelectedFund is null)
        {
            ErrorMessage = "Please select an imprest fund.";
            return;
        }

        if (SelectedCategory is null)
        {
            ErrorMessage = "Please select an expense category.";
            return;
        }

        if (!TryParseAmount(out var amount) || amount <= 0)
        {
            ErrorMessage = "Please enter a valid expense amount greater than ₹0.00.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Description))
        {
            ErrorMessage = "Please enter an expense description.";
            return;
        }

        if (string.IsNullOrWhiteSpace(VoucherNumber))
        {
            ErrorMessage = "Please enter a voucher / reference number.";
            return;
        }

        if (amount > SelectedFund.AvailableBalance)
        {
            ErrorMessage = $"Insufficient cash in '{SelectedFund.Name}'. Available balance is {SelectedFund.AvailableBalanceDisplay}.";
            return;
        }

        try
        {
            IsBusy = true;
            var saved = await _service.AddExpenseAsync(
                SelectedFund.FundId,
                SelectedCategory.Id,
                amount,
                Description,
                ExpenseDate,
                VoucherNumber);

            AmountText = string.Empty;
            Description = string.Empty;
            ExpenseDate = DateTime.Today;
            VoucherNumber = await _service.GenerateNextVoucherNumberAsync();

            await LoadAsync();
            _onDataChanged?.Invoke();
            SuccessMessage = $"Expense '{saved.VoucherNumber}' ({CurrencyFormatter.Format(saved.Amount)}) recorded. Updated available balance: {AvailableCashDisplay}.";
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
}
