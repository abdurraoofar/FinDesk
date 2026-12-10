using System.Data;
using FinDesk.App.Data;
using FinDesk.App.Models;
using Microsoft.EntityFrameworkCore;

namespace FinDesk.App.Services;

public class FinDeskService : IFinDeskService
{
    private readonly IDbContextFactory<FinDeskDbContext> _contextFactory;

    public string DatabasePath { get; }

    public FinDeskService(IDbContextFactory<FinDeskDbContext> contextFactory, string databasePath)
    {
        _contextFactory = contextFactory;
        DatabasePath = databasePath;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        await DbInitializer.InitializeAsync(context, ct);
        var settings = await context.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is not null && !string.IsNullOrWhiteSpace(settings.CurrencySymbol))
        {
            CurrencyFormatter.CurrentSymbol = settings.CurrencySymbol;
        }
    }

    public async Task<CompanySettings> GetSettingsAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        var settings = await context.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            await DbInitializer.InitializeAsync(context, ct);
            settings = await context.CompanySettings.AsNoTracking().FirstAsync(ct);
        }

        CurrencyFormatter.CurrentSymbol = settings.CurrencySymbol;
        return settings;
    }

    public async Task<CompanySettings> UpdateSettingsAsync(
        string companyName,
        string currencyCode,
        string currencySymbol,
        string demoInformation,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyName))
            throw new ArgumentException("Company name is required.", nameof(companyName));
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", nameof(currencyCode));
        if (string.IsNullOrWhiteSpace(currencySymbol))
            throw new ArgumentException("Currency symbol is required.", nameof(currencySymbol));

        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        await using var tx = await context.Database.BeginTransactionAsync(ct);

        var settings = await context.CompanySettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new CompanySettings();
            context.CompanySettings.Add(settings);
        }

        settings.CompanyName = companyName.Trim();
        settings.CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        settings.CurrencySymbol = currencySymbol.Trim();
        settings.DemoInformation = demoInformation.Trim();
        settings.UpdatedAt = DateTime.Now;

        await context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        CurrencyFormatter.CurrentSymbol = settings.CurrencySymbol;
        return settings;
    }

    public async Task ResetDemoDataAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        await DbInitializer.ResetToDemoDataAsync(context, ct);
        var settings = await context.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is not null)
        {
            CurrencyFormatter.CurrentSymbol = settings.CurrencySymbol;
        }
    }

    public async Task<DashboardSummary> GetDashboardSummaryAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);

        var settings = await context.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is not null)
            CurrencyFormatter.CurrentSymbol = settings.CurrencySymbol;

        var funds = await BuildFundSummariesAsync(context, ct);
        var expenses = await context.PettyCashExpenses
            .AsNoTracking()
            .Include(e => e.ImprestFund)
            .Include(e => e.ExpenseCategory)
            .ToListAsync(ct);
        var replenishments = await context.CashReplenishments
            .AsNoTracking()
            .Include(r => r.ImprestFund)
            .ToListAsync(ct);

        var totalInitial = funds.Sum(f => f.InitialBalance);
        var totalReplenishments = replenishments.Sum(r => r.Amount);
        var totalExpenses = expenses.Sum(e => e.Amount);
        var availableCash = totalInitial + totalReplenishments - totalExpenses;

        var recentTransactions = MapToTransactions(expenses, replenishments)
            .OrderByDescending(t => t.Date)
            .ThenByDescending(t => t.SourceId)
            .Take(8)
            .ToList();

        var topCategories = expenses
            .GroupBy(e => new { e.ExpenseCategoryId, Name = e.ExpenseCategory?.Name ?? "Uncategorized" })
            .Select(g => new CategoryExpenseReportItem
            {
                CategoryId = g.Key.ExpenseCategoryId,
                CategoryName = g.Key.Name,
                TransactionCount = g.Count(),
                TotalAmount = g.Sum(x => x.Amount),
                SharePercentage = totalExpenses <= 0 ? 0 : (double)(g.Sum(x => x.Amount) / totalExpenses) * 100.0
            })
            .OrderByDescending(c => c.TotalAmount)
            .ToList();

        return new DashboardSummary
        {
            CompanyName = settings?.CompanyName ?? "FinDesk",
            CurrencyCode = settings?.CurrencyCode ?? "INR",
            CurrencySymbol = settings?.CurrencySymbol ?? "₹",
            TotalImprestAllocation = totalInitial,
            AvailablePettyCash = availableCash,
            TotalExpenses = totalExpenses,
            TotalReplenishments = totalReplenishments,
            TotalExpenseCount = expenses.Count,
            TotalReplenishmentCount = replenishments.Count,
            ActiveFundsCount = funds.Count(f => f.IsActive),
            HasDemoData = funds.Any(f => f.IsDemoData) || expenses.Any(e => e.IsDemoData) || replenishments.Any(r => r.IsDemoData),
            RecentTransactions = recentTransactions,
            TopCategories = topCategories,
            Funds = funds
        };
    }

    public async Task<List<FundBalanceSummary>> GetFundsAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        return await BuildFundSummariesAsync(context, ct);
    }

    public async Task<FundBalanceSummary?> GetFundSummaryAsync(int fundId, CancellationToken ct = default)
    {
        var funds = await GetFundsAsync(ct);
        return funds.FirstOrDefault(f => f.FundId == fundId);
    }

    public async Task<string> GenerateNextFundCodeAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        var count = await context.ImprestFunds.CountAsync(ct);
        var next = count + 1;
        string candidate;
        do
        {
            candidate = $"IMP-{next:D3}";
            next++;
        } while (await context.ImprestFunds.AnyAsync(f => f.Code == candidate, ct));

        return candidate;
    }

    public async Task<ImprestFund> CreateImprestFundAsync(
        string name,
        string code,
        decimal initialBalance,
        string description,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Fund name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Fund code is required.", nameof(code));
        if (initialBalance < 0)
            throw new ArgumentException("Initial balance cannot be negative.", nameof(initialBalance));

        var trimmedName = name.Trim();
        var trimmedCode = code.Trim().ToUpperInvariant();

        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        if (await context.ImprestFunds.AnyAsync(f => f.Code.ToUpper() == trimmedCode, ct))
            throw new InvalidOperationException($"An imprest fund with code '{trimmedCode}' already exists.");

        var fund = new ImprestFund
        {
            Name = trimmedName,
            Code = trimmedCode,
            InitialBalance = decimal.Round(initialBalance, 2),
            Description = description?.Trim() ?? string.Empty,
            CreatedAt = DateTime.Now,
            IsActive = true,
            IsDemoData = false
        };

        context.ImprestFunds.Add(fund);
        await context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return fund;
    }

    public async Task<ImprestFund> RecordInitialAllocationAsync(
        int fundId,
        decimal initialBalance,
        CancellationToken ct = default)
    {
        if (initialBalance <= 0)
            throw new ArgumentException("Initial cash allocation must be greater than zero.", nameof(initialBalance));

        var rounded = decimal.Round(initialBalance, 2);

        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var fund = await context.ImprestFunds.FirstOrDefaultAsync(f => f.Id == fundId, ct)
            ?? throw new InvalidOperationException("Selected imprest fund was not found.");

        if (fund.InitialBalance > 0)
            throw new InvalidOperationException(
                $"Initial allocation ({CurrencyFormatter.Format(fund.InitialBalance)}) is already recorded for '{fund.Name}'. Use Replenishment to add more funds.");

        fund.InitialBalance = rounded;
        await context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return fund;
    }

    public async Task<List<ImprestLedgerEntry>> GetFundLedgerAsync(int fundId, CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);

        var fund = await context.ImprestFunds
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fundId, ct);

        if (fund is null)
            return new List<ImprestLedgerEntry>();

        var expenses = await context.PettyCashExpenses
            .AsNoTracking()
            .Include(e => e.ExpenseCategory)
            .Where(e => e.ImprestFundId == fundId)
            .ToListAsync(ct);

        var replenishments = await context.CashReplenishments
            .AsNoTracking()
            .Where(r => r.ImprestFundId == fundId)
            .ToListAsync(ct);

        var movements = new List<ImprestLedgerEntry>();

        foreach (var e in expenses)
        {
            movements.Add(new ImprestLedgerEntry
            {
                EntryKind = ImprestEntryKind.Expense,
                Date = e.ExpenseDate,
                CreatedAt = e.CreatedAt,
                ReferenceOrVoucher = e.VoucherNumber,
                CategoryOrSource = e.ExpenseCategory?.Name ?? "Expense",
                Description = e.Description,
                Amount = e.Amount,
                IsDemoData = e.IsDemoData
            });
        }

        foreach (var r in replenishments)
        {
            movements.Add(new ImprestLedgerEntry
            {
                EntryKind = ImprestEntryKind.Replenishment,
                Date = r.ReplenishmentDate,
                CreatedAt = r.CreatedAt,
                ReferenceOrVoucher = r.ReferenceNumber,
                CategoryOrSource = "Cash Replenishment",
                Description = r.Notes,
                Amount = r.Amount,
                IsDemoData = r.IsDemoData
            });
        }

        var orderedMovements = movements
            .OrderBy(m => m.Date)
            .ThenBy(m => m.CreatedAt)
            .ToList();

        var chronological = new List<ImprestLedgerEntry>();

        if (fund.InitialBalance > 0)
        {
            chronological.Add(new ImprestLedgerEntry
            {
                EntryKind = ImprestEntryKind.Allocation,
                Date = fund.CreatedAt.Date,
                CreatedAt = fund.CreatedAt,
                ReferenceOrVoucher = fund.Code,
                CategoryOrSource = "Initial Allocation",
                Description = string.IsNullOrWhiteSpace(fund.Description)
                    ? $"Initial cash allocation for {fund.Name}"
                    : fund.Description,
                Amount = fund.InitialBalance,
                IsDemoData = fund.IsDemoData
            });
        }

        chronological.AddRange(orderedMovements);

        decimal running = 0m;
        foreach (var entry in chronological)
        {
            running = entry.IsExpense
                ? running - entry.Amount
                : running + entry.Amount;
            entry.RunningBalance = running;
        }

        chronological.Reverse();
        return chronological;
    }

    public async Task<List<ExpenseCategory>> GetCategoriesAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        return await context.ExpenseCategories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync(ct);
    }

    public async Task<string> GenerateNextVoucherNumberAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        var count = await context.PettyCashExpenses.CountAsync(ct);
        var next = count + 1;
        var datePart = DateTime.Today.ToString("yyyyMMdd");
        string candidate;
        do
        {
            candidate = $"VCH-{datePart}-{next:D3}";
            next++;
        } while (await context.PettyCashExpenses.AnyAsync(e => e.VoucherNumber == candidate, ct));

        return candidate;
    }

    public async Task<PettyCashExpense> AddExpenseAsync(
        int fundId,
        int categoryId,
        decimal amount,
        string description,
        DateTime expenseDate,
        string voucherNumber,
        CancellationToken ct = default)
    {
        if (amount <= 0)
            throw new ArgumentException("Expense amount must be greater than zero.", nameof(amount));
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Expense description is required.", nameof(description));
        if (string.IsNullOrWhiteSpace(voucherNumber))
            throw new ArgumentException("Voucher / reference number is required.", nameof(voucherNumber));

        var roundedAmount = decimal.Round(amount, 2);
        var trimmedVoucher = voucherNumber.Trim().ToUpperInvariant();
        var trimmedDescription = description.Trim();

        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var fund = await context.ImprestFunds.FirstOrDefaultAsync(f => f.Id == fundId, ct)
            ?? throw new InvalidOperationException("Selected imprest fund was not found.");

        var categoryExists = await context.ExpenseCategories.AnyAsync(c => c.Id == categoryId, ct);
        if (!categoryExists)
            throw new InvalidOperationException("Selected expense category was not found.");

        if (await context.PettyCashExpenses.AnyAsync(e => e.VoucherNumber.ToUpper() == trimmedVoucher, ct))
            throw new InvalidOperationException($"Voucher number '{trimmedVoucher}' already exists. Please use a unique voucher number.");

        var totalReplenishments = (await context.CashReplenishments
            .Where(r => r.ImprestFundId == fundId)
            .Select(r => r.Amount)
            .ToListAsync(ct))
            .Sum();

        var totalExpenses = (await context.PettyCashExpenses
            .Where(e => e.ImprestFundId == fundId)
            .Select(e => e.Amount)
            .ToListAsync(ct))
            .Sum();

        var availableBalance = fund.InitialBalance + totalReplenishments - totalExpenses;

        if (roundedAmount > availableBalance)
        {
            throw new InvalidOperationException(
                $"Expense amount ({CurrencyFormatter.Format(roundedAmount)}) exceeds available petty cash balance ({CurrencyFormatter.Format(availableBalance)}) in '{fund.Name}'.");
        }

        var expense = new PettyCashExpense
        {
            ImprestFundId = fundId,
            ExpenseCategoryId = categoryId,
            Amount = roundedAmount,
            Description = trimmedDescription,
            ExpenseDate = expenseDate.Date,
            VoucherNumber = trimmedVoucher,
            CreatedAt = DateTime.Now,
            IsDemoData = false
        };

        context.PettyCashExpenses.Add(expense);
        await context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return expense;
    }

    public async Task<string> GenerateNextReferenceNumberAsync(CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        var count = await context.CashReplenishments.CountAsync(ct);
        var next = count + 1;
        var datePart = DateTime.Today.ToString("yyyyMMdd");
        string candidate;
        do
        {
            candidate = $"REP-{datePart}-{next:D3}";
            next++;
        } while (await context.CashReplenishments.AnyAsync(r => r.ReferenceNumber == candidate, ct));

        return candidate;
    }

    public async Task<CashReplenishment> AddReplenishmentAsync(
        int fundId,
        decimal amount,
        DateTime replenishmentDate,
        string referenceNumber,
        string notes,
        CancellationToken ct = default)
    {
        if (amount <= 0)
            throw new ArgumentException("Replenishment amount must be greater than zero.", nameof(amount));
        if (string.IsNullOrWhiteSpace(referenceNumber))
            throw new ArgumentException("Reference number is required.", nameof(referenceNumber));

        var roundedAmount = decimal.Round(amount, 2);
        var trimmedReference = referenceNumber.Trim().ToUpperInvariant();
        var trimmedNotes = string.IsNullOrWhiteSpace(notes) ? "Petty cash replenishment" : notes.Trim();

        await using var context = await _contextFactory.CreateDbContextAsync(ct);
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var fundExists = await context.ImprestFunds.AnyAsync(f => f.Id == fundId, ct);
        if (!fundExists)
            throw new InvalidOperationException("Selected imprest fund was not found.");

        if (await context.CashReplenishments.AnyAsync(r => r.ReferenceNumber.ToUpper() == trimmedReference, ct))
            throw new InvalidOperationException($"Reference number '{trimmedReference}' already exists.");

        var replenishment = new CashReplenishment
        {
            ImprestFundId = fundId,
            Amount = roundedAmount,
            ReplenishmentDate = replenishmentDate.Date,
            ReferenceNumber = trimmedReference,
            Notes = trimmedNotes,
            CreatedAt = DateTime.Now,
            IsDemoData = false
        };

        context.CashReplenishments.Add(replenishment);
        await context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return replenishment;
    }

    public async Task<List<TransactionItem>> GetReplenishmentHistoryAsync(int? fundId = null, CancellationToken ct = default)
    {
        return await GetTransactionsAsync(kindFilter: TransactionKind.Replenishment, fundId: fundId, ct: ct);
    }

    public async Task<List<TransactionItem>> GetTransactionsAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        TransactionKind? kindFilter = null,
        int? fundId = null,
        string? searchText = null,
        CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);

        List<PettyCashExpense> expenses = new();
        List<CashReplenishment> replenishments = new();

        if (kindFilter is null or TransactionKind.Expense)
        {
            var query = context.PettyCashExpenses
                .AsNoTracking()
                .Include(e => e.ImprestFund)
                .Include(e => e.ExpenseCategory)
                .AsQueryable();

            if (fundId.HasValue)
                query = query.Where(e => e.ImprestFundId == fundId.Value);
            if (fromDate.HasValue)
                query = query.Where(e => e.ExpenseDate >= fromDate.Value.Date);
            if (toDate.HasValue)
                query = query.Where(e => e.ExpenseDate <= toDate.Value.Date);

            expenses = await query.ToListAsync(ct);
        }

        if (kindFilter is null or TransactionKind.Replenishment)
        {
            var query = context.CashReplenishments
                .AsNoTracking()
                .Include(r => r.ImprestFund)
                .AsQueryable();

            if (fundId.HasValue)
                query = query.Where(r => r.ImprestFundId == fundId.Value);
            if (fromDate.HasValue)
                query = query.Where(r => r.ReplenishmentDate >= fromDate.Value.Date);
            if (toDate.HasValue)
                query = query.Where(r => r.ReplenishmentDate <= toDate.Value.Date);

            replenishments = await query.ToListAsync(ct);
        }

        var items = MapToTransactions(expenses, replenishments);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var term = searchText.Trim();
            items = items.Where(t =>
                t.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.ReferenceOrVoucher.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.ImprestFundName.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return items
            .OrderByDescending(t => t.Date)
            .ThenByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.SourceId)
            .ToList();
    }

    public async Task<ReportsData> GetReportsAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int? fundId = null,
        CancellationToken ct = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(ct);

        var settings = await context.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is not null && !string.IsNullOrWhiteSpace(settings.CurrencySymbol))
        {
            CurrencyFormatter.CurrentSymbol = settings.CurrencySymbol;
        }

        var funds = await BuildFundSummariesAsync(context, ct);
        if (fundId.HasValue)
            funds = funds.Where(f => f.FundId == fundId.Value).ToList();

        var expenseQuery = context.PettyCashExpenses
            .AsNoTracking()
            .Include(e => e.ImprestFund)
            .Include(e => e.ExpenseCategory)
            .AsQueryable();

        var replenishmentQuery = context.CashReplenishments
            .AsNoTracking()
            .Include(r => r.ImprestFund)
            .AsQueryable();

        if (fundId.HasValue)
        {
            expenseQuery = expenseQuery.Where(e => e.ImprestFundId == fundId.Value);
            replenishmentQuery = replenishmentQuery.Where(r => r.ImprestFundId == fundId.Value);
        }

        if (fromDate.HasValue)
        {
            expenseQuery = expenseQuery.Where(e => e.ExpenseDate >= fromDate.Value.Date);
            replenishmentQuery = replenishmentQuery.Where(r => r.ReplenishmentDate >= fromDate.Value.Date);
        }

        if (toDate.HasValue)
        {
            expenseQuery = expenseQuery.Where(e => e.ExpenseDate <= toDate.Value.Date);
            replenishmentQuery = replenishmentQuery.Where(r => r.ReplenishmentDate <= toDate.Value.Date);
        }

        var expenses = await expenseQuery.ToListAsync(ct);
        var replenishments = await replenishmentQuery.ToListAsync(ct);

        var totalExpenses = expenses.Sum(e => e.Amount);
        var periodReplenishments = replenishments.Sum(r => r.Amount);

        var categoryBreakdown = expenses
            .GroupBy(e => new { e.ExpenseCategoryId, Name = e.ExpenseCategory?.Name ?? "Uncategorized" })
            .Select(g => new CategoryExpenseReportItem
            {
                CategoryId = g.Key.ExpenseCategoryId,
                CategoryName = g.Key.Name,
                TransactionCount = g.Count(),
                TotalAmount = g.Sum(x => x.Amount),
                SharePercentage = totalExpenses <= 0 ? 0 : (double)(g.Sum(x => x.Amount) / totalExpenses) * 100.0
            })
            .OrderByDescending(c => c.TotalAmount)
            .ToList();

        var highestCategory = categoryBreakdown.FirstOrDefault();

        var expenseMonths = expenses.Select(e => new { e.ExpenseDate.Year, e.ExpenseDate.Month });
        var replenishmentMonths = replenishments.Select(r => new { r.ReplenishmentDate.Year, r.ReplenishmentDate.Month });
        var allMonths = expenseMonths.Concat(replenishmentMonths)
            .Distinct()
            .OrderByDescending(m => m.Year)
            .ThenByDescending(m => m.Month)
            .ToList();

        var monthlySummary = allMonths.Select(m =>
        {
            var monthExpenses = expenses.Where(e => e.ExpenseDate.Year == m.Year && e.ExpenseDate.Month == m.Month).ToList();
            var monthReplenishments = replenishments.Where(r => r.ReplenishmentDate.Year == m.Year && r.ReplenishmentDate.Month == m.Month).ToList();
            return new MonthlySummaryReportItem
            {
                Year = m.Year,
                Month = m.Month,
                MonthLabel = new DateTime(m.Year, m.Month, 1).ToString("MMMM yyyy"),
                ExpenseCount = monthExpenses.Count,
                TotalExpenses = monthExpenses.Sum(x => x.Amount),
                ReplenishmentCount = monthReplenishments.Count,
                TotalReplenishments = monthReplenishments.Sum(x => x.Amount)
            };
        }).ToList();

        var statement = MapToTransactions(expenses, replenishments)
            .OrderByDescending(t => t.Date)
            .ThenByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.SourceId)
            .ToList();

        return new ReportsData
        {
            CompanyName = settings?.CompanyName ?? "FinDesk",
            CurrencyCode = settings?.CurrencyCode ?? "INR",
            CurrencySymbol = settings?.CurrencySymbol ?? "₹",
            GeneratedAt = DateTime.Now,
            TotalExpenses = totalExpenses,
            ExpenseCount = expenses.Count,
            PeriodReplenishments = periodReplenishments,
            ReplenishmentCount = replenishments.Count,
            HighestCategoryName = highestCategory?.CategoryName ?? "N/A",
            HighestCategoryAmount = highestCategory?.TotalAmount ?? 0m,
            TotalInitialAllocation = funds.Sum(f => f.InitialBalance),
            TotalReplenishments = funds.Sum(f => f.TotalReplenishments),
            TotalCumulativeExpenses = funds.Sum(f => f.TotalExpenses),
            CategoryBreakdown = categoryBreakdown,
            MonthlySummary = monthlySummary,
            CashBalanceStatement = funds,
            TransactionStatement = statement
        };
    }

    private static async Task<List<FundBalanceSummary>> BuildFundSummariesAsync(FinDeskDbContext context, CancellationToken ct)
    {
        var funds = await context.ImprestFunds
            .AsNoTracking()
            .OrderBy(f => f.Id)
            .ToListAsync(ct);

        var expenses = await context.PettyCashExpenses
            .AsNoTracking()
            .ToListAsync(ct);

        var replenishments = await context.CashReplenishments
            .AsNoTracking()
            .ToListAsync(ct);

        return funds.Select(f =>
        {
            var fundExpenses = expenses.Where(e => e.ImprestFundId == f.Id).ToList();
            var fundReplenishments = replenishments.Where(r => r.ImprestFundId == f.Id).ToList();
            return new FundBalanceSummary
            {
                FundId = f.Id,
                Name = f.Name,
                Code = f.Code,
                Description = f.Description,
                InitialBalance = f.InitialBalance,
                TotalReplenishments = fundReplenishments.Sum(r => r.Amount),
                TotalExpenses = fundExpenses.Sum(e => e.Amount),
                ExpenseCount = fundExpenses.Count,
                ReplenishmentCount = fundReplenishments.Count,
                CreatedAt = f.CreatedAt,
                IsActive = f.IsActive,
                IsDemoData = f.IsDemoData
            };
        }).ToList();
    }

    private static List<TransactionItem> MapToTransactions(
        IEnumerable<PettyCashExpense> expenses,
        IEnumerable<CashReplenishment> replenishments)
    {
        var list = new List<TransactionItem>();

        foreach (var e in expenses)
        {
            list.Add(new TransactionItem
            {
                SourceId = e.Id,
                Kind = TransactionKind.Expense,
                Date = e.ExpenseDate,
                CreatedAt = e.CreatedAt,
                ReferenceOrVoucher = e.VoucherNumber,
                ImprestFundId = e.ImprestFundId,
                ImprestFundName = e.ImprestFund?.Name ?? "Imprest Fund",
                CategoryName = e.ExpenseCategory?.Name ?? "Expense",
                Description = e.Description,
                Amount = e.Amount,
                IsDemoData = e.IsDemoData
            });
        }

        foreach (var r in replenishments)
        {
            list.Add(new TransactionItem
            {
                SourceId = r.Id,
                Kind = TransactionKind.Replenishment,
                Date = r.ReplenishmentDate,
                CreatedAt = r.CreatedAt,
                ReferenceOrVoucher = r.ReferenceNumber,
                ImprestFundId = r.ImprestFundId,
                ImprestFundName = r.ImprestFund?.Name ?? "Imprest Fund",
                CategoryName = "Cash Replenishment",
                Description = r.Notes,
                Amount = r.Amount,
                IsDemoData = r.IsDemoData
            });
        }

        return list;
    }
}
