using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinDesk.App.Models;
using FinDesk.App.Services;

namespace FinDesk.App.ViewModels;

public partial class ReplenishmentViewModel : ViewModelBase
{
    private readonly IFinDeskService _service;
    private readonly Action? _onDataChanged;

    public ObservableCollection<FundBalanceSummary> Funds { get; } = new();
    public ObservableCollection<TransactionItem> ReplenishmentHistory { get; } = new();

    [ObservableProperty] private FundBalanceSummary? _selectedFund;
    [ObservableProperty] private string _amountText = string.Empty;
    [ObservableProperty] private DateTime _replenishmentDate = DateTime.Today;
    [ObservableProperty] private string _referenceNumber = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;

    public string AvailableCashDisplay => SelectedFund is null
        ? CurrencyFormatter.Format(0)
        : SelectedFund.AvailableBalanceDisplay;

    public string ProjectedBalanceDisplay
    {
        get
        {
            if (SelectedFund is null) return CurrencyFormatter.Format(0);
            if (!TryParseAmount(out var amt) || amt <= 0)
                return SelectedFund.AvailableBalanceDisplay;

            return CurrencyFormatter.Format(SelectedFund.AvailableBalance + amt);
        }
    }

    public ReplenishmentViewModel(IFinDeskService service, Action? onDataChanged = null)
    {
        _service = service;
        _onDataChanged = onDataChanged;
        Title = "Cash Replenishment";
    }

    public override async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            var prevFundId = SelectedFund?.FundId;

            var funds = await _service.GetFundsAsync();
            Funds.Clear();
            foreach (var f in funds)
                Funds.Add(f);

            SelectedFund = prevFundId.HasValue
                ? Funds.FirstOrDefault(f => f.FundId == prevFundId.Value) ?? Funds.FirstOrDefault()
                : Funds.FirstOrDefault();

            var history = await _service.GetReplenishmentHistoryAsync();
            ReplenishmentHistory.Clear();
            foreach (var item in history)
                ReplenishmentHistory.Add(item);

            if (string.IsNullOrWhiteSpace(ReferenceNumber))
                ReferenceNumber = await _service.GenerateNextReferenceNumberAsync();

            NotifyBalanceProperties();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load replenishment screen: {ex.Message}";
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
    }

    private bool TryParseAmount(out decimal amount)
    {
        return decimal.TryParse(AmountText, NumberStyles.Number, CultureInfo.InvariantCulture, out amount) ||
               decimal.TryParse(AmountText, NumberStyles.Number, CultureInfo.CurrentCulture, out amount);
    }

    [RelayCommand]
    private async Task GenerateReferenceAsync()
    {
        ReferenceNumber = await _service.GenerateNextReferenceNumberAsync();
    }

    [RelayCommand]
    private void ClearForm()
    {
        ClearMessages();
        AmountText = string.Empty;
        Notes = string.Empty;
        ReplenishmentDate = DateTime.Today;
    }

    [RelayCommand]
    private async Task SaveReplenishmentAsync()
    {
        ClearMessages();

        if (SelectedFund is null)
        {
            ErrorMessage = "Please select an imprest fund.";
            return;
        }

        if (!TryParseAmount(out var amount) || amount <= 0)
        {
            ErrorMessage = "Please enter a valid replenishment amount greater than ₹0.00.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ReferenceNumber))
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
                ReferenceNumber,
                Notes);

            AmountText = string.Empty;
            Notes = string.Empty;
            ReplenishmentDate = DateTime.Today;
            ReferenceNumber = await _service.GenerateNextReferenceNumberAsync();

            await LoadAsync();
            _onDataChanged?.Invoke();
            SuccessMessage = $"Replenishment '{saved.ReferenceNumber}' ({CurrencyFormatter.Format(saved.Amount)}) added. Updated available cash: {AvailableCashDisplay}.";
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
