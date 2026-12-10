using FinDesk.App.Models;

namespace FinDesk.App.Services;

public interface IFinDeskService
{
    string DatabasePath { get; }

    Task InitializeAsync(CancellationToken ct = default);

    Task<CompanySettings> GetSettingsAsync(CancellationToken ct = default);
    Task<CompanySettings> UpdateSettingsAsync(string companyName, string currencyCode, string currencySymbol, string demoInformation, CancellationToken ct = default);
    Task ResetDemoDataAsync(CancellationToken ct = default);

    Task<DashboardSummary> GetDashboardSummaryAsync(CancellationToken ct = default);

    Task<List<FundBalanceSummary>> GetFundsAsync(CancellationToken ct = default);
    Task<FundBalanceSummary?> GetFundSummaryAsync(int fundId, CancellationToken ct = default);
    Task<ImprestFund> CreateImprestFundAsync(string name, string code, decimal initialBalance, string description, CancellationToken ct = default);
    Task<ImprestFund> RecordInitialAllocationAsync(int fundId, decimal initialBalance, CancellationToken ct = default);
    Task<List<ImprestLedgerEntry>> GetFundLedgerAsync(int fundId, CancellationToken ct = default);
    Task<string> GenerateNextFundCodeAsync(CancellationToken ct = default);

    Task<List<ExpenseCategory>> GetCategoriesAsync(CancellationToken ct = default);

    Task<string> GenerateNextVoucherNumberAsync(CancellationToken ct = default);
    Task<PettyCashExpense> AddExpenseAsync(int fundId, int categoryId, decimal amount, string description, DateTime expenseDate, string voucherNumber, CancellationToken ct = default);

    Task<string> GenerateNextReferenceNumberAsync(CancellationToken ct = default);
    Task<CashReplenishment> AddReplenishmentAsync(int fundId, decimal amount, DateTime replenishmentDate, string referenceNumber, string notes, CancellationToken ct = default);
    Task<List<TransactionItem>> GetReplenishmentHistoryAsync(int? fundId = null, CancellationToken ct = default);

    Task<List<TransactionItem>> GetTransactionsAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        TransactionKind? kindFilter = null,
        int? fundId = null,
        string? searchText = null,
        CancellationToken ct = default);

    Task<ReportsData> GetReportsAsync(DateTime? fromDate = null, DateTime? toDate = null, int? fundId = null, CancellationToken ct = default);
}
