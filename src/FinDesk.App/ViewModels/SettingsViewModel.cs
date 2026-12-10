using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinDesk.App.Services;

namespace FinDesk.App.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly IFinDeskService _service;
    private readonly Action _onSettingsUpdated;
    private readonly Func<string, string, bool> _confirmAction;

    [ObservableProperty] private string _companyName = string.Empty;
    [ObservableProperty] private string _currencyCode = "INR";
    [ObservableProperty] private string _currencySymbol = "₹";
    [ObservableProperty] private string _demoInformation = string.Empty;
    [ObservableProperty] private string _databasePath = string.Empty;
    [ObservableProperty] private string _lastUpdatedDisplay = string.Empty;

    public SettingsViewModel(
        IFinDeskService service,
        Action onSettingsUpdated,
        Func<string, string, bool> confirmAction)
    {
        _service = service;
        _onSettingsUpdated = onSettingsUpdated;
        _confirmAction = confirmAction;
        Title = "Settings";
    }

    public override async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            var settings = await _service.GetSettingsAsync();
            CompanyName = settings.CompanyName;
            CurrencyCode = settings.CurrencyCode;
            CurrencySymbol = settings.CurrencySymbol;
            DemoInformation = settings.DemoInformation;
            DatabasePath = _service.DatabasePath;
            LastUpdatedDisplay = settings.UpdatedAt.ToString("dd MMM yyyy, hh:mm tt");
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load settings: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        ClearMessages();

        if (string.IsNullOrWhiteSpace(CompanyName))
        {
            ErrorMessage = "Company name cannot be empty.";
            return;
        }

        if (string.IsNullOrWhiteSpace(CurrencyCode) || string.IsNullOrWhiteSpace(CurrencySymbol))
        {
            ErrorMessage = "Currency code and symbol are required.";
            return;
        }

        try
        {
            IsBusy = true;
            var updated = await _service.UpdateSettingsAsync(
                CompanyName,
                CurrencyCode,
                CurrencySymbol,
                DemoInformation);

            LastUpdatedDisplay = updated.UpdatedAt.ToString("dd MMM yyyy, hh:mm tt");
            _onSettingsUpdated();
            SuccessMessage = "Company settings saved to SQLite database.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to save settings: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ResetDemoDataAsync()
    {
        ClearMessages();

        var confirmed = _confirmAction(
            "Reset to Fictional Demo Data",
            "This will replace all existing funds, expenses, replenishments, and settings with the original fictional demonstration dataset (₹20,000 initial allocation, ₹5,000 demo expenses, ₹15,000 remaining cash). Continue?");

        if (!confirmed)
            return;

        try
        {
            IsBusy = true;
            await _service.ResetDemoDataAsync();
            await LoadAsync();
            _onSettingsUpdated();
            SuccessMessage = "Database has been reset to the fictional demonstration dataset (₹15,000.00 available cash).";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to reset demo data: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
