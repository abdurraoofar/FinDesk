using System.IO;
using System.Windows;
using FinDesk.App.Data;
using FinDesk.App.Models;
using FinDesk.App.Services;
using FinDesk.App.ViewModels;
using FinDesk.App.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace FinDesk.App;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var appDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FinDesk");
            Directory.CreateDirectory(appDataFolder);
            var dbPath = Path.Combine(appDataFolder, "findesk.db");

            var services = new ServiceCollection();
            services.AddDbContextFactory<FinDeskDbContext>(options =>
                options.UseSqlite($"Data Source={dbPath}"));

            services.AddSingleton<IFinDeskService>(sp =>
                new FinDeskService(
                    sp.GetRequiredService<IDbContextFactory<FinDeskDbContext>>(),
                    dbPath));

            services.AddSingleton(sp => new MainViewModel(
                sp.GetRequiredService<IFinDeskService>(),
                PickCsvSavePath,
                ConfirmDialog,
                PickPdfSavePath,
                OpenReportPrintPreview));

            services.AddSingleton<MainWindow>();

            _serviceProvider = services.BuildServiceProvider();

            var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
            var window = _serviceProvider.GetRequiredService<MainWindow>();
            window.DataContext = mainVm;
            MainWindow = window;
            window.Show();

            await mainVm.InitializeAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"FinDesk failed to start:\n\n{ex.Message}",
                "Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private static string? PickCsvSavePath(string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export FinDesk Financial Report (CSV)",
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = defaultFileName,
            DefaultExt = ".csv"
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private static string? PickPdfSavePath(string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export FinDesk Financial Report (PDF)",
            Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
            FileName = defaultFileName,
            DefaultExt = ".pdf"
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private void OpenReportPrintPreview(ReportsData data, string filterSummary)
    {
        var doc = ReportFlowDocumentBuilder.Build(data, filterSummary);
        var preview = new ReportPreviewWindow(doc)
        {
            Owner = MainWindow
        };
        preview.ShowDialog();
    }

    private static bool ConfirmDialog(string title, string message)
    {
        return MessageBox.Show(
            message,
            title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes;
    }
}
