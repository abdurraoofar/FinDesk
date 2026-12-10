using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinDesk.App.Models;
using FinDesk.App.Services;

namespace FinDesk.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IFinDeskService _service;

    public DashboardViewModel DashboardVm { get; }
    public ImprestViewModel ImprestVm { get; }
    public AddExpenseViewModel AddExpenseVm { get; }
    public ReplenishmentViewModel ReplenishmentVm { get; }
    public TransactionsViewModel TransactionsVm { get; }
    public ReportsViewModel ReportsVm { get; }
    public SettingsViewModel SettingsVm { get; }

    [ObservableProperty] private ViewModelBase _currentViewModel;
    [ObservableProperty] private string _activeNavKey = "Dashboard";
    [ObservableProperty] private string _companyName = "FinDesk";
    [ObservableProperty] private string _currencyBadge = "INR (₹)";
    [ObservableProperty] private bool _hasDemoData = true;
    [ObservableProperty] private string _headerAvailableCash = "₹0.00";

    public MainViewModel(
        IFinDeskService service,
        Func<string, string?>? saveCsvPathPicker = null,
        Func<string, string, bool>? confirmAction = null,
        Func<string, string?>? savePdfPathPicker = null,
        Action<ReportsData, string>? openPrintPreview = null)
    {
        _service = service;

        DashboardVm = new DashboardViewModel(service, key => _ = NavigateAsync(key));
        ImprestVm = new ImprestViewModel(service, () => _ = RefreshHeaderAsync());
        AddExpenseVm = new AddExpenseViewModel(service, () => _ = RefreshHeaderAsync());
        ReplenishmentVm = new ReplenishmentViewModel(service, () => _ = RefreshHeaderAsync());
        TransactionsVm = new TransactionsViewModel(service);
        ReportsVm = new ReportsViewModel(service, saveCsvPathPicker, savePdfPathPicker, openPrintPreview);
        SettingsVm = new SettingsViewModel(
            service,
            () => _ = RefreshHeaderAsync(),
            confirmAction ?? ((_, _) => true));

        _currentViewModel = DashboardVm;
    }

    public async Task InitializeAsync()
    {
        await _service.InitializeAsync();
        await RefreshHeaderAsync();
        await NavigateAsync("Dashboard");
    }

    [RelayCommand]
    public async Task NavigateAsync(string destination)
    {
        ActiveNavKey = destination;

        CurrentViewModel = destination switch
        {
            "Dashboard" => DashboardVm,
            "Imprest" => ImprestVm,
            "AddExpense" => AddExpenseVm,
            "Replenishment" => ReplenishmentVm,
            "Transactions" => TransactionsVm,
            "Reports" => ReportsVm,
            "Settings" => SettingsVm,
            _ => DashboardVm
        };

        await RefreshHeaderAsync();
        await CurrentViewModel.LoadAsync();
    }

    public async Task RefreshHeaderAsync()
    {
        var summary = await _service.GetDashboardSummaryAsync();
        CompanyName = summary.CompanyName;
        CurrencyBadge = $"{summary.CurrencyCode} ({summary.CurrencySymbol})";
        HasDemoData = summary.HasDemoData;
        HeaderAvailableCash = CurrencyFormatter.Format(summary.AvailablePettyCash);
    }
}
