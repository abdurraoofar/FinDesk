namespace FinDesk.App.Models;

public enum TransactionKind
{
    Expense,
    Replenishment
}

/// <summary>
/// Unified read-only ledger row combining expenses and replenishments for display and filtering.
/// </summary>
public class TransactionItem
{
    public int SourceId { get; set; }
    public TransactionKind Kind { get; set; }
    public DateTime Date { get; set; }
    public DateTime CreatedAt { get; set; }
    public string ReferenceOrVoucher { get; set; } = string.Empty;
    public int ImprestFundId { get; set; }
    public string ImprestFundName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public bool IsDemoData { get; set; }

    public string TypeLabel => Kind == TransactionKind.Expense ? "Expense" : "Replenishment";
    public bool IsExpense => Kind == TransactionKind.Expense;
    public bool IsReplenishment => Kind == TransactionKind.Replenishment;

    public string SignedAmountDisplay => Kind == TransactionKind.Expense
        ? $"-{Services.CurrencyFormatter.Format(Amount)}"
        : $"+{Services.CurrencyFormatter.Format(Amount)}";

    public string AmountDisplay => Services.CurrencyFormatter.Format(Amount);
}

public enum ImprestEntryKind
{
    Allocation,
    Expense,
    Replenishment
}

/// <summary>
/// Represents a single chronological entry in an imprest fund's ledger including running balance.
/// </summary>
public class ImprestLedgerEntry
{
    public ImprestEntryKind EntryKind { get; set; }
    public DateTime Date { get; set; }
    public DateTime CreatedAt { get; set; }
    public string ReferenceOrVoucher { get; set; } = string.Empty;
    public string CategoryOrSource { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal RunningBalance { get; set; }
    public bool IsDemoData { get; set; }

    public bool IsExpense => EntryKind == ImprestEntryKind.Expense;
    public bool IsReplenishment => EntryKind == ImprestEntryKind.Replenishment;
    public bool IsAllocation => EntryKind == ImprestEntryKind.Allocation;

    public string TypeLabel => EntryKind switch
    {
        ImprestEntryKind.Allocation => "Allocation",
        ImprestEntryKind.Expense => "Expense",
        ImprestEntryKind.Replenishment => "Replenishment",
        _ => "Transaction"
    };

    public string SignedAmountDisplay => EntryKind == ImprestEntryKind.Expense
        ? $"-{Services.CurrencyFormatter.Format(Amount)}"
        : $"+{Services.CurrencyFormatter.Format(Amount)}";

    public string RunningBalanceDisplay => Services.CurrencyFormatter.Format(RunningBalance);
}
