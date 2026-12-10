using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FinDesk.App.Data;
using FinDesk.App.Models;
using FinDesk.App.Services;
using FinDesk.App.ViewModels;
using FinDesk.App.Views;
using Microsoft.EntityFrameworkCore;

namespace FinDesk.Tests;

public sealed class FinDeskServiceTests : IDisposable
{
    private readonly string _dbPath;
    private readonly IDbContextFactory<FinDeskDbContext> _factory;
    private readonly FinDeskService _service;

    public FinDeskServiceTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"findesk_test_{Guid.NewGuid():N}.db");
        _factory = new TestDbContextFactory(_dbPath);
        _service = new FinDeskService(_factory, _dbPath);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { /* ignore cleanup lock */ }
        }
    }

    [Fact]
    public async Task InitializeAsync_SeedsDemoCompanyAndCalculatesExpected15000Balance()
    {
        await _service.InitializeAsync();

        var summary = await _service.GetDashboardSummaryAsync();

        Assert.Contains("Demo", summary.CompanyName, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("INR", summary.CurrencyCode);
        Assert.Equal("₹", summary.CurrencySymbol);
        Assert.Equal(20000.00m, summary.TotalImprestAllocation);
        Assert.Equal(5000.00m, summary.TotalExpenses);
        Assert.Equal(0.00m, summary.TotalReplenishments);
        Assert.Equal(15000.00m, summary.AvailablePettyCash);
        Assert.Equal(4, summary.TotalExpenseCount);
        Assert.True(summary.HasDemoData);
        Assert.All(summary.Funds, f => Assert.True(f.IsDemoData));
        Assert.All(summary.RecentTransactions, t => Assert.True(t.IsDemoData));
    }

    [Fact]
    public async Task AddExpenseAsync_EnforcesAvailableCashRule_AndPersistsValidExpense()
    {
        await _service.InitializeAsync();
        var funds = await _service.GetFundsAsync();
        var categories = await _service.GetCategoriesAsync();
        var fund = funds.Single();
        var category = categories.First();

        // Attempt to spend more than ₹15,000.00
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.AddExpenseAsync(fund.FundId, category.Id, 15000.01m, "Overspend attempt", DateTime.Today, "VCH-FAIL-001"));

        // Valid expense of ₹2,500.00
        var saved = await _service.AddExpenseAsync(fund.FundId, category.Id, 2500.00m, "Printer maintenance", DateTime.Today, "VCH-LIVE-001");
        Assert.Equal(2500.00m, saved.Amount);
        Assert.False(saved.IsDemoData);

        var updated = await _service.GetDashboardSummaryAsync();
        Assert.Equal(7500.00m, updated.TotalExpenses);
        Assert.Equal(12500.00m, updated.AvailablePettyCash);
    }

    [Fact]
    public async Task AddReplenishmentAsync_UpdatesAvailableCash_AndPersistsAcrossRestart()
    {
        await _service.InitializeAsync();
        var funds = await _service.GetFundsAsync();
        var fund = funds.Single();

        var refNo = await _service.GenerateNextReferenceNumberAsync();
        await _service.AddReplenishmentAsync(fund.FundId, 5000.00m, DateTime.Today, refNo, "Bank IMPS top-up");

        // Simulate app restart with a brand new factory + service pointing to same SQLite file
        var restartedFactory = new TestDbContextFactory(_dbPath);
        var restartedService = new FinDeskService(restartedFactory, _dbPath);

        var summary = await restartedService.GetDashboardSummaryAsync();
        Assert.Equal(20000.00m, summary.TotalImprestAllocation);
        Assert.Equal(5000.00m, summary.TotalReplenishments);
        Assert.Equal(5000.00m, summary.TotalExpenses);
        Assert.Equal(20000.00m, summary.AvailablePettyCash);
    }

    [Fact]
    public async Task CreateImprestFundAsync_AndReports_ComputeAccurateBalances()
    {
        await _service.InitializeAsync();

        var newFund = await _service.CreateImprestFundAsync("Branch Office Cash", "IMP-002", 10000.00m, "South branch desk");
        var categories = await _service.GetCategoriesAsync();
        await _service.AddExpenseAsync(newFund.Id, categories.First().Id, 1200.00m, "Branch courier", DateTime.Today, "VCH-BR-001");

        var reports = await _service.GetReportsAsync();
        Assert.Equal(2, reports.CashBalanceStatement.Count);
        Assert.Equal(30000.00m, reports.TotalInitialAllocation);
        Assert.Equal(6200.00m, reports.TotalCumulativeExpenses);
        Assert.Equal(23800.00m, reports.ClosingCashBalance);
        Assert.Equal(5, reports.ExpenseCount);
    }

    [Fact]
    public async Task GetTransactionsAsync_FiltersByTypeDateAndSearch()
    {
        await _service.InitializeAsync();
        var fund = (await _service.GetFundsAsync()).Single();
        await _service.AddReplenishmentAsync(fund.FundId, 3000.00m, DateTime.Today, "REP-TEST-001", "Special audit float");

        var onlyReplenishments = await _service.GetTransactionsAsync(kindFilter: TransactionKind.Replenishment);
        Assert.Single(onlyReplenishments);
        Assert.Equal("REP-TEST-001", onlyReplenishments[0].ReferenceOrVoucher);

        var searchStationery = await _service.GetTransactionsAsync(searchText: "Stationery");
        Assert.Single(searchStationery);
        Assert.Equal(1500.00m, searchStationery[0].Amount);
    }

    [Fact]
    public async Task MainViewModel_NavigatesAllSevenScreensWithoutError()
    {
        var mainVm = new MainViewModel(_service);
        await mainVm.InitializeAsync();

        string[] screens = ["Dashboard", "Imprest", "AddExpense", "Replenishment", "Transactions", "Reports", "Settings"];
        foreach (var screen in screens)
        {
            await mainVm.NavigateAsync(screen);
            Assert.Equal(screen, mainVm.ActiveNavKey);
            Assert.False(mainVm.CurrentViewModel.HasError, $"Screen '{screen}' had error: {mainVm.CurrentViewModel.ErrorMessage}");
        }

        Assert.Equal("₹15,000.00", mainVm.HeaderAvailableCash);
    }

    [Fact]
    public async Task WpfViewsAndResources_InstantiateCleanlyWithDataContext()
    {
        var mainVm = new MainViewModel(_service);
        await mainVm.InitializeAsync();

        Exception? uiException = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null)
                {
                    var app = new FinDesk.App.App();
                    app.InitializeComponent();
                }

                var window = new FinDesk.App.MainWindow { DataContext = mainVm };
                window.Measure(new Size(1360, 840));
                window.Arrange(new Rect(0, 0, 1360, 840));
                window.UpdateLayout();
                window.ApplyResponsiveShell(1360);
                Assert.False(window.IsCompactMode);
                Assert.False(window.IsDrawerOpen);

                // Verify narrow compact layout & drawer toggle
                window.ApplyResponsiveShell(480);
                Assert.True(window.IsCompactMode);
                Assert.False(window.IsDrawerOpen);
                window.ToggleDrawer(true);
                Assert.True(window.IsDrawerOpen);
                window.ToggleDrawer(false);
                Assert.False(window.IsDrawerOpen);

                // Restore wide
                window.ApplyResponsiveShell(1360);
                Assert.False(window.IsCompactMode);

                var snapDir = Environment.GetEnvironmentVariable("FINDESK_SNAPSHOT_DIR");
                if (!string.IsNullOrWhiteSpace(snapDir))
                {
                    Directory.CreateDirectory(snapDir);
                    RenderSnapshot(window, 1360, 840, Path.Combine(snapDir, "wide_dashboard.png"));

                    window.ApplyResponsiveShell(480);
                    RenderSnapshot(window, 480, 820, Path.Combine(snapDir, "narrow_dashboard.png"));

                    window.ToggleDrawer(true);
                    RenderSnapshot(window, 480, 820, Path.Combine(snapDir, "narrow_drawer.png"));
                    window.ToggleDrawer(false);

                    mainVm.NavigateAsync("Imprest").GetAwaiter().GetResult();
                    RenderSnapshot(window, 480, 860, Path.Combine(snapDir, "narrow_imprest.png"));

                    mainVm.NavigateAsync("Reports").GetAwaiter().GetResult();
                    RenderSnapshot(window, 480, 860, Path.Combine(snapDir, "narrow_reports.png"));

                    window.ApplyResponsiveShell(1360);
                }

                FrameworkElement[] views =
                [
                    new DashboardView { DataContext = mainVm.DashboardVm },
                    new ImprestView { DataContext = mainVm.ImprestVm },
                    new AddExpenseView { DataContext = mainVm.AddExpenseVm },
                    new ReplenishmentView { DataContext = mainVm.ReplenishmentVm },
                    new TransactionsView { DataContext = mainVm.TransactionsVm },
                    new ReportsView { DataContext = mainVm.ReportsVm },
                    new SettingsView { DataContext = mainVm.SettingsVm }
                ];

                Size[] viewportSizes = [new Size(1100, 760), new Size(760, 720), new Size(460, 760)];
                foreach (var size in viewportSizes)
                {
                    foreach (var v in views)
                    {
                        v.Measure(size);
                        v.Arrange(new Rect(new Point(0, 0), size));
                        v.UpdateLayout();
                    }
                }

                var sampleReport = new ReportsData
                {
                    CompanyName = "Demo Co",
                    TotalInitialAllocation = 20000m,
                    TotalCumulativeExpenses = 5000m,
                    CashBalanceStatement = [new FundBalanceSummary { Code = "IMP-1", Name = "Main", InitialBalance = 20000m, TotalExpenses = 5000m }],
                    CategoryBreakdown = [new CategoryExpenseReportItem { CategoryName = "Stationery", TransactionCount = 1, TotalAmount = 1500m, SharePercentage = 100 }],
                    MonthlySummary = [new MonthlySummaryReportItem { MonthLabel = "December 2026", ExpenseCount = 1, TotalExpenses = 1500m }],
                    TransactionStatement = [new TransactionItem { Date = DateTime.Today, ReferenceOrVoucher = "VCH-1", Kind = TransactionKind.Expense, CategoryName = "Stationery", Description = "Paper", Amount = 1500m }]
                };
                var doc = ReportFlowDocumentBuilder.Build(sampleReport, "All Imprest Funds");
                var preview = new ReportPreviewWindow(doc);
                preview.Measure(new Size(920, 780));
                preview.Arrange(new Rect(0, 0, 920, 780));

                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception ex)
            {
                uiException = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(uiException);
    }

    private static void RenderSnapshot(FinDesk.App.MainWindow window, int width, int height, string filePath)
    {
        var root = (FrameworkElement)window.Content;
        root.Width = width;
        root.Height = height;
        for (var i = 0; i < 2; i++)
        {
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
        }

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(filePath);
        encoder.Save(fs);
    }

    [Fact]
    public async Task ImprestModule_EndToEndLifecycle_MatchesExampleAndPersistsAcrossRestart()
    {
        var mainVm = new MainViewModel(_service);
        await mainVm.InitializeAsync();
        await mainVm.NavigateAsync("Imprest");

        var imprestVm = mainVm.ImprestVm;

        // 1. Create an imprest fund with ₹0, then 2. Record initial cash allocation = ₹20,000
        imprestVm.NewFundName = "Regional Operations Imprest";
        imprestVm.NewFundCode = "IMP-REG-01";
        imprestVm.NewInitialBalanceText = "0";
        imprestVm.NewFundDescription = "Regional branch petty cash";
        await imprestVm.CreateFundCommand.ExecuteAsync(null);

        Assert.False(imprestVm.HasError, imprestVm.ErrorMessage);
        Assert.NotNull(imprestVm.SelectedFund);
        Assert.Equal("IMP-REG-01", imprestVm.SelectedFund!.Code);
        Assert.True(imprestVm.CanRecordInitialAllocation);

        imprestVm.AllocationAmountText = "20000";
        await imprestVm.RecordInitialAllocationCommand.ExecuteAsync(null);

        Assert.False(imprestVm.HasError, imprestVm.ErrorMessage);
        Assert.False(imprestVm.CanRecordInitialAllocation);
        Assert.Equal(20000.00m, imprestVm.SelectedFund!.AvailableBalance);

        // 3. Add petty cash expenses: 1500, 1000, 500, 2000 => Remaining = 15,000
        var today = DateTime.Today;
        await RecordImprestExpenseAsync(imprestVm, "Stationery", "1500", today.AddDays(-3), "VCH-REG-001", "Office stationery");
        await RecordImprestExpenseAsync(imprestVm, "Transportation", "1000", today.AddDays(-2), "VCH-REG-002", "Local transport");
        await RecordImprestExpenseAsync(imprestVm, "Food", "500", today.AddDays(-1), "VCH-REG-003", "Staff refreshments");
        await RecordImprestExpenseAsync(imprestVm, "Office Maintenance", "2000", today, "VCH-REG-004", "AC maintenance");

        Assert.Equal(5000.00m, imprestVm.SelectedFund!.TotalExpenses);
        Assert.Equal(15000.00m, imprestVm.SelectedFund!.AvailableBalance);
        Assert.Equal("₹15,000.00", imprestVm.SelectedFund!.AvailableBalanceDisplay);

        // 7 & 8. Validate invalid amounts and prevent expenses exceeding available funds
        imprestVm.ExpenseAmountText = "0";
        imprestVm.ExpenseVoucherNumber = "VCH-REG-BAD1";
        imprestVm.ExpenseDescription = "Zero amount test";
        await imprestVm.AddExpenseCommand.ExecuteAsync(null);
        Assert.True(imprestVm.HasError);

        imprestVm.ExpenseAmountText = "-250";
        imprestVm.ExpenseVoucherNumber = "VCH-REG-BAD2";
        imprestVm.ExpenseDescription = "Negative amount test";
        await imprestVm.AddExpenseCommand.ExecuteAsync(null);
        Assert.True(imprestVm.HasError);

        imprestVm.ExpenseAmountText = "15000.01";
        imprestVm.ExpenseVoucherNumber = "VCH-REG-OVER";
        imprestVm.ExpenseDescription = "Overspend test";
        await imprestVm.AddExpenseCommand.ExecuteAsync(null);
        Assert.True(imprestVm.HasError);
        Assert.Contains("exceeds available balance", imprestVm.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(15000.00m, imprestVm.SelectedFund!.AvailableBalance);

        // 4 & 6. Add replenishment of ₹2,000 => New balance = ₹17,000
        imprestVm.ReplenishmentAmountText = "2000";
        imprestVm.ReplenishmentDate = today;
        imprestVm.ReplenishmentReferenceNumber = "REP-REG-001";
        imprestVm.ReplenishmentNotes = "Monthly top-up";
        await imprestVm.AddReplenishmentCommand.ExecuteAsync(null);

        Assert.False(imprestVm.HasError, imprestVm.ErrorMessage);
        Assert.Equal(2000.00m, imprestVm.SelectedFund!.TotalReplenishments);
        Assert.Equal(17000.00m, imprestVm.SelectedFund!.AvailableBalance);
        Assert.Equal("₹17,000.00", imprestVm.SelectedFund!.AvailableBalanceDisplay);

        // 5. Transaction history has all 6 entries (1 allocation + 4 expenses + 1 replenishment)
        Assert.Equal(6, imprestVm.SelectedFundTransactions.Count);
        Assert.Equal(17000.00m, imprestVm.SelectedFundTransactions.First().RunningBalance);
        Assert.Equal(20000.00m, imprestVm.SelectedFundTransactions.Last().RunningBalance);

        // 10. Dashboard reflects actual database figures (Demo 15,000 + Regional 17,000 = 32,000)
        await mainVm.NavigateAsync("Dashboard");
        Assert.Equal("₹40,000.00", mainVm.DashboardVm.TotalImprestAllocationDisplay);
        Assert.Equal("₹10,000.00", mainVm.DashboardVm.TotalExpensesDisplay);
        Assert.Equal("₹2,000.00", mainVm.DashboardVm.TotalReplenishmentsDisplay);
        Assert.Equal("₹32,000.00", mainVm.DashboardVm.AvailablePettyCashDisplay);

        // 9. Close & reopen application against the same SQLite file
        var reopenedService = new FinDeskService(new TestDbContextFactory(_dbPath), _dbPath);
        var reopenedVm = new MainViewModel(reopenedService);
        await reopenedVm.InitializeAsync();

        Assert.Equal("₹40,000.00", reopenedVm.DashboardVm.TotalImprestAllocationDisplay);
        Assert.Equal("₹32,000.00", reopenedVm.DashboardVm.AvailablePettyCashDisplay);

        await reopenedVm.NavigateAsync("Imprest");
        var persistedRegional = reopenedVm.ImprestVm.Funds.Single(f => f.Code == "IMP-REG-01");
        Assert.Equal(20000.00m, persistedRegional.InitialBalance);
        Assert.Equal(5000.00m, persistedRegional.TotalExpenses);
        Assert.Equal(2000.00m, persistedRegional.TotalReplenishments);
        Assert.Equal(17000.00m, persistedRegional.AvailableBalance);
    }

    [Fact]
    public async Task ImprestLedger_CleanFundExample_ExactRunningBalances_20000_To_15000_To_17000()
    {
        await _service.InitializeAsync();

        // Create an isolated fund without demo noise on the fund itself
        var fund = await _service.CreateImprestFundAsync("Clean Example Fund", "IMP-EX-01", 20000.00m, "Prompt example verification");
        var categories = (await _service.GetCategoriesAsync()).ToDictionary(c => c.Name, c => c.Id);

        var t0 = DateTime.Today.AddDays(-5);
        await _service.AddExpenseAsync(fund.Id, categories["Stationery"], 1500.00m, "Stationery", t0.AddDays(1), "VCH-EX-1");
        await _service.AddExpenseAsync(fund.Id, categories["Transportation"], 1000.00m, "Transport", t0.AddDays(2), "VCH-EX-2");
        await _service.AddExpenseAsync(fund.Id, categories["Food"], 500.00m, "Food", t0.AddDays(3), "VCH-EX-3");
        await _service.AddExpenseAsync(fund.Id, categories["Office Maintenance"], 2000.00m, "Maintenance", t0.AddDays(4), "VCH-EX-4");

        var midSummary = await _service.GetFundSummaryAsync(fund.Id);
        Assert.NotNull(midSummary);
        Assert.Equal(15000.00m, midSummary!.AvailableBalance);

        await _service.AddReplenishmentAsync(fund.Id, 2000.00m, t0.AddDays(5), "REP-EX-1", "Replenishment");

        var finalSummary = await _service.GetFundSummaryAsync(fund.Id);
        Assert.Equal(17000.00m, finalSummary!.AvailableBalance);

        // Ledger ordered newest-first; reverse to check chronological running balances
        var chronological = (await _service.GetFundLedgerAsync(fund.Id)).AsEnumerable().Reverse().ToList();
        Assert.Equal(
            [20000.00m, 18500.00m, 17500.00m, 17000.00m, 15000.00m, 17000.00m],
            chronological.Select(x => x.RunningBalance).ToArray());
    }

    [Fact]
    public async Task TransactionsViewModel_SearchByDescriptionOrReference_AndFilterByDateAndType()
    {
        await _service.InitializeAsync();
        var fund = (await _service.GetFundsAsync()).Single();
        var categories = (await _service.GetCategoriesAsync()).ToDictionary(c => c.Name, c => c.Id);

        var specialDate = DateTime.Today.AddDays(-20);
        await _service.AddExpenseAsync(fund.FundId, categories["Stationery"], 750.00m, "Laser toner cartridge", specialDate, "VCH-TONER-99");
        await _service.AddReplenishmentAsync(fund.FundId, 2000.00m, DateTime.Today, "REP-AUDIT-77", "Monthly top-up float");

        var vm = new TransactionsViewModel(_service);
        await vm.LoadAsync();

        // Shows all 4 demo expenses + 1 live expense + 1 live replenishment = 6
        Assert.Equal(6, vm.FilteredCount);
        Assert.Equal("₹5,750.00", vm.FilteredExpensesDisplay);
        Assert.Equal("₹2,000.00", vm.FilteredReplenishmentsDisplay);

        // Search by reference number
        vm.SearchText = "VCH-TONER-99";
        await vm.ApplyFiltersCommand.ExecuteAsync(null);
        Assert.Single(vm.Transactions);
        Assert.Equal("Laser toner cartridge", vm.Transactions[0].Description);
        Assert.Equal("Stationery", vm.Transactions[0].CategoryName);
        Assert.Equal("Expense", vm.Transactions[0].TypeLabel);

        // Search by description
        vm.SearchText = "Monthly top-up";
        await vm.ApplyFiltersCommand.ExecuteAsync(null);
        Assert.Single(vm.Transactions);
        Assert.Equal("REP-AUDIT-77", vm.Transactions[0].ReferenceOrVoucher);
        Assert.Equal("Replenishment", vm.Transactions[0].TypeLabel);

        // Clear and filter by date range & type
        await vm.ClearFiltersCommand.ExecuteAsync(null);
        Assert.Equal(6, vm.FilteredCount);

        vm.FromDate = specialDate.AddDays(-1);
        vm.ToDate = specialDate.AddDays(1);
        vm.SelectedTypeOption = "Expense";
        await vm.ApplyFiltersCommand.ExecuteAsync(null);
        Assert.Single(vm.Transactions);
        Assert.Equal(750.00m, vm.Transactions[0].Amount);
    }

    [Fact]
    public async Task Reports_TotalsReconcileWithTransactions_AndExportsValidPdfCsvAndFlowDocument()
    {
        await _service.InitializeAsync();
        var fund = (await _service.GetFundsAsync()).Single();
        var categories = (await _service.GetCategoriesAsync()).ToDictionary(c => c.Name, c => c.Id);

        await _service.AddExpenseAsync(fund.FundId, categories["Food"], 300.00m, "Team snacks", DateTime.Today, "VCH-RPT-1");
        await _service.AddReplenishmentAsync(fund.FundId, 2000.00m, DateTime.Today, "REP-RPT-1", "Cash float replenishment");

        var report = await _service.GetReportsAsync();
        var allTransactions = await _service.GetTransactionsAsync();

        // Verify report totals reconcile directly against transaction records
        var txExpenseTotal = allTransactions.Where(t => t.IsExpense).Sum(t => t.Amount);
        var txReplenishmentTotal = allTransactions.Where(t => t.IsReplenishment).Sum(t => t.Amount);

        Assert.Equal(allTransactions.Count, report.TransactionStatement.Count);
        Assert.Equal(txExpenseTotal, report.TotalExpenses);
        Assert.Equal(txExpenseTotal, report.TotalCumulativeExpenses);
        Assert.Equal(txReplenishmentTotal, report.PeriodReplenishments);
        Assert.Equal(txReplenishmentTotal, report.TotalReplenishments);
        Assert.Equal(txExpenseTotal, report.CategoryBreakdown.Sum(c => c.TotalAmount));
        Assert.Equal(txExpenseTotal, report.MonthlySummary.Sum(m => m.TotalExpenses));
        Assert.Equal(txReplenishmentTotal, report.MonthlySummary.Sum(m => m.TotalReplenishments));
        Assert.Equal(
            report.TotalInitialAllocation + report.TotalReplenishments - report.TotalCumulativeExpenses,
            report.ClosingCashBalance);
        Assert.Equal(16700.00m, report.ClosingCashBalance); // 20,000 - 5,300 + 2,000

        // Verify PDF & CSV exports via ReportsViewModel
        var pdfPath = Path.Combine(Path.GetTempPath(), $"findesk_rpt_{Guid.NewGuid():N}.pdf");
        var csvPath = Path.Combine(Path.GetTempPath(), $"findesk_rpt_{Guid.NewGuid():N}.csv");
        bool previewInvoked = false;

        try
        {
            var reportsVm = new ReportsViewModel(
                _service,
                _ => csvPath,
                _ => pdfPath,
                (data, filter) =>
                {
                    previewInvoked = data.TransactionStatement.Count == allTransactions.Count && !string.IsNullOrWhiteSpace(filter);
                });

            await reportsVm.LoadAsync();
            Assert.Equal(allTransactions.Count, reportsVm.StatementTransactionCount);
            Assert.Equal("₹16,700.00", reportsVm.StatementClosingBalanceDisplay);

            await reportsVm.PrintPreviewCommand.ExecuteAsync(null);
            Assert.True(previewInvoked);

            await reportsVm.ExportPdfCommand.ExecuteAsync(null);
            Assert.True(File.Exists(pdfPath));
            var pdfText = System.Text.Encoding.ASCII.GetString(await File.ReadAllBytesAsync(pdfPath));
            Assert.StartsWith("%PDF-1.4", pdfText);
            Assert.Contains("%%EOF", pdfText);
            Assert.Contains("VCH-RPT-1", pdfText);
            Assert.Contains("REP-RPT-1", pdfText);

            await reportsVm.ExportCsvCommand.ExecuteAsync(null);
            Assert.True(File.Exists(csvPath));
            var csvText = await File.ReadAllTextAsync(csvPath);
            Assert.Contains("TRANSACTION STATEMENT", csvText);
            Assert.Contains("VCH-RPT-1", csvText);
        }
        finally
        {
            if (File.Exists(pdfPath)) File.Delete(pdfPath);
            if (File.Exists(csvPath)) File.Delete(csvPath);
        }
    }

    [Fact]
    public async Task AllSevenScreens_ExecuteCoreOperationsEndToEnd()
    {
        var mainVm = new MainViewModel(_service);
        await mainVm.InitializeAsync();

        // 1. Dashboard
        Assert.Equal("₹15,000.00", mainVm.DashboardVm.AvailablePettyCashDisplay);

        // 2. Add Expense screen
        await mainVm.NavigateAsync("AddExpense");
        mainVm.AddExpenseVm.AmountText = "1000";
        mainVm.AddExpenseVm.Description = "Courier dispatch";
        mainVm.AddExpenseVm.VoucherNumber = "VCH-E2E-1";
        await mainVm.AddExpenseVm.SaveExpenseCommand.ExecuteAsync(null);
        Assert.False(mainVm.AddExpenseVm.HasError, mainVm.AddExpenseVm.ErrorMessage);

        // 3. Replenishment screen
        await mainVm.NavigateAsync("Replenishment");
        mainVm.ReplenishmentVm.AmountText = "3000";
        mainVm.ReplenishmentVm.ReferenceNumber = "REP-E2E-1";
        mainVm.ReplenishmentVm.Notes = "Cash float top-up";
        await mainVm.ReplenishmentVm.SaveReplenishmentCommand.ExecuteAsync(null);
        Assert.False(mainVm.ReplenishmentVm.HasError, mainVm.ReplenishmentVm.ErrorMessage);

        // 4. Imprest screen
        await mainVm.NavigateAsync("Imprest");
        Assert.Equal("₹17,000.00", mainVm.ImprestVm.TotalAvailableBalanceDisplay);

        // 5. Transactions screen
        await mainVm.NavigateAsync("Transactions");
        Assert.Equal(6, mainVm.TransactionsVm.FilteredCount);

        // 6. Reports screen
        await mainVm.NavigateAsync("Reports");
        Assert.Equal("₹17,000.00", mainVm.ReportsVm.StatementClosingBalanceDisplay);
        Assert.Equal(6, mainVm.ReportsVm.StatementTransactionCount);

        // 7. Settings screen
        await mainVm.NavigateAsync("Settings");
        mainVm.SettingsVm.CompanyName = "FinDesk Client Showcase Corp";
        await mainVm.SettingsVm.SaveSettingsCommand.ExecuteAsync(null);
        Assert.False(mainVm.SettingsVm.HasError, mainVm.SettingsVm.ErrorMessage);

        await mainVm.NavigateAsync("Dashboard");
        Assert.Equal("FinDesk Client Showcase Corp", mainVm.DashboardVm.CompanyName);
        Assert.Equal("₹17,000.00", mainVm.DashboardVm.AvailablePettyCashDisplay);
    }

    private static async Task RecordImprestExpenseAsync(
        ImprestViewModel vm,
        string categoryName,
        string amount,
        DateTime date,
        string voucher,
        string description)
    {
        vm.SelectedExpenseCategory = vm.Categories.First(c => c.Name == categoryName);
        vm.ExpenseAmountText = amount;
        vm.ExpenseDate = date;
        vm.ExpenseVoucherNumber = voucher;
        vm.ExpenseDescription = description;
        await vm.AddExpenseCommand.ExecuteAsync(null);
        Assert.False(vm.HasError, vm.ErrorMessage);
    }

    private sealed class TestDbContextFactory : IDbContextFactory<FinDeskDbContext>
    {
        private readonly string _dbPath;

        public TestDbContextFactory(string dbPath) => _dbPath = dbPath;

        public FinDeskDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<FinDeskDbContext>()
                .UseSqlite($"Data Source={_dbPath}")
                .Options;
            return new FinDeskDbContext(options);
        }
    }
}
