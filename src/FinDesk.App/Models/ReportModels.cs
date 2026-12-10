namespace FinDesk.App.Models;

public class FundBalanceSummary
{
    public int FundId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal InitialBalance { get; set; }
    public decimal TotalReplenishments { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal AvailableBalance => InitialBalance + TotalReplenishments - TotalExpenses;
    public int ExpenseCount { get; set; }
    public int ReplenishmentCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }
    public bool IsDemoData { get; set; }

    public string InitialBalanceDisplay => Services.CurrencyFormatter.Format(InitialBalance);
    public string TotalReplenishmentsDisplay => Services.CurrencyFormatter.Format(TotalReplenishments);
    public string TotalExpensesDisplay => Services.CurrencyFormatter.Format(TotalExpenses);
    public string AvailableBalanceDisplay => Services.CurrencyFormatter.Format(AvailableBalance);

    public double UtilizationPercentage => InitialBalance + TotalReplenishments <= 0
        ? 0
        : Math.Min(100, (double)(TotalExpenses / (InitialBalance + TotalReplenishments)) * 100.0);
}

public class DashboardSummary
{
    public string CompanyName { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "INR";
    public string CurrencySymbol { get; set; } = "₹";
    public decimal TotalImprestAllocation { get; set; }
    public decimal AvailablePettyCash { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal TotalReplenishments { get; set; }
    public int TotalExpenseCount { get; set; }
    public int TotalReplenishmentCount { get; set; }
    public int ActiveFundsCount { get; set; }
    public bool HasDemoData { get; set; }
    public List<TransactionItem> RecentTransactions { get; set; } = new();
    public List<CategoryExpenseReportItem> TopCategories { get; set; } = new();
    public List<FundBalanceSummary> Funds { get; set; } = new();
}

public class CategoryExpenseReportItem
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int TransactionCount { get; set; }
    public decimal TotalAmount { get; set; }
    public double SharePercentage { get; set; }

    public string TotalAmountDisplay => Services.CurrencyFormatter.Format(TotalAmount);
    public string ShareDisplay => $"{SharePercentage:F1}%";
}

public class MonthlySummaryReportItem
{
    public int Year { get; set; }
    public int Month { get; set; }
    public string MonthLabel { get; set; } = string.Empty;
    public int ExpenseCount { get; set; }
    public decimal TotalExpenses { get; set; }
    public int ReplenishmentCount { get; set; }
    public decimal TotalReplenishments { get; set; }
    public decimal NetCashChange => TotalReplenishments - TotalExpenses;

    public string TotalExpensesDisplay => Services.CurrencyFormatter.Format(TotalExpenses);
    public string TotalReplenishmentsDisplay => Services.CurrencyFormatter.Format(TotalReplenishments);
    public string NetCashChangeDisplay => NetCashChange >= 0
        ? $"+{Services.CurrencyFormatter.Format(NetCashChange)}"
        : $"-{Services.CurrencyFormatter.Format(Math.Abs(NetCashChange))}";
}

public class ReportsData
{
    public string CompanyName { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "INR";
    public string CurrencySymbol { get; set; } = "₹";
    public DateTime GeneratedAt { get; set; } = DateTime.Now;

    public decimal TotalExpenses { get; set; }
    public int ExpenseCount { get; set; }
    public decimal PeriodReplenishments { get; set; }
    public int ReplenishmentCount { get; set; }
    public decimal AverageExpense => ExpenseCount == 0 ? 0m : decimal.Round(TotalExpenses / ExpenseCount, 2);
    public string HighestCategoryName { get; set; } = "N/A";
    public decimal HighestCategoryAmount { get; set; }

    public decimal TotalInitialAllocation { get; set; }
    public decimal TotalReplenishments { get; set; }
    public decimal TotalCumulativeExpenses { get; set; }
    public decimal ClosingCashBalance => TotalInitialAllocation + TotalReplenishments - TotalCumulativeExpenses;

    public string TotalExpensesDisplay => Services.CurrencyFormatter.Format(TotalExpenses);
    public string PeriodReplenishmentsDisplay => Services.CurrencyFormatter.Format(PeriodReplenishments);
    public string AverageExpenseDisplay => Services.CurrencyFormatter.Format(AverageExpense);
    public string HighestCategoryAmountDisplay => Services.CurrencyFormatter.Format(HighestCategoryAmount);
    public string TotalInitialAllocationDisplay => Services.CurrencyFormatter.Format(TotalInitialAllocation);
    public string TotalReplenishmentsDisplay => Services.CurrencyFormatter.Format(TotalReplenishments);
    public string TotalCumulativeExpensesDisplay => Services.CurrencyFormatter.Format(TotalCumulativeExpenses);
    public string ClosingCashBalanceDisplay => Services.CurrencyFormatter.Format(ClosingCashBalance);

    public List<CategoryExpenseReportItem> CategoryBreakdown { get; set; } = new();
    public List<MonthlySummaryReportItem> MonthlySummary { get; set; } = new();
    public List<FundBalanceSummary> CashBalanceStatement { get; set; } = new();
    public List<TransactionItem> TransactionStatement { get; set; } = new();
}
